namespace Forma.Blazor.Components.Composer.RichTextEditor;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Composer.Interop;
using Forma.Framework.Composer.Plugins;

/// <summary>The labels a view of the rich text document shows its text by: the plugins in play that give them, each asked again as its labels change.</summary>
/// <param name="refreshAsync">Asks a plugin again for the labels of every text the view matched.</param>
/// <param name="dispatchExceptionAsync">Fails the view's component.</param>
internal sealed class TextLabelSource(Func<IComposerTextLabelPlugin, Task> refreshAsync, Func<Exception, Task> dispatchExceptionAsync) : IDisposable
{
    private readonly List<(IComposerTextLabelPlugin Plugin, Action Handler)> _subscriptions = [];
    private readonly CancellationTokenSource _cancellation = new();
    private int _refreshes;

    /// <summary>The plugins the view was last given, which a plugin naming no pattern leaves it showing none of.</summary>
    private IReadOnlyList<IComposerTextLabelPlugin>? _givenPlugins;

    /// <summary>The plugins whose labels the view shows text by, in the order they match.</summary>
    public IReadOnlyList<IComposerTextLabelPlugin> Plugins { get; private set; } = [];

    /// <summary>The token that cancels every ask once the view is gone.</summary>
    public CancellationToken Token
        => _cancellation.Token;

    /// <summary>How many times a plugin in play said its labels changed.</summary>
    public int Refreshes
        => Volatile.Read(ref _refreshes);

    /// <summary>Takes the plugins the view shows text by, answering whether they changed; a plugin naming no pattern fails the view, which then shows none.</summary>
    public async Task<bool> SyncAsync(IReadOnlyList<IComposerTextLabelPlugin> plugins)
    {
        if (ReferenceEquals(plugins, _givenPlugins))
        {
            return false;
        }

        Unsubscribe();
        _givenPlugins = plugins;
        Plugins = plugins;

        if (plugins.FirstOrDefault(plugin => plugin.TextLabelPattern is null) is { } patternlessPlugin)
        {
            Plugins = [];
            await dispatchExceptionAsync(new ArgumentException(
                $"The plugin \"{patternlessPlugin.Id}\" names no text label pattern.",
                nameof(plugins)));

            return true;
        }

        foreach (var plugin in plugins)
        {
            void HandleTextLabelsChanged()
            {
                Interlocked.Increment(ref _refreshes);
                _ = refreshAsync(plugin);
            }

            plugin.TextLabelsChanged += HandleTextLabelsChanged;
            _subscriptions.Add((plugin, HandleTextLabelsChanged));
        }

        return true;
    }

    /// <summary>Fails the view where its script answered a plugin whose pattern the browser won't compile.</summary>
    public Task ReportFailedPatternsAsync(IReadOnlyCollection<string>? failedPlugins)
        => failedPlugins is not null && Plugins.FirstOrDefault(plugin => failedPlugins.Contains(plugin.Id, StringComparer.Ordinal)) is { } failedPlugin
            ? dispatchExceptionAsync(new ArgumentException(
                $"The plugin \"{failedPlugin.Id}\" names the text label pattern \"{failedPlugin.TextLabelPattern}\", which the browser won't compile as an ECMAScript regular expression with the flags g and u."))
            : Task.CompletedTask;

    /// <summary>The plugin in play with the identifier.</summary>
    public IComposerTextLabelPlugin? Find(string? id)
        => id is null ? null : Plugins.FirstOrDefault(plugin => string.Equals(plugin.Id, id, StringComparison.Ordinal));

    /// <summary>The labels a plugin gives for the texts asked, those it gives for other texts left out; its failure fails the view.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "The plugin failing is the component's own failure, handed to the renderer as it would be from an event.")]
    public async Task<IReadOnlyList<TextLabelDto>> AskAsync(IComposerTextLabelPlugin plugin, IReadOnlyCollection<string> texts, CancellationToken cancellationToken)
    {
        try
        {
            var labels = await plugin.GetTextLabelsAsync(texts, cancellationToken)
                ?? throw new InvalidOperationException($"{plugin.GetType()} answered no {nameof(ComposerTextLabel)} list for the texts it was asked for.");

            if (labels.Any(label => label is null))
            {
                throw new InvalidOperationException($"{plugin.GetType()} answered a null {nameof(ComposerTextLabel)}.");
            }

            HashSet<string> askedTexts = [.. texts];

            return [.. labels.Where(label => askedTexts.Contains(label.Text)).Select(label => new TextLabelDto { Text = label.Text, Label = label.Label })];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return [];
        }
        catch (Exception ex)
        {
            await dispatchExceptionAsync(ex);
            return [];
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Unsubscribe();
        _cancellation.Cancel();
        _cancellation.Dispose();
    }

    private void Unsubscribe()
    {
        foreach (var (plugin, handler) in _subscriptions)
        {
            plugin.TextLabelsChanged -= handler;
        }

        _subscriptions.Clear();
    }
}
