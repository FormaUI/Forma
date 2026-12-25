namespace Forma.Blazor.Components.Composer.Interop;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Composer.Plugins;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>The interop of the rich text document's preview.</summary>
internal sealed class RichTextPreview(IJSEnvironment js)
    : JSInterop(js, "./_content/Forma.Blazor.Composer/scripts/RichTextPreview.js")
{
    /// <summary>Attaches the preview to the page it lays the document out on.</summary>
    public ValueTask<bool> AttachAsync<TOwner>(ElementReference target, DotNetObjectReference<TOwner> owner)
        where TOwner : class
        => AttachCoreAsync(target, new AttachOptions<TOwner> { Owner = owner });

    /// <summary>Takes the plugins whose labels the page shows text by, in the order they match, and answers those whose pattern the browser won't compile.</summary>
    public ValueTask<string[]?> ConfigureTextLabelsAsync(IEnumerable<IComposerTextLabelPlugin> plugins)
        => InvokeAsync(
            "configureTextLabels",
            RichTextEditorJsonContext.Default.StringArray,
            [plugins.Select(plugin => new TextLabelPattern { Plugin = plugin.Id, Pattern = plugin.TextLabelPattern }).ToArray()]);

    /// <summary>Asks the plugin named <paramref name="plugin"/> again for the labels of every text it matched on the page.</summary>
    public ValueTask<bool> RefreshTextLabelsAsync(string plugin)
        => InvokeAsync("refreshTextLabels", plugin);

    /// <summary>Draws the labels of the document the page shows.</summary>
    public ValueTask<bool> MatchTextLabelsAsync()
        => InvokeAsync("matchTextLabels");

    /// <summary>A plugin's identifier and the pattern of the text it labels.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record TextLabelPattern
    {
        public required string Plugin { get; init; }

        public required string Pattern { get; init; }
    }

    /// <summary>The options the script attaches with.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record AttachOptions<TOwner>
        where TOwner : class
    {
        public required DotNetObjectReference<TOwner> Owner { get; init; }
    }
}
