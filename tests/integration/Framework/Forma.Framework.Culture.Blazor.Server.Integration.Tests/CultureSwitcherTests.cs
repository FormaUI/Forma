namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests;

using System.Net;
using System.Text.RegularExpressions;

using Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

public sealed partial class CultureSwitcherTests
{
    private static async Task<(HttpStatusCode Status, IReadOnlyDictionary<string, string> Links)> GetLinksAsync(string address)
    {
        await using var host = await CultureLinksHost.StartAsync();
        using var response = await host.GetAsync(address);
        var page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        return (response.StatusCode, CultureLinks().Matches(page).ToDictionary(link => link.Groups["token"].Value, link => WebUtility.HtmlDecode(link.Groups["address"].Value)));
    }

    [Theory]
    [InlineData("/he/nowhere?page=2", "/nowhere?page=2", "/he/nowhere?page=2")]
    [InlineData("/nowhere", "/nowhere", "/he/nowhere")]
    public async Task Should_link_a_status_codes_page_to_the_address_the_reader_asked_for_in_each_culture(string address, string english, string hebrew)
    {
        // Act
        var (status, links) = await GetLinksAsync(address);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.NotFound, status),
            () => Assert.Equal(english, links["en"]),
            () => Assert.Equal(hebrew, links["he"]));
    }

    [Fact]
    public async Task Should_link_a_failures_page_to_the_address_the_reader_asked_for_in_each_culture()
    {
        // Act
        var (status, links) = await GetLinksAsync($"/he{CultureLinksHost.FailingPath}?id=3");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.InternalServerError, status),
            () => Assert.Equal($"{CultureLinksHost.FailingPath}?id=3", links["en"]),
            () => Assert.Equal($"/he{CultureLinksHost.FailingPath}?id=3", links["he"]));
    }

    [Fact]
    public async Task Should_link_a_page_rendered_at_its_own_address_to_that_address_in_each_culture()
    {
        // Act
        var (status, links) = await GetLinksAsync("/he/about?tab=2");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, status),
            () => Assert.Equal("/about?tab=2", links["en"]),
            () => Assert.Equal("/he/about?tab=2", links["he"]));
    }

    [GeneratedRegex("<a hreflang=\"(?<token>[^\"]+)\" href=\"(?<address>[^\"]*)\"")]
    private static partial Regex CultureLinks();
}
