namespace Forma.Framework.Localization.StringLocalizerAdapter;

using Microsoft.Extensions.Logging;

/// <summary>The log messages the string localizer adapter writes.</summary>
internal static partial class StringLocalizerAdapterLog
{
    [LoggerMessage(EventId = 12, Level = LogLevel.Warning, Message = "The {Culture} text of '{Key}' uses {UsedSyntax}, where its key uses {KeySyntax} or neither, so the key's own text is shown.")]
    public static partial void TextSyntaxMismatched(ILogger logger, string culture, string key, string usedSyntax, string keySyntax);
}
