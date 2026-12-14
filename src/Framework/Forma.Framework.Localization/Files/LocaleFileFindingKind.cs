namespace Forma.Framework.Localization.Files;

/// <summary>What a finding about a locale file is, shared by every format.</summary>
public enum LocaleFileFindingKind
{
    /// <summary>Parsing stopped where the finding is.</summary>
    Unreadable,

    /// <summary>The file's shape is wrong.</summary>
    Structure,

    /// <summary>A construct the runtime defines, written wrongly.</summary>
    Invalid,

    /// <summary>A construct the runtime defines nothing for.</summary>
    Unrecognized,

    /// <summary>A construct the runtime defines, at a value this version doesn't read.</summary>
    Unsupported,
}
