namespace Forma.Blazor.Composer.BUnit.Tests.Support;

using Forma.Framework.Composer.Plugins;

/// <summary>A composer's feature plugin that labels each member's handle by the name it holds for the member, answering every name it holds whatever it is asked.</summary>
public sealed class MemberLabelsPlugin(string id, string pattern, IReadOnlyDictionary<string, string> names) : IComposerFeaturePlugin, IComposerTextLabelPlugin
{
    /// <summary>The texts of each ask the plugin answered, in order.</summary>
    public List<IReadOnlyCollection<string>> Asks { get; } = [];

    /// <summary>The names the plugin labels each handle by.</summary>
    public IReadOnlyDictionary<string, string> Names { get; private set; } = names;

    /// <summary>The signal each ask waits on before the plugin answers it.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <inheritdoc />
    public string Id
        => id;

    /// <inheritdoc />
    public string TextLabelPattern
        => pattern;

    /// <inheritdoc />
    public event Action? TextLabelsChanged;

    /// <inheritdoc />
    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<ComposerTextLabel>> GetTextLabelsAsync(IReadOnlyCollection<string> texts, CancellationToken cancellationToken = default)
    {
        Asks.Add([.. texts]);

        if (Gate is { } gate)
        {
            await gate.Task.ConfigureAwait(false);
        }

        return [.. Names.Select(name => new ComposerTextLabel(name.Key, name.Value))];
    }

    /// <summary>Labels the handles by other names, and says so.</summary>
    public void Rename(IReadOnlyDictionary<string, string> names)
    {
        Names = names;
        TextLabelsChanged?.Invoke();
    }
}
