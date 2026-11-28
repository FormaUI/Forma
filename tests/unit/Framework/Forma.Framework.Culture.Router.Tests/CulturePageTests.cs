namespace Forma.Framework.Culture.Router.Tests;

public sealed class CulturePageTests
{
    // The news, in English, Spanish and Hebrew, and its archive, beneath it in English and Spanish, which Hebrew lacks and
    // leads to its about page in place of.
    private static readonly CulturePage News = new()
    {
        Name = "news",
        Paths = new Dictionary<string, string> { ["en"] = "news", ["es"] = "noticias", ["he"] = "חדשות" },
    };

    private static readonly CulturePage Archive = new()
    {
        Name = "archive",
        Paths = new Dictionary<string, string> { ["en"] = "news/archive", ["es"] = "noticias/archivo" },
        Fallback = "about",
    };

    private const string HebrewNews = "%D7%97%D7%93%D7%A9%D7%95%D7%AA";

    private static CultureRouterOptions CreateOptions(CulturePrefix prefix = CulturePrefix.Always, IReadOnlyList<CulturePage>? pages = null)
        => new()
        {
            DefaultCulture = "en",
            Prefix = prefix,
            Routes = [new() { Token = "en", UICulture = new("en") }, new() { Token = "es", UICulture = new("es") }, new() { Token = "he", UICulture = new("he") }],
            Pages = pages ?? [News, Archive],
        };

    private static CultureRoute Route(CultureRouter router, string token)
        => router.FindRoute(token)!;

    public sealed class Building
    {
        [Theory]
        [InlineData("es", "/en/news/the-final", "/es/noticias/the-final")]
        [InlineData("he", "/en/news", "/he/חדשות")]
        [InlineData("en", "/es/noticias", "/en/news")]
        [InlineData("es", "/en/NEWS/the-final", "/es/noticias/the-final")]
        [InlineData("es", "/en/about", "/es/about")]
        [InlineData("es", "/en/newsletter", "/es/newsletter")]
        public void Should_build_a_declared_page_s_path_in_each_culture_keeping_what_follows_it(string token, string path, string expected)
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var built = router.GetPath(Route(router, token), path);

            // Assert
            Assert.Equal(expected, built);
        }

        [Theory]
        [InlineData("he", "en/news/the-final?page=2", "/he/" + HebrewNews + "/the-final?page=2")]
        [InlineData("es", "he/" + HebrewNews, "/es/noticias")]
        [InlineData("es", "en/news/archive/2024", "/es/noticias/archivo/2024")]
        [InlineData("en", "es/noticias/archivo", "/en/news/archive")]
        public void Should_build_a_declared_page_s_relative_url_escaped_with_its_query(string token, string relativeAddress, string expected)
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var built = router.GetUrl(Route(router, token), relativeAddress);

