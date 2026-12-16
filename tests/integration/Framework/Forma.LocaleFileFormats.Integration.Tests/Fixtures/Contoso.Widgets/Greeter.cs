namespace Contoso.Widgets;

using Forma.Framework.Localization;

/// <summary>Greets the reader in the culture in force, from the library's own locale files.</summary>
public static class Greeter
{
    /// <summary>The greeting.</summary>
    /// <param name="factory">The factory the greeting's locale is created from.</param>
    /// <returns>The greeting's text.</returns>
    public static string Greet(IStringLocaleFactory factory)
        => factory.Create(typeof(Greeter))["Hello"];
}
