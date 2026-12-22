namespace Forma.Blazor.Browser.Components.Checks.Composer;

using Forma.Framework.Composer.Dialogs;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Icons;
using Forma.Framework.Toolbar;

/// <summary>A plugin of a host's own whose dialog collects words to write into the document, as a host's picker of a piece of text does.</summary>
public sealed class CheckTextPlugin : IComposerFeaturePlugin
{
    private const string WordsCommand = "check.words";

    /// <inheritdoc />
    public string Id => "check-text";

    /// <inheritdoc />
    public IReadOnlyList<ComposerToolbarItem> Items =>
    [
        new(ComposerRows.Plugins, [new ToolbarCommand { Id = "check-words", Title = "Add Words", Icon = Glyph.Edit, Command = WordsCommand }]),
    ];

    /// <inheritdoc />
    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public async ValueTask ExecuteAsync(string command, ComposerContext context, IComposerInteraction interaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(interaction);

        if (command == WordsCommand)
        {
            await interaction.OpenDialogAsync(new ComposerInsertionRequest { Body = typeof(CheckTextDialog), Size = ComposerDialogSize.Small }).ConfigureAwait(false);
        }
    }
}
