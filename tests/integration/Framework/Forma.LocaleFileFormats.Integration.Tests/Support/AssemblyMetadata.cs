namespace Forma.LocaleFileFormats.Integration.Tests.Support;

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

/// <summary>What an assembly's metadata holds of what a build of locale files writes into it, read without loading the assembly: the arguments of its Forma attributes, the resources it embeds and the types it can create.</summary>
public sealed class AssemblyMetadata
{
    private readonly Dictionary<string, List<string>> _attributeArguments;
    private readonly HashSet<string> _constructibleTypes;

    private AssemblyMetadata(Dictionary<string, List<string>> attributeArguments, HashSet<string> constructibleTypes, IReadOnlyList<string> resources)
    {
        _attributeArguments = attributeArguments;
        _constructibleTypes = constructibleTypes;
        Resources = resources;
    }

    /// <summary>The names of the resources the assembly embeds.</summary>
    public IReadOnlyList<string> Resources { get; }

    /// <summary>Reads the assembly at <paramref name="path"/>.</summary>
    /// <param name="path">The assembly's file.</param>
    /// <returns>What the assembly's metadata holds.</returns>
    public static AssemblyMetadata Read(string path)
    {
        using var stream = File.OpenRead(path);

        return Read(stream);
    }

    /// <summary>Reads the assembly <paramref name="stream"/> holds.</summary>
    /// <param name="stream">The assembly's bytes.</param>
    /// <returns>What the assembly's metadata holds.</returns>
    public static AssemblyMetadata Read(Stream stream)
    {
        using var image = new PEReader(stream, PEStreamOptions.LeaveOpen | PEStreamOptions.PrefetchMetadata);
        var reader = image.GetMetadataReader();
        var attributeArguments = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var constructibleTypes = new HashSet<string>(StringComparer.Ordinal);
        var typeNames = new TypeNameProvider();

        foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            var attributeType = GetAttributeType(reader, attribute);

            if (attributeType.StartsWith("Forma.", StringComparison.Ordinal))
            {
                var arguments = attribute.DecodeValue(typeNames).FixedArguments.Select(argument => argument.Value?.ToString());
                attributeArguments.TryAdd(attributeType, []);
                attributeArguments[attributeType].Add(string.Join(", ", arguments));
            }
        }

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);

            if (type.GetMethods().Select(reader.GetMethodDefinition).Any(method => IsPublicParameterlessConstructor(reader, method)))
            {
                constructibleTypes.Add(GetTypeName(reader, type));
            }
        }

        var resources = reader.ManifestResources.Select(handle => reader.GetString(reader.GetManifestResource(handle).Name)).ToList();

        return new(attributeArguments, constructibleTypes, resources);
    }

    /// <summary>The arguments of each of the assembly's attributes of the type <paramref name="attributeType"/> names, joined with commas, a type by its full name.</summary>
    /// <param name="attributeType">The attribute's full type name.</param>
    /// <returns>Each attribute's arguments.</returns>
    public IReadOnlyList<string> GetAttributeArguments(string attributeType)
        => _attributeArguments.TryGetValue(attributeType, out var arguments) ? arguments : [];

    /// <summary>Whether the assembly defines the type <paramref name="typeName"/> names with a public parameterless constructor.</summary>
    /// <param name="typeName">The type's full name.</param>
    /// <returns>Whether the assembly can create the type.</returns>
    public bool HasPublicParameterlessConstructor(string typeName)
        => _constructibleTypes.Contains(typeName);

    private static bool IsPublicParameterlessConstructor(MetadataReader reader, MethodDefinition method)
    {
        if (!reader.StringComparer.Equals(method.Name, ".ctor") || (method.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public || method.Attributes.HasFlag(MethodAttributes.Static))
        {
            return false;
        }

        var signature = reader.GetBlobReader(method.Signature);
        signature.ReadSignatureHeader();

        return signature.ReadCompressedInteger() == 0;
    }

    private static string GetAttributeType(MetadataReader reader, CustomAttribute attribute)
        => attribute.Constructor.Kind switch
        {
            HandleKind.MethodDefinition => GetTypeName(reader, reader.GetTypeDefinition(reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType())),
            HandleKind.MemberReference when reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } parent => GetTypeName(reader, reader.GetTypeReference((TypeReferenceHandle)parent)),
            _ => string.Empty,
        };

    private static string GetTypeName(MetadataReader reader, TypeDefinition type)
        => JoinTypeName(reader.GetString(type.Namespace), reader.GetString(type.Name));

    private static string GetTypeName(MetadataReader reader, TypeReference type)
        => JoinTypeName(reader.GetString(type.Namespace), reader.GetString(type.Name));

    private static string JoinTypeName(string typeNamespace, string name)
        => typeNamespace.Length == 0 ? name : $"{typeNamespace}.{name}";

    // Names each type an attribute's arguments hold by its full name, which Forma's locale attributes, taking no enum, need alone.
    private sealed class TypeNameProvider : ICustomAttributeTypeProvider<string>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode)
            => typeCode.ToString();

        public string GetSystemType()
            => "System.Type";

        public string GetSZArrayType(string elementType)
            => $"{elementType}[]";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            => GetTypeName(reader, reader.GetTypeDefinition(handle));

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
            => GetTypeName(reader, reader.GetTypeReference(handle));

        // A serialized name is assembly-qualified, the type's full name first.
        public string GetTypeFromSerializedName(string name)
            => name.Split(',')[0];

        public PrimitiveTypeCode GetUnderlyingEnumType(string type)
            => throw new NotSupportedException($"An attribute's argument of the enum {type} can't be read, since its underlying type lies in another assembly.");

        public bool IsSystemType(string type)
            => type == "System.Type";
    }
}
