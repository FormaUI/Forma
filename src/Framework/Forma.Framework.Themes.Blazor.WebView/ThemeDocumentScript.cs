namespace Forma.Framework.Themes.Blazor.WebView;

using System.Text.Encodings.Web;

/// <summary>The script that names a theme choice on a document's root, which a web view runs as each document is created and in the document it shows.</summary>
internal static class ThemeDocumentScript
{
    /// <summary>The script naming <paramref name="choice"/>'s theme, and the scheme <paramref name="registry"/> draws it in, on the document's root.</summary>
    /// <remarks>A web view can run the script before the document has its root, as WebView2 runs a document-start script, so the script names the attributes at once where the root exists, and as the parser creates it where it doesn't yet.</remarks>
    /// <param name="registry">The themes registered.</param>
    /// <param name="choice">A choice naming a registered theme.</param>
    /// <returns>The script.</returns>
    public static string Create(ThemeRegistry registry, ThemeChoice choice)
    {
        var theme = JavaScriptEncoder.Default.Encode(choice.Theme);
        var scheme = ThemeAttributes.GetSchemeValue(registry.GetDrawnScheme(choice));

        return $$"""(() => { const apply = root => { root.setAttribute('{{ThemeAttributes.Theme}}', '{{theme}}'); root.setAttribute('{{ThemeAttributes.Scheme}}', '{{scheme}}'); }; if (document.documentElement) { apply(document.documentElement); } else { new MutationObserver((_, observer) => { if (document.documentElement) { observer.disconnect(); apply(document.documentElement); } }).observe(document, { childList: true }); } })();""";
    }
}
