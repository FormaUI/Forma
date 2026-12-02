namespace Forma.Blazor.Components.DataView.Interop;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>What the data view's scripts answer, read with the web's defaults through generated code rather than reflection.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(bool))]
internal sealed partial class DataViewJsonContext : JsonSerializerContext;
