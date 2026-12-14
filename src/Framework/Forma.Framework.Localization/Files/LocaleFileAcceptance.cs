namespace Forma.Framework.Localization.Files;

/// <summary>Whether the runtime accepts a locale file.</summary>
public enum LocaleFileAcceptance
{
    /// <summary>The runtime reads the file in the culture inspected.</summary>
    Accepted,

    /// <summary>The runtime refuses the file.</summary>
    Refused,

    /// <summary>The runtime reads the file in the culture it declares, which no culture was given to check.</summary>
    CultureUnchecked,
}
