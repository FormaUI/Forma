namespace Forma.Framework.JavaScript.Interop;

using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

/// <summary>A JS runtime carrying the identity and logger of the owner whose interop it runs.</summary>
public interface IJSEnvironment : IJSRuntime
{
    /// <summary>The runtime identity of the owner.</summary>
    Guid RuntimeId { get; }

    /// <summary>The owner's logger.</summary>
    ILogger Logger { get; }

    /// <summary>What a value the browser sends the owner through the transfer accepts where its receiver names no maximum of its own.</summary>
    JSTransferOptions TransferOptions { get; }

    /// <summary>The connection the owner's calls cross to the browser.</summary>
    /// <remarks>The default is the environment's own connection, which nothing renews, marks down or ends. The Server integration follows the connection of the circuit's runtime, so an environment over that runtime answers <c>JSConnection.Get(runtime)</c>, as Forma's own does.</remarks>
    JSConnection Connection
        => JSConnection.Get(this);
}
