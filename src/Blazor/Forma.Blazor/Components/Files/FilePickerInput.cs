namespace Forma.Blazor.Components.Files;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

/// <summary>Blazor's file input, telling the picker drawing it when a dropped connection cut its set-up short.</summary>
/// <remarks>
/// The input sets itself up in the browser once, on its first render, by a call that attaches its listener, and never again.
/// A call crossing a connection that drops is never answered, so the set-up stands unconfirmed until the browser answers it:
/// where the connection comes back first, the call or its answer was lost on the way, and the input reports the set-up cut
/// short. A set-up the browser answered, and a drop after it, leave the input as it is, since the browser keeps its listener.
/// A set-up the runtime stopped waiting for is still reported once the connection comes back, and one whose circuit closed
/// is never reported.
/// </remarks>
internal sealed class FilePickerInput : InputFile
{
    private CancellationTokenRegistration _renewal;

    private bool _isAnswered;

    private bool _isDisposed;

    /// <summary>The callback invoked once the connection the input's set-up crossed came back before the browser answered the set-up.</summary>
    [Parameter] public EventCallback OnSetUpCutShort { get; set; }

    [Inject] private IJSRuntime Runtime { get; set; } = default!;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        var connection = JSConnection.Get(Runtime);
        var crossed = connection.Token;
        _renewal = crossed.Register(() =>
        {
            if (connection.IsCutShort(crossed))
            {
                _ = InvokeAsync(ReportCutShortAsync);
            }
        });

        try
        {
            await base.OnAfterRenderAsync(firstRender);
            _isAnswered = true;
        }
        catch (JSException)
        {
            // The browser answered, so the set-up wasn't cut short, and its failure stays the renderer's to report.
            _isAnswered = true;

            throw;
        }
        finally
        {
            if (_isAnswered)
            {
                await _renewal.DisposeAsync();
            }
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The picker failing to make its input anew is the input's own failure, handed to the renderer as it would be from an event.")]
    private async Task ReportCutShortAsync()
    {
        if (_isAnswered || _isDisposed)
        {
            return;
        }

        try
        {
            await OnSetUpCutShort.InvokeAsync();
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _isDisposed = true;
            _renewal.Dispose();
        }

        base.Dispose(disposing);
    }
}
