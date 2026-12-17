namespace Forma.Tests.Localization;

using System.Globalization;
using System.Reflection;
using System.Text;

/// <summary>An assembly whose manifest resources are held in memory, with a satellite assembly per culture holding its own.</summary>
public sealed class FakeAssembly : Assembly
{
    private readonly string _name;

    /// <summary>Creates an assembly with the given name.</summary>
    /// <param name="name">The assembly's simple name.</param>
    public FakeAssembly(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        _name = name;
    }

    /// <summary>The manifest resources, each keyed by its name and holding its text.</summary>
    public Dictionary<string, string> Resources { get; } = new(StringComparer.Ordinal);

    /// <summary>The satellite assemblies, each keyed by the culture it is for.</summary>
    public Dictionary<string, FakeAssembly> Satellites { get; } = new(StringComparer.Ordinal);

    /// <summary>The attributes the assembly carries, in order.</summary>
    public List<Attribute> Attributes { get; } = [];

    /// <summary>What reading the attributes throws, as the runtime throws reading one whose type argument's assembly is missing; null where they read.</summary>
    public Exception? AttributeFailure { get; set; }

    /// <summary>What loading a culture's satellite assembly throws, keyed by the culture, as the runtime throws loading one that isn't a valid assembly.</summary>
    public Dictionary<string, Exception> SatelliteFailures { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public override string FullName
        => GetName().FullName;

    /// <inheritdoc />
    public override AssemblyName GetName()
        => new(_name);

    /// <inheritdoc />
    public override AssemblyName GetName(bool copiedName)
        => GetName();

    /// <inheritdoc />
    public override string[] GetManifestResourceNames()
        => [.. Resources.Keys];

    /// <inheritdoc />
    public override Stream? GetManifestResourceStream(string name)
        => Resources.TryGetValue(name, out var content) ? new MemoryStream(Encoding.UTF8.GetBytes(content), writable: false) : null;

    /// <inheritdoc />
    public override object[] GetCustomAttributes(bool inherit)
        => GetCustomAttributes(typeof(Attribute), inherit);

    // An array of the attribute type asked for, as the runtime returns and a typed enumeration relies on.
    /// <inheritdoc />
    public override object[] GetCustomAttributes(Type attributeType, bool inherit)
    {
        ArgumentNullException.ThrowIfNull(attributeType);

        if (AttributeFailure is { } failure)
        {
            throw failure;
        }

        var matchingAttributes = Attributes.Where(attributeType.IsInstanceOfType).ToArray();
        var typedAttributes = Array.CreateInstance(attributeType, matchingAttributes.Length);
        Array.Copy(matchingAttributes, typedAttributes, matchingAttributes.Length);

        return (object[])typedAttributes;
    }

    /// <inheritdoc />
    public override bool IsDefined(Type attributeType, bool inherit)
        => GetCustomAttributes(attributeType, inherit).Length > 0;

    /// <inheritdoc />
    public override Assembly GetSatelliteAssembly(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (SatelliteFailures.TryGetValue(culture.Name, out var failure))
        {
            throw failure;
        }

        return Satellites.TryGetValue(culture.Name, out var satellite)
            ? satellite
            : throw new FileNotFoundException($"'{_name}' has no satellite assembly for '{culture.Name}'.");
    }

    /// <inheritdoc />
    public override Assembly GetSatelliteAssembly(CultureInfo culture, Version? version)
        => GetSatelliteAssembly(culture);

    /// <inheritdoc />
    public override bool Equals(object? o)
        => ReferenceEquals(this, o);

    /// <inheritdoc />
    public override int GetHashCode()
        => _name.GetHashCode(StringComparison.Ordinal);
}
