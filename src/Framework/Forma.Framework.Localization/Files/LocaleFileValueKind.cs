namespace Forma.Framework.Localization.Files;

/// <summary>The kind of value a locale file gives a name.</summary>
public enum LocaleFileValueKind
{
    /// <summary>Text.</summary>
    Text,

    /// <summary>A null, which says the text is the key itself.</summary>
    Null,

    /// <summary>A section, holding members of its own.</summary>
    Section,

    /// <summary>A value the format writes that the runtime doesn't read, such as a number, a Boolean or an array.</summary>
    Other,
}
