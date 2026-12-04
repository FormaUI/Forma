namespace Forma.Framework.Input.Interop;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>What the input router's script answers the input interop, read with the web's defaults through generated code rather than reflection.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(string[]))]
internal sealed partial class InputJsonContext : JsonSerializerContext;