            // Assert
            Assert.Equal(expected, built);
        }

        [Fact]
        public void Should_lead_a_culture_without_the_page_to_its_fallback_dropping_what_follows_it()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var built = router.GetUrl(Route(router, "he"), "en/news/archive/2024?page=3");

            // Assert
            Assert.Equal("/he/about", built);
        }

        [Fact]
        public void Should_lead_a_culture_without_the_page_and_its_fallback_to_its_home_page()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions(pages: [new() { Name = "offers", Paths = new Dictionary<string, string> { ["en"] = "offers" } }]));

            // Act
            var built = router.GetUrl(Route(router, "es"), "en/offers/spring");

            // Assert
            Assert.Equal("/es", built);
        }

        [Fact]
        public void Should_leave_the_default_culture_unprefixed_under_except_default()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions(CulturePrefix.ExceptDefault));

            // Act
            var built = router.GetUrl(Route(router, "en"), "es/noticias/the-final");

            // Assert
            Assert.Equal("/news/the-final", built);
        }
    }

    public sealed class Matching
    {
        [Theory]
        [InlineData(CulturePrefix.Always, "/es/noticias/the-final", true, "/es/noticias/the-final")]
        [InlineData(CulturePrefix.Always, "/es/news/the-final", false, "/es/noticias/the-final")]
        [InlineData(CulturePrefix.Always, "/en/noticias", false, "/en/news")]
        [InlineData(CulturePrefix.Always, "/he/news/archive", false, "/he/about")]
        [InlineData(CulturePrefix.ExceptDefault, "/noticias", false, "/news")]
        [InlineData(CulturePrefix.ExceptDefault, "/news", true, "/news")]
        public void Should_take_a_declared_page_s_path_in_its_own_culture_as_the_canonical_one(CulturePrefix prefix, string requested, bool isCanonical, string canonicalPath)
        {
            // Arrange
            var router = new CultureRouter(CreateOptions(prefix));

            // Act
            var match = router.Match(requested);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(isCanonical, match.IsCanonical),
                () => Assert.Equal(canonicalPath, match.CanonicalPath));
        }

        [Fact]
        public void Should_route_the_path_the_request_named()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var match = router.Match("/es/news/the-final");

            // Assert
            Assert.Equal("/news/the-final", match.Path);
        }
    }

    public sealed class Destinations
    {
        [Theory]
        [InlineData("es", "en/news/the-final?page=2", "noticias/the-final?page=2", false)]
        [InlineData("he", "en/news/archive", "about", true)]
        [InlineData("es", "en/about?page=2", "about?page=2", false)]
        public void Should_name_where_a_page_leads_in_another_culture_and_whether_it_is_a_fallback(string token, string relativeAddress, string destination, bool isFallback)
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var found = router.GetDestination(Route(router, token), relativeAddress);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(destination, found.RelativeAddress),
                () => Assert.Equal(isFallback, found.IsFallback));
        }

        [Fact]
        public void Should_list_a_page_in_each_culture_that_has_it()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions());

            // Act
            var alternates = router.GetAlternates("en/news/archive?page=2");

            // Assert
            Assert.Equal(["en /en/news/archive?page=2", "es /es/noticias/archivo?page=2"], alternates.Select(alternate => $"{alternate.Route.Token} {alternate.Address}"));
        }

        [Fact]
        public void Should_list_an_undeclared_page_in_every_culture()
        {
            // Arrange
            var router = new CultureRouter(CreateOptions(CulturePrefix.ExceptDefault));

            // Act
            var alternates = router.GetAlternates("about");

            // Assert
            Assert.Equal(["en /about", "es /es/about", "he /he/about"], alternates.Select(alternate => $"{alternate.Route.Token} {alternate.Address}"));
        }
    }

    public sealed class Declaring
    {
        public static TheoryData<string, IReadOnlyList<CulturePage>> Rejected { get; } = new()
        {
            { "a path for a culture no route has", [new() { Name = "news", Paths = new Dictionary<string, string> { ["fr"] = "nouvelles" } }] },
            { "a path for an alias", [new() { Name = "news", Paths = new Dictionary<string, string> { ["EN"] = "news" } }] },
            { "no path", [new() { Name = "news", Paths = new Dictionary<string, string>() }] },
            { "an empty path", [new() { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "/" } }] },
            { "a path opening with a culture's token", [new() { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "es/news" } }] },
            { "a fallback opening with a culture's token", [new() { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "news" }, Fallback = "es/about" }] },
            {
                "one path two pages declare, in any case",
                [new() { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "news" } }, new() { Name = "noticias", Paths = new Dictionary<string, string> { ["es"] = "News" } }]
            },
        };

        [Theory]
        [MemberData(nameof(Rejected))]
        public void Should_reject_a_page_whose_paths_the_router_can_t_read(string reason, IReadOnlyList<CulturePage> pages)
        {
            // Act
            var thrown = Record.Exception(() => new CultureRouter(CreateOptions(pages: pages)));

            // Assert
            Assert.True(thrown is ArgumentException, $"The router took {reason}.");
        }

        [Fact]
        public void Should_take_one_path_a_page_keeps_in_several_cultures()
        {
            // Arrange
            var options = CreateOptions(pages: [new() { Name = "blog", Paths = new Dictionary<string, string> { ["en"] = "blog", ["es"] = "blog" } }]);

            // Act
            var router = new CultureRouter(options);

            // Assert
            Assert.Equal("/es/blog/spring", router.GetPath(Route(router, "es"), "/en/blog/spring"));
        }
    }
}
