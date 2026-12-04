namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

using Forma.Framework.Culture.Router;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

/// <summary>The document every page renders: a link to the current page in each culture, as a language menu draws one.</summary>
public sealed class CultureLinksDocument : ComponentBase
{
    [Inject] private CultureRouter Router { get; set; } = default!;

    [Inject] private CultureSwitcher Switcher { get; set; } = default!;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        foreach (var route in Router.Routes)
        {
            builder.OpenElement(0, "a");
            builder.AddAttribute(1, "hreflang", route.Token);
            builder.AddAttribute(2, "href", Switcher.GetUri(route).PathAndQuery);
            builder.CloseElement();
        }
    }
}

/// <summary>A page rendered at its own address.</summary>
[Route("/about")]
public sealed class AboutPage : ComponentBase;

/// <summary>The page a status code's response draws, rendered for the address the request was re-executed from.</summary>
[Route("/status/{code:int}")]
public sealed class StatusPage : ComponentBase
{
    /// <summary>The status the response was answered with.</summary>
    [Parameter] public int Code { get; set; }
}

/// <summary>The page a failure's response draws, rendered for the address the request was re-executed from.</summary>
[Route("/error")]
public sealed class ErrorPage : ComponentBase;
