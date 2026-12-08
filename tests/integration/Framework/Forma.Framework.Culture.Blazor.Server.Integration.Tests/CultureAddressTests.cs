namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests;

using System.Net;
using System.Text.RegularExpressions;

using Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;
using Forma.Framework.Culture.Router;

using Microsoft.Net.Http.Headers;

public sealed partial class CultureAddressTests
{
    private const string SignInCookie = ".AspNetCore.Cookies";

    private const string AntiforgeryCookie = ".AspNetCore.Antiforgery.";

    private static async Task<Response> GetAsync(string address, CulturePrefix prefix = CulturePrefix.ExceptDefault, CultureSwitchMode switchMode = CultureSwitchMode.FullLoad, string pathBase = "", bool usesCultureRouting = true, int cultureAddressCalls = 1, RoutingPlacement routing = RoutingPlacement.After)
    {
        await using var host = await CultureLinksHost.StartAsync(prefix, switchMode, pathBase, usesCultureRouting, cultureAddressCalls, routing);
        using var response = await host.GetAsync(address);
        var page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var cookies = response.Headers.TryGetValues(HeaderNames.SetCookie, out var values) ? SetCookieHeaderValue.ParseList([.. values]) : [];

        return new Response(response.StatusCode, response.Headers.Location, response.Headers.CacheControl?.ToString(), page, cookies);
    }

    private static string GetAttribute(string tag, string name)
        => Regex.Match(tag, $"\\s{Regex.Escape(name)}=\"(?<value>[^\"]*)\"", RegexOptions.None, TimeSpan.FromSeconds(1)) is { Success: true } attribute
            ? WebUtility.HtmlDecode(attribute.Groups["value"].Value)
            : throw new InvalidOperationException($"The tag {tag} carries no {name}.");

    private static SetCookieHeaderValue GetCookie(Response response, string namePrefix)
        => response.Cookies.Single(cookie => cookie.Name.Value!.StartsWith(namePrefix, StringComparison.Ordinal));

