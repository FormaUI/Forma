namespace Forma.Blazor.Components.Composer.RichTextEditor.Views;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;

using Microsoft.AspNetCore.Components;

/// <summary>The rich text document's HTML laid out one block per line, numbered, for reading.</summary>
/// <param name="nativeOperations">The host's native operations, which save where its web view can't.</param>
public sealed partial class FormaRichTextSource(INativeOperations? nativeOperations = null) : FormaComponentBase
{
    /// <summary>The composer state cascaded from the parent shell.</summary>
    [CascadingParameter] public ComposerContext? Composer { get; set; }

    /// <summary>The view plugin cascaded by the composer surface.</summary>
    [CascadingParameter] public IComposerViewPlugin? ViewPlugin { get; set; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaRichTextEditor);

    private RichTextSourceViewPlugin _sourcePlugin = default!;
    private Clipboard _clipboard = default!;
    private Download _download = default!;

    private string Source
        => HtmlSourceFormatter.Format(Composer?.Document.Content ?? string.Empty);

    // The numbered lines, drawn in runs, numbered from one.
    private IReadOnlyList<SourceLine> Lines
        => [.. Source.Split('\n').Select((text, index) => new SourceLine(index + 1, text))];

    private string ContainerClass
        => _sourcePlugin.IsWrapped ? "forma-composer-source forma-composer-source-wrapped" : "forma-composer-source";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _clipboard = new Clipboard(Context.JS);
        _download = new Download(Context.JS, nativeOperations);

        _sourcePlugin = ViewPlugin as RichTextSourceViewPlugin
            ?? throw new InvalidOperationException($"{nameof(FormaRichTextSource)} requires a cascaded {nameof(RichTextSourceViewPlugin)}.");

        _sourcePlugin.CopyRequested += HandleCopyRequested;
        _sourcePlugin.DownloadRequested += HandleDownloadRequested;
    }

    private void HandleCopyRequested()
        => _ = RunRequestAsync(async () => await _clipboard.WriteAsync(Source));

    private void HandleDownloadRequested()
        => _ = RunRequestAsync(async () => await _download.SaveAsync("document.html", Source, "text/html"));

    // A view plugin's request runs on the renderer apart from the plugin's call, and its failure is the view's own, as one from an event is.
    [SuppressMessage("Design", "CA1031", Justification = "The request failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RunRequestAsync(Func<Task> request)
    {
        try
        {
            await InvokeAsync(request);
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        _sourcePlugin.CopyRequested -= HandleCopyRequested;
        _sourcePlugin.DownloadRequested -= HandleDownloadRequested;

        await _clipboard.DisposeAsync();
        await _download.DisposeAsync();
        await base.DisposeAsyncCore();
    }

    // A line of the source and its number.
    private sealed record SourceLine(int Number, string Text);
}
