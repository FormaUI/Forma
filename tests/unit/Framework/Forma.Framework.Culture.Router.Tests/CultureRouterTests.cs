namespace Forma.Framework.Culture.Router.Tests;

using System.Globalization;

public sealed class CultureRouterTests
{
    [Fact]
    public void Should_reject_a_default_culture_that_is_not_a_registered_token()
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = "es",
            Routes = [new() { Token = "en", UICulture = new("en") }]
        };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Fact]
    public void Should_reject_a_default_culture_that_only_matches_an_alias()
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = "es-419",
            Routes = [new() { Token = "es", UICulture = new("es-419"), HrefLang = "es", Aliases = ["es-419"] }]
        };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2_147_484)]
    public void Should_reject_a_switch_timeout_a_browser_s_timer_can_t_hold(int seconds)
    {
        // Arrange — no time, or past the 2^31 - 1 milliseconds a timer holds
        var options = new CultureRouterOptions
        {
            DefaultCulture = "en",
            Routes = [new() { Token = "en", UICulture = new("en") }],
            SwitchTimeout = TimeSpan.FromSeconds(seconds),
        };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(thrown);
    }

    [Fact]
    public void Should_reject_an_empty_culture_set()
    {
        // Arrange
        var options = new CultureRouterOptions { DefaultCulture = "en", Routes = [] };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Theory]
    [InlineData("he", "es")]
    [InlineData("es", "es")]
    public void Should_reject_a_token_claimed_by_more_than_one_culture(string first, string second)
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en"), Aliases = [first] },
                new() { Token = "he", UICulture = new("he"), Aliases = [second] }
            ]
        };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    // Google supports neither a UN M.49 region such as 419 nor a three-letter language.
    [Theory]
    [InlineData("es-419")]
    [InlineData("spa")]
    [InlineData("es-latam")]
    [InlineData("es\n")]
    public void Should_reject_a_token_that_is_not_a_usable_hreflang(string token)
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en") },
                new() { Token = token, UICulture = new("es-419") }
            ]
        };

        // Act
        var thrown = Record.Exception(() => new CultureRouter(options));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("en-GB")]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hant-TW")]
    public void Should_accept_a_language_with_an_optional_script_and_region(string token)
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = token,
            Routes = [new() { Token = token, UICulture = new("en") }]
        };

        // Act
        var router = new CultureRouter(options);

        // Assert
        Assert.Equal(token, router.DefaultRoute.Token);
    }

    [Fact]
    public void Should_accept_an_unusable_token_carrying_an_explicit_hreflang()
    {
        // Arrange
        var options = new CultureRouterOptions
        {
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en") },
                new() { Token = "latam", UICulture = new("es-419"), HrefLang = "es" }
            ]
        };

        // Act
        var router = new CultureRouter(options);

        // Assert
        Assert.Equal("es", router.Routes[1].HrefLang);
    }

    [Theory]
    [InlineData(CulturePrefix.ExceptDefault, "en", "/file-viewer", "/file-viewer")]
    [InlineData(CulturePrefix.ExceptDefault, "he", "/file-viewer", "/he/file-viewer")]
    [InlineData(CulturePrefix.ExceptDefault, "en", "/", "/")]
    [InlineData(CulturePrefix.ExceptDefault, "he", "/", "/he")]
    [InlineData(CulturePrefix.Always, "en", "/file-viewer", "/en/file-viewer")]
    [InlineData(CulturePrefix.Always, "en", "/", "/en")]
    public void Should_build_the_path_addressing_a_culture(CulturePrefix prefix, string token, string path, string expected)
    {
        // Arrange
        var router = CreateRouter(prefix);
        var route = router.Routes.Single(culture => culture.Token == token);

        // Act
        var result = router.GetPath(route, path);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("he", "/es/file-viewer", "/he/file-viewer")]
    [InlineData("en", "/he/file-viewer", "/file-viewer")]
    public void Should_strip_an_existing_culture_segment_before_prefixing(string token, string path, string expected)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);
        var route = router.Routes.Single(culture => culture.Token == token);

        // Act
        var result = router.GetPath(route, path);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("/he/file-viewer", "he", "/file-viewer")]
    [InlineData("/es-419/file-viewer", "es", "/file-viewer")]
    [InlineData("/HE/file-viewer", "he", "/file-viewer")]
    [InlineData("/he", "he", "/")]
    public void Should_match_a_known_culture_and_strip_it_from_the_path(string requested, string token, string remainder)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var match = router.Match(requested);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.Equal(token, match.Route.Token);
            Assert.Equal(remainder, match.Path);
        });
    }

    [Theory]
    [InlineData("/file-viewer")]
    [InlineData("/xx/file-viewer")]
    [InlineData("/")]
    public void Should_leave_a_path_that_names_no_culture_intact(string requested)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var match = router.Match(requested);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.Equal(router.DefaultRoute, match.Route);
            Assert.Equal(requested, match.Path);
        });
    }

    [Theory]
    [InlineData(CulturePrefix.ExceptDefault, "/file-viewer", true)]
    [InlineData(CulturePrefix.ExceptDefault, "/en/file-viewer", false)]
    [InlineData(CulturePrefix.ExceptDefault, "/he/file-viewer", true)]
    [InlineData(CulturePrefix.ExceptDefault, "/HE/file-viewer", false)]
    [InlineData(CulturePrefix.ExceptDefault, "/es-419/file-viewer", false)]
    [InlineData(CulturePrefix.Always, "/en/file-viewer", true)]
    [InlineData(CulturePrefix.Always, "/file-viewer", false)]
    [InlineData(CulturePrefix.Always, "/xx/file-viewer", false)]
    public void Should_report_whether_the_requested_address_is_canonical(CulturePrefix prefix, string requested, bool expected)
    {
        // Arrange
        var router = CreateRouter(prefix);

        // Act
        var match = router.Match(requested);

        // Assert
        Assert.Equal(expected, match.IsCanonical);
    }

    [Fact]
    public void Should_provide_the_canonical_path_for_a_non_canonical_address()
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var match = router.Match("/es-419/file-viewer");

        // Assert
        Assert.Equal("/es/file-viewer", match.CanonicalPath);
    }

    // A segment equal to a registered token is always a culture, so two in a row name no address.
    [Theory]
    [InlineData("/he/es")]
    [InlineData("/he/en/file-viewer")]
    [InlineData("/es/es-419")]
    [InlineData("/HE/EN")]
    public void Should_reject_a_path_naming_consecutive_cultures(string requested)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var thrown = Record.Exception(() => router.Match(requested));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Fact]
    public void Should_reject_building_a_path_naming_consecutive_cultures()
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);
        var he = router.Routes.Single(route => route.Token == "he");

        // Act
        var thrown = Record.Exception(() => router.GetPath(he, "/en/es"));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Fact]
    public void Should_reject_building_a_url_naming_consecutive_cultures()
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);
        var he = router.Routes.Single(route => route.Token == "he");

        // Act
        var thrown = Record.Exception(() => router.GetUrl(he, "en/es?tab=2"));

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    // A culture further along the path is an ordinary segment.
    [Theory]
    [InlineData("/he")]
    [InlineData("/he/file-viewer")]
    [InlineData("/he/english")]
    [InlineData("/file-viewer/en")]
    public void Should_accept_a_path_without_consecutive_cultures(string requested)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act & Assert
        Assert.False(router.HasConsecutiveCultures(requested));
    }

    [Fact]
    public void Should_build_a_relative_url_including_the_query_string()
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);
        var he = router.Routes.Single(route => route.Token == "he");

        // Act
        var url = router.GetUrl(he, "es/file-viewer?tab=2");

        // Assert
        Assert.Equal("/he/file-viewer?tab=2", url);
    }

    [Theory]
    [InlineData(CulturePrefix.ExceptDefault, "he", "he", "/app/he/file-viewer?tab=2")]
    [InlineData(CulturePrefix.ExceptDefault, "de-DE", "he", "/app/he-de/file-viewer?tab=2")]
    [InlineData(CulturePrefix.ExceptDefault, "en", "en", "/app/file-viewer?tab=2")]
    [InlineData(CulturePrefix.ExceptDefault, "fr", "fr", "/app/file-viewer?tab=2")]
    [InlineData(CulturePrefix.Always, "en", "en", "/app/en/file-viewer?tab=2")]
    public void Should_address_a_page_under_the_root_in_the_route_carrying_a_pair_or_the_default_route(CulturePrefix prefix, string culture, string uiCulture, string expected)
    {
        // Arrange
        var router = CreateRouter(prefix);

        // Act
        var address = router.GetAddress("/app/", "file-viewer?tab=2", new CultureInfo(culture), new CultureInfo(uiCulture));

        // Assert
        Assert.Equal(expected, address);
    }

    [Theory]
    [InlineData("he", "he", "he")]
    [InlineData("HE", "HE", "he")]
    [InlineData("es-419", "es-419", "es")]
    [InlineData("de-DE", "he", "he-de")]
    public void Should_find_the_route_carrying_a_pair(string culture, string uiCulture, string token)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var route = router.FindRoute(CultureInfo.GetCultureInfo(culture), CultureInfo.GetCultureInfo(uiCulture));

        // Assert
        Assert.Equal(token, route?.Token);
    }

    [Theory]
    [InlineData("fr", "fr")]
    [InlineData("he", "de-DE")]
    [InlineData("en", "he")]
    public void Should_find_no_route_for_a_pair_none_carries(string culture, string uiCulture)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var route = router.FindRoute(CultureInfo.GetCultureInfo(culture), CultureInfo.GetCultureInfo(uiCulture));

        // Assert
        Assert.Null(route);
    }

    [Theory]
    [InlineData("he", "he")]
    [InlineData("HE", "he")]
    [InlineData("es-419", "es")]
    [InlineData("xx", null)]
    public void Should_find_the_route_a_token_or_alias_selects_in_any_case(string token, string? expected)
    {
        // Arrange
        var router = CreateRouter(CulturePrefix.ExceptDefault);

        // Act
        var route = router.FindRoute(token);

        // Assert
        Assert.Equal(expected, route?.Token);
    }

    [Fact]
    public void Should_take_a_routes_ui_culture_as_its_culture_where_it_names_none()
    {
        // Arrange
        var route = new CultureRoute { Token = "he", UICulture = CultureInfo.GetCultureInfo("he") };

        // Act
        var culture = route.Culture;

        // Assert
        Assert.Equal("he", culture.Name);
    }

    private static CultureRouter CreateRouter(CulturePrefix prefix)
        => new(new CultureRouterOptions
        {
            Prefix = prefix,
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en") },
                new() { Token = "he", UICulture = new("he") },
                new() { Token = "es", UICulture = new("es-419"), HrefLang = "es", Aliases = ["es-419"] },
                new() { Token = "he-de", Culture = new("de-DE"), UICulture = new("he"), HrefLang = "he" }
            ]
        });
}
