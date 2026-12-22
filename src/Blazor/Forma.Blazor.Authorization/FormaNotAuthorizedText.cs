namespace Forma.Blazor.Components.Authorization;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components.Rendering;

/// <summary>The route view's own text for a refused page.</summary>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Constructed by the renderer as the route view draws it.")]
internal sealed class FormaNotAuthorizedText : FormaComponentBase
{
    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaAuthorizeRouteView);

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddContent(0, L["Not authorized"]);
    }
}
