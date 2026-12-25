namespace Forma.Framework.Composer.Plugins;

/// <summary>The label a text of the document is shown by in the rich text editor.</summary>
/// <param name="Text">The text, as the document holds it.</param>
/// <param name="Label">The label the text is shown by.</param>
public sealed record ComposerTextLabel(string Text, string Label)
{
    /// <summary>The text, as the document holds it.</summary>
    public string Text { get; } = ThrowIfNullOrEmpty(Text, nameof(Text));

    /// <summary>The label the text is shown by.</summary>
    public string Label { get; } = ThrowIfNullOrEmpty(Label, nameof(Label));

    private static string ThrowIfNullOrEmpty(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, parameterName);

        return value;
    }
}
