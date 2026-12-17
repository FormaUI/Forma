namespace Forma.Framework.Localization.Runtime;

using Microsoft.Extensions.Logging;

/// <summary>The log messages the localization runtime writes.</summary>
internal static partial class LocalizationRuntimeLog
{
    [LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "{FileName} and {OtherFileName} give '{Key}' of {TypeName} different texts in {Culture}; the text of {FileName} is shown.")]
    public static partial void EntryConflict(ILogger logger, string fileName, string otherFileName, string key, string typeName, string culture);

    [LoggerMessage(EventId = 5, Level = LogLevel.Warning, Message = "No locale entries are available for assembly {Assembly} in culture {Culture} or its applicable fallback cultures, found looking up '{Key}' of {Type}.")]
    public static partial void AssemblyNotLocalized(ILogger logger, string assembly, string culture, string key, string type);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "No locale entries are available for type {Type} of {Assembly} in culture {Culture} or its applicable fallback cultures, found looking up '{Key}'.")]
    public static partial void TypeNotLocalized(ILogger logger, string type, string assembly, string culture, string key);

    [LoggerMessage(EventId = 7, Level = LogLevel.Warning, Message = "'{Key}' of {Type} in {Assembly} has no entry in culture {Culture} or its applicable fallback cultures, so the key is shown.")]
    public static partial void KeyNotLocalized(ILogger logger, string key, string type, string assembly, string culture);

    [LoggerMessage(EventId = 8, Level = LogLevel.Warning, Message = "{Type} of {Assembly} is left unchecked in culture {Culture}, since a locale file it reads there could not be read: {Reason}")]
    public static partial void LocaleFileNotRead(ILogger logger, string type, string assembly, string culture, string reason);

    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "No locale file format is recorded in the application or named in the options, so no locale file is read and every lookup shows its key. The build of the application, or of the executable the runtime starts, records each format whose package it references.")]
    public static partial void NoLocaleFileFormat(ILogger logger);

    [LoggerMessage(EventId = 11, Level = LogLevel.Warning, Message = "The {Culture} text of '{Key}' of {Type} can't be evaluated, so the key's own text is shown: {Reason}")]
    public static partial void TextNotEvaluated(ILogger logger, string culture, string key, string type, string reason);
}
