namespace Forma.Framework.Composer.Plugins;

/// <summary>Shows each stretch of the rich text editor's text that its pattern matches by the label it gives, the document keeping the text.</summary>
public interface IComposerTextLabelPlugin : IComposerPlugin
{
    /// <summary>The pattern a stretch of the text matches to be shown by a label, as an ECMAScript regular expression's source.</summary>
    string TextLabelPattern { get; }

    /// <summary>Gives the label each text is shown by, leaving out a text it has none for.</summary>
    ValueTask<IReadOnlyList<ComposerTextLabel>> GetTextLabelsAsync(IReadOnlyCollection<string> texts, CancellationToken cancellationToken = default);

    /// <summary>Raised when the labels the plugin gives have changed.</summary>
    event Action? TextLabelsChanged;
}