    [Theory]
    [InlineData(CulturePrefix.ExceptDefault, CultureSwitchMode.FullLoad, "", "/he/contact", "/he/")]
    [InlineData(CulturePrefix.ExceptDefault, CultureSwitchMode.FullLoad, "", "/contact", "/")]
    [InlineData(CulturePrefix.Always, CultureSwitchMode.FullLoad, "", "/he/contact", "/he/")]
    [InlineData(CulturePrefix.Always, CultureSwitchMode.FullLoad, "", "/en/contact", "/en/")]
    [InlineData(CulturePrefix.ExceptDefault, CultureSwitchMode.InPlace, "", "/he/contact", "/he/")]
    [InlineData(CulturePrefix.ExceptDefault, CultureSwitchMode.FullLoad, "/app", "/app/he/contact", "/app/he/")]
    public async Task Should_render_a_page_at_the_address_the_reader_asked_for(CulturePrefix prefix, CultureSwitchMode switchMode, string pathBase, string address, string baseAddress)
    {
        // Act
        var response = await GetAsync(address, prefix, switchMode, pathBase);

        // Assert
        var form = Form().Match(response.Page).Value;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.Status),
            () => Assert.Equal(address, GetAttribute(form, "action")),
            () => Assert.Equal(address, GetAttribute(form, "data-address")),
            () => Assert.Equal(baseAddress, GetAttribute(form, "data-base")));
    }

    [Theory]
    [InlineData(RoutingPlacement.Implicit, "", "/he/contact", "/he/")]
    [InlineData(RoutingPlacement.Implicit, "", "/contact", "/")]
    [InlineData(RoutingPlacement.Implicit, "/app", "/app/he/contact", "/app/he/")]
    [InlineData(RoutingPlacement.Before, "", "/he/contact", "/he/")]
    [InlineData(RoutingPlacement.Before, "/app", "/app/he/contact", "/app/he/")]
    public async Task Should_render_a_page_at_the_address_the_reader_asked_for_wherever_the_application_routes(RoutingPlacement routing, string pathBase, string address, string baseAddress)
    {
        // Act
        var response = await GetAsync(address, pathBase: pathBase, routing: routing);

        // Assert
        var form = Form().Match(response.Page).Value;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.Status),
            () => Assert.Equal(address, GetAttribute(form, "action")),
            () => Assert.Equal(baseAddress, GetAttribute(form, "data-base")));
    }

    [Fact]
    public async Task Should_render_a_page_at_its_culture_address_once_however_often_culture_addresses_are_added()
    {
        // Act
        var response = await GetAsync("/he/contact", cultureAddressCalls: 2);

        // Assert
        var form = Form().Match(response.Page).Value;

        Assert.Multiple(
            () => Assert.Equal("/he/contact", GetAttribute(form, "action")),
            () => Assert.Equal("/he/", GetAttribute(form, "data-base")));
    }

    [Fact]
    public async Task Should_render_a_page_at_the_path_routing_reads_without_culture_routing()
    {
        // Act
        var response = await GetAsync("/contact", usesCultureRouting: false);

        // Assert
        var form = Form().Match(response.Page).Value;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.Status),
            () => Assert.Equal("/contact", GetAttribute(form, "action")),
            () => Assert.Equal("/", GetAttribute(form, "data-base")));
    }

    [Theory]
    [InlineData(CulturePrefix.ExceptDefault, "", "/he/contact")]
    [InlineData(CulturePrefix.Always, "", "/he/contact")]
    [InlineData(CulturePrefix.ExceptDefault, "/app", "/app/he/contact")]
    public async Task Should_mark_the_link_to_the_page_in_its_own_culture_current(CulturePrefix prefix, string pathBase, string address)
    {
        // Act
        var response = await GetAsync(address, prefix, pathBase: pathBase);

        // Assert
        var links = Links().Matches(response.Page).ToDictionary(link => link.Groups["token"].Value, link => link.Value);

        Assert.Multiple(
            () => Assert.Contains("aria-current=\"page\"", links["he"], StringComparison.Ordinal),
            () => Assert.DoesNotContain("aria-current", links["en"], StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", "/he/contact", "forma-culture-route", "/")]
    [InlineData("/app", "/app/he/contact", "forma-culture-route%2Fapp", "/app")]
    public async Task Should_write_the_culture_cookie_at_the_application_s_path_base(string pathBase, string address, string name, string path)
    {
        // Act
        var response = await GetAsync(address, pathBase: pathBase);

        // Assert
        var cookie = GetCookie(response, "forma-culture-route");

        Assert.Multiple(
            () => Assert.Equal(name, cookie.Name.Value),
            () => Assert.Equal("he", cookie.Value.Value),
            () => Assert.Equal(path, cookie.Path.Value));
    }

    [Theory]
    [InlineData("", "/he/contact", "/")]
    [InlineData("/app", "/app/he/contact", "/app")]
    public async Task Should_write_the_antiforgery_cookie_at_the_application_s_path_base(string pathBase, string address, string path)
    {
        // Act
        var response = await GetAsync(address, pathBase: pathBase);

        // Assert
        Assert.Equal(path, GetCookie(response, AntiforgeryCookie).Path.Value);
    }

    [Theory]
    [InlineData("/about")]
    [InlineData("/he/about")]
    public async Task Should_answer_a_page_without_a_form_as_cacheable_with_no_antiforgery_cookie(string address)
    {
        // Act
        var response = await GetAsync(address);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.Status),
            () => Assert.Null(response.CacheControl),
            () => Assert.DoesNotContain(response.Cookies, cookie => cookie.Name.Value!.StartsWith(AntiforgeryCookie, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("/he/signin")]
    [InlineData("/he/signout")]
    [InlineData("/signin")]
    public async Task Should_sign_a_reader_in_and_out_at_the_application_s_path_base(string address)
    {
        // Act
        var response = await GetAsync(address);

        // Assert
        Assert.Equal("/", GetCookie(response, SignInCookie).Path.Value);
    }

    [Theory]
    [InlineData("/he/secret")]
    [InlineData("/secret")]
    public async Task Should_challenge_a_reader_at_the_path_routing_reads(string address)
    {
        // Act
        var response = await GetAsync(address);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.Status),
            () => Assert.Equal("/Account/Login?ReturnUrl=%2Fsecret", response.Location?.PathAndQuery));
    }

    [GeneratedRegex("<form[^>]*>")]
    private static partial Regex Form();

    [GeneratedRegex("<a data-link=\"(?<token>[^\"]+)\"[^>]*>")]
    private static partial Regex Links();

    private sealed record Response(HttpStatusCode Status, Uri? Location, string? CacheControl, string Page, IList<SetCookieHeaderValue> Cookies);
}
