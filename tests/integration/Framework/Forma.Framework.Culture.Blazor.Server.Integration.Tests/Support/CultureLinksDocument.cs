namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

using System.Security.Claims;

using Forma.Framework.Culture.Router;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Http;

/// <summary>The document every page renders: a link to the current page in each culture, as a language menu draws one, and the page its address routes to.</summary>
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

        builder.OpenComponent<Microsoft.AspNetCore.Components.Routing.Router>(3);
        builder.AddComponentParameter(4, nameof(Microsoft.AspNetCore.Components.Routing.Router.AppAssembly), typeof(CultureLinksDocument).Assembly);
        builder.AddComponentParameter(5, nameof(Microsoft.AspNetCore.Components.Routing.Router.Found), (RenderFragment<RouteData>)(routeData => found =>
        {
            found.OpenComponent<RouteView>(0);
            found.AddComponentParameter(1, nameof(RouteView.RouteData), routeData);
            found.CloseComponent();
        }));
        builder.CloseComponent();
    }
}

/// <summary>A page rendered at its own address.</summary>
[Route("/about")]
public sealed class AboutPage : ComponentBase;

/// <summary>A page with a form, which shows the address it stands at and links to itself in each culture.</summary>
[Route("/contact")]
public sealed class ContactPage : ComponentBase
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private CultureRouter Router { get; set; } = default!;

    [Inject] private CultureSwitcher Switcher { get; set; } = default!;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.OpenElement(0, "form");
        builder.AddAttribute(1, "method", "post");
        builder.AddAttribute(2, "data-address", new Uri(Navigation.Uri).PathAndQuery);
        builder.AddAttribute(3, "data-base", new Uri(Navigation.BaseUri).AbsolutePath);
        builder.AddAttribute(4, "onsubmit", EventCallback.Factory.Create(this, static () => { }));
        builder.AddNamedEvent("onsubmit", "contact");
        builder.OpenComponent<AntiforgeryToken>(5);
        builder.CloseComponent();
        builder.CloseElement();

        foreach (var route in Router.Routes)
        {
            builder.OpenComponent<NavLink>(6);
            builder.AddAttribute(7, "data-link", route.Token);
            builder.AddAttribute(8, "href", Switcher.GetUri(route).PathAndQuery);
            builder.AddComponentParameter(9, nameof(NavLink.Match), NavLinkMatch.All);
            builder.CloseComponent();
        }
    }
}

/// <summary>A page that signs the reader in as it renders.</summary>
[Route("/signin")]
public sealed class SignInPage : ComponentBase
{
    [CascadingParameter] private HttpContext HttpContext { get; set; } = default!;

    /// <inheritdoc />
    protected override Task OnInitializedAsync()
        => HttpContext.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "reader")], "check")));
}

/// <summary>A page that signs the reader out as it renders.</summary>
[Route("/signout")]
public sealed class SignOutPage : ComponentBase
{
    [CascadingParameter] private HttpContext HttpContext { get; set; } = default!;

    /// <inheritdoc />
    protected override Task OnInitializedAsync()
        => HttpContext.SignOutAsync();
}

/// <summary>A page a reader must be signed in to see.</summary>
[Route("/secret")]
[Authorize]
public sealed class SecretPage : ComponentBase;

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
