namespace Forma.Blazor.Browser.Tests;

using System.Text.RegularExpressions;

using static Forma.Blazor.Browser.Tests.CulturePages;

/// <summary>The culture's behavior on the Server: a switch, the document following it through navigations and updates, and the culture in the address.</summary>
public sealed class CultureTests(BrowserHost host)
{
    /// <summary>The two ways the host routes its pages: islands under a static router, and an interactive router.</summary>
    public static TheoryData<string> Routing { get; } = ["islands", "interactive"];

    /// <summary>Each way the host routes its pages, with the page loaded in Hebrew or loaded in English and switched to Hebrew in place.</summary>
    public static TheoryData<string, string> RoutingByArrival { get; } = new()
    {
        { "islands", "loaded" },
        { "interactive", "loaded" },
        { "islands", "switched" },
        { "interactive", "switched" },
    };

    /// <summary>Each way the host routes its pages in each engine: Chromium, and WebKit, the engine of Safari and of Apple's web views.</summary>
    public static TheoryData<string, string> RoutingByEngine { get; } = new()
    {
        { "islands", "chromium" },
        { "interactive", "chromium" },
        { "islands", "webkit" },
        { "interactive", "webkit" },
    };

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_follow_a_switch_to_another_culture_in_place(string routing)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await page.Locator("#typed").FillAsync("Ada");

        // Act
        await page.Locator("#lang-he").ClickAsync();

        // Assert
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        var typed = await page.Locator("#typed").InputValueAsync();
        Assert.Multiple(
            () => Assert.EndsWith("/he/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal),
            () => Assert.Equal("Ada", typed));
    }

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_switch_by_address_in_place_through_the_culture_switch(string routing)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await page.Locator("#typed").FillAsync("Ada");

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("accepted");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        var typed = await page.Locator("#typed").InputValueAsync();
        Assert.Multiple(
            () => Assert.EndsWith("/he/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal),
            () => Assert.Equal("Ada", typed));
    }

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_link_and_switch_to_the_address_the_host_gives_the_page_in_the_other_culture(string routing)
    {
        // Arrange — a page at culture/localized in English and culture/meturgam in Hebrew
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture/localized");
        await WaitForPanelAsync(page);
        var link = await page.Locator("#localized-he").GetAttributeAsync("href");

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("accepted");
        Assert.Multiple(
            () => Assert.EndsWith("/he/culture/meturgam", new Uri(link!).AbsolutePath, StringComparison.Ordinal),
            () => Assert.EndsWith("/he/culture/meturgam", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(RoutingByEngine))]
    public async Task Should_link_and_switch_to_the_path_the_host_declares_for_the_page_in_the_other_culture(string routing, string engine)
    {
        // Arrange — a page the host declares at culture/news in English and culture/hadashot in Hebrew
        var (context, page) = await OpenPageAsync(routing, engine);
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture/news");
        await WaitForPanelAsync(page);
        var link = await page.Locator("#news-he").GetAttributeAsync("href");

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("accepted");
        Assert.Multiple(
            () => Assert.EndsWith("/he/culture/hadashot", new Uri(link!).AbsolutePath, StringComparison.Ordinal),
            () => Assert.EndsWith("/he/culture/hadashot", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(RoutingByEngine))]
    public async Task Should_redirect_a_request_at_another_culture_s_path_of_a_declared_page_to_the_page_s_own(string routing, string engine)
    {
        // Arrange
        var (context, page) = await OpenPageAsync(routing, engine);
        await using var _ = context;

        // Act — the page's English path in Hebrew
        await PageNavigations.GotoAsync(page, "he/culture/news?page=2");

        // Assert
        await WaitForPanelAsync(page);
        await WaitForDocumentAsync(page, "he/rtl");
        Assert.Equal("/he/culture/hadashot?page=2", new Uri(page.Url).PathAndQuery);
    }

    [Theory]
    [MemberData(nameof(RoutingByEngine))]
    public async Task Should_land_a_link_at_another_culture_s_path_of_a_declared_page_at_the_page_s_own(string routing, string engine)
    {
        // Arrange
        var (context, page) = await OpenPageAsync(routing, engine);
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);

        // Act — the page's Hebrew path in English, which lands at its path in English
        await FollowLinkAsync(page, page.Locator("#news-at-hebrew-path"), new Regex(@"^[^/]+//[^/]+/culture/news\?page=2$"));

        // Assert
        await Assertions.Expect(page.Locator("#page")).ToHaveTextAsync("news");
        await WaitForPanelAsync(page);
        await ExpectDocumentAsync(page, "en/ltr");
    }

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_land_a_declared_page_s_link_to_its_own_path_in_another_culture_at_its_path_in_its_culture(string routing)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture/news");
        await WaitForPanelAsync(page);

        // Act — the page's Hebrew path in English, from the page itself, which lands at its path in English
        await FollowLinkAsync(page, page.Locator("#news-at-hebrew-path"), new Regex(@"^[^/]+//[^/]+/culture/news\?page=3$"));

        // Assert
        await WaitForPanelAsync(page);
        await ExpectDocumentAsync(page, "en/ltr");
    }

    [Fact]
    public async Task Should_time_out_a_switch_whose_navigation_a_guard_refuses_leaving_the_culture_as_it_was()
    {
        // Arrange — interactive routing, whose router tells nothing of a navigation a handler refuses, on the host whose switch times out
        // a second after it navigates
        var (context, page) = await host.OpenPageAsync(await host.GetSwitchTimeoutAddressAsync());
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await page.Locator("#guard-refuse").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("refusing");

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert — the guard refused the switch's navigation, which never lands, so the switch times out
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("refused");
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("timed out");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("en");
        Assert.EndsWith("/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
        Assert.DoesNotContain("/he/", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_complete_a_switch_whose_navigation_a_guard_holds_once_the_guard_lets_it_go()
    {
        // Arrange — a guard asking first, as a handler asking the reader does
        var (context, page) = await host.OpenPageAsync(await host.GetInteractiveAddressAsync());
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await page.Locator("#guard-hold").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("holding");
        await page.Locator("#switch-state").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("held");

        // Act
        await page.Locator("#guard-release").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("accepted");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        Assert.EndsWith("/he/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_take_a_switch_made_after_one_a_guard_refused_without_waiting_for_it()
    {
        // Arrange — a switch a guard refused, still waiting for a landing that never comes
        var (context, page) = await host.OpenPageAsync(await host.GetInteractiveAddressAsync());
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await page.Locator("#guard-refuse").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("refusing");
        await page.Locator("#switch-state").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("refused");
        await page.Locator("#guard-end").ClickAsync();
        await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("none");

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert — the first, still waiting, gave way to the second, which landed
        await Assertions.Expect(page.Locator("#switch-outcomes")).ToHaveTextAsync("canceled accepted");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        Assert.EndsWith("/he/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_refuse_a_pair_no_route_carries_before_anything_changes(string routing)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        await WaitForDocumentAsync(page, "en/ltr");

        // Act
        await page.Locator("#switch-unrouted").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#switch-outcome")).ToHaveTextAsync("refused");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("en");
        var document = await GetDocumentAsync(page);
        Assert.Multiple(
            () => Assert.EndsWith("/culture", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal),
            () => Assert.DoesNotContain("/he/", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal),
            () => Assert.Equal("en/ltr", document));
    }

    [Fact]
    public async Task Should_keep_the_document_through_an_enhanced_navigation_within_the_culture()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "he/culture");
        await WaitForPanelAsync(page);
        await WaitForDocumentAsync(page, "he/rtl");

        // Act
        await page.Locator("#go-other").ClickAsync();
        await Assertions.Expect(page.Locator("#page")).ToHaveTextAsync("other");

        // Assert
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        Assert.Equal("he/rtl", await GetDocumentAsync(page));
    }

    [Fact]
    public async Task Should_keep_the_document_through_a_streaming_update()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "he/culture");
        await WaitForPanelAsync(page);

        // Act
        await page.Locator("#go-streaming").ClickAsync();
        await Assertions.Expect(page.Locator("#streamed")).ToBeVisibleAsync();

        // Assert
        Assert.Equal("he/rtl", await GetDocumentAsync(page));
    }

    [Theory]
    [MemberData(nameof(Routing))]
    public async Task Should_end_rapid_switches_on_the_last(string routing)
    {
        // Arrange — every switch's navigation held until all five are made: under islands each enhanced navigation's request, under
        // interactive routing each navigation the guard holds, a newer one cancelling the one before it. Under islands a switch's click
        // abandons the navigation before it, which can go before its request does, so the requests are held as they come rather than
        // counted, and one coming once they are let go goes on
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(routing));
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "culture");
        await WaitForPanelAsync(page);
        var requests = new List<IRoute>();
        var isReleased = false;
        string[] tokens = ["he", "en", "he", "en", "he"];

        if (routing == "islands")
        {
            await page.RouteAsync(new Regex(@"/(he/)?culture$"), route =>
            {
                if (route.Request.ResourceType != "fetch")
                {
                    return route.ContinueAsync();
                }

                lock (requests)
                {
                    if (!isReleased)
                    {
                        requests.Add(route);

                        return Task.CompletedTask;
                    }
                }

                return route.ContinueAsync();
            });
        }
        else
        {
            await page.Locator("#guard-hold").ClickAsync();
            await Assertions.Expect(page.Locator("#guard-state")).ToHaveTextAsync("holding");
        }

        // Act
        foreach (var token in tokens)
        {
            await page.Locator($"#lang-{token}").ClickAsync();
        }

        if (routing == "islands")
        {
            // Every switch's click has started its navigation, abandoning the one before it; the requests made so far go on in the
            // order they were made, each but the last's abandoned for the next by the page.
            IRoute[] held;

            lock (requests)
            {
                isReleased = true;
                held = [.. requests];
            }

            foreach (var request in held)
            {
                try
                {
                    await request.ContinueAsync();
                }
                catch (PlaywrightException)
                {
                    // The page abandoned the request for a newer one.
                }
            }
        }
        else
        {
            await Assertions.Expect(page.Locator("#guard-holds")).ToHaveTextAsync(tokens.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await page.Locator("#guard-release").ClickAsync();
        }

        // Assert
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/he/culture$"));
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
    }

    [Fact]
    public async Task Should_accept_a_switch_made_while_the_browser_is_offline_once_it_is_back_before_its_circuit_noticed()
    {
        // Arrange — the circuit's connection carried through a route that holds what the server sends while the browser is away
        var stateAddress = await host.GetStateAddressAsync();
        var (context, page) = await host.OpenPageAsync(stateAddress);
        await using var _ = context;
        var connection = new HeldConnection();
        await page.RouteWebSocketAsync("**/_blazor**", connection.Carry);
        await PageNavigations.GotoAsync(page, "state");
        await WaitForPanelAsync(page);
        var key = await HoldSwitchAsync(page);
        var cancellationToken = TestContext.Current.CancellationToken;
        var settled = await host.GetDelayedSwitchesAsync(stateAddress, key, cancellationToken);
        var failed = await host.GetDelayedSwitchFailuresAsync(stateAddress, key, cancellationToken);

        // Act — the server switches while nothing it sends reaches the browser, its request held on the way, and the browser is back,
        // its circuit's connection intact, before anything could notice it had gone
        connection.Hold();
        await host.ReleaseDelayedSwitchAsync(stateAddress, key, cancellationToken);
        await connection.WaitForHeldAsync("request", cancellationToken);
        connection.Release();
        await host.WaitForDelayedSwitchAsync(stateAddress, key, settled, cancellationToken);

        // Assert
        Assert.Equal(failed, await host.GetDelayedSwitchFailuresAsync(stateAddress, key, cancellationToken));
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
    }

    [Fact]
    public async Task Should_leave_the_document_and_the_state_on_the_served_pair_after_a_switch_made_while_the_circuit_s_connection_is_down()
    {
        // Arrange — the circuit's connection carried through a route the check can drop, and the page's reconnection held until the
        // switch has settled
        var stateAddress = await host.GetStateAddressAsync();
        var (context, page) = await host.OpenPageAsync(stateAddress);
        await using var _ = context;
        var connection = new HeldConnection();
        await page.RouteWebSocketAsync("**/_blazor**", connection.Carry);
        await PageNavigations.GotoAsync(page, "state");
        await WaitForPanelAsync(page);
        var served = await GetDocumentAsync(page);
        var servedState = await page.Locator("#state").TextContentAsync();
        var key = await HoldSwitchAsync(page);
        var cancellationToken = TestContext.Current.CancellationToken;
        var settled = await host.GetDelayedSwitchesAsync(stateAddress, key, cancellationToken);
        var failed = await host.GetDelayedSwitchFailuresAsync(stateAddress, key, cancellationToken);
        var switchSettled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/_blazor/negotiate**", async route =>
        {
            await switchSettled.Task;
            await route.ContinueAsync();
        });

        // Act — the connection dropped, and the server switches once the circuit knows it did, so the switch reaches nothing in the
        // browser; then the page reconnects
        try
        {
            await connection.DropAsync();
            await host.WaitForDelayedSwitchDisconnectionAsync(stateAddress, key, cancellationToken);
            await host.ReleaseDelayedSwitchAsync(stateAddress, key, cancellationToken);
            await host.WaitForDelayedSwitchAsync(stateAddress, key, settled, cancellationToken);
        }
        finally
        {
            switchSettled.SetResult();
        }

        // Assert — the switch failed before it sent the browser anything, so nothing changes the document or the state after it
        Assert.Equal(failed + 1, await host.GetDelayedSwitchFailuresAsync(stateAddress, key, cancellationToken));
        await ExpectDocumentAsync(page, served);
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync(servedState!);
    }

    [Fact]
    public async Task Should_follow_the_culture_after_a_pause_and_a_resume()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "he/culture");
        await WaitForPanelAsync(page);

        // Act — the paused circuit's registration goes as it resumes, ahead of the resumed circuit's, which the switch waits for
        await page.EvaluateAsync("() => Blazor.pauseCircuit()");
        await page.EvaluateAsync("() => Blazor.resumeCircuit()");
        await WaitForPanelAsync(page);
        await page.Locator("#lang-en").ClickAsync();

        // Assert
        await WaitForDocumentAsync(page, "en/ltr");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("en");
    }

    /// <summary>The cultures a host switching the state alone renders every request in, named and invariant.</summary>
    public static TheoryData<string> RequestCultures { get; } = ["en-US", "invariant"];

    [Theory]
    [MemberData(nameof(RequestCultures))]
    public async Task Should_register_from_the_marker_of_the_culture_the_page_was_rendered_in_and_switch(string requestCulture)
    {
        // Arrange — a host that renders every request in the culture named, whatever the runner's
        var isInvariant = requestCulture == "invariant";
        var (context, page) = await host.OpenPageAsync(await (isInvariant ? host.GetInvariantStateAddressAsync() : host.GetStateAddressAsync()));
        await using var _ = context;
        var errors = new List<string>();
        page.Console += (_, message) => errors.Add(message.Text);
        await PageNavigations.GotoAsync(page, "state");
        await WaitForPanelAsync(page);
        var name = isInvariant ? string.Empty : requestCulture;
        var marker = page.Locator("meta[name='forma-culture']");
        var published = $"{await marker.GetAttributeAsync("data-culture")}|{await marker.GetAttributeAsync("data-ui-culture")}";
        var started = await page.Locator("#state").TextContentAsync();

        // Act
        await page.Locator("#switch-state").ClickAsync();

        // Assert — the switch is accepted only where the circuit registered with the page's coordinator
        Assert.Equal($"{name}|{name}", published);
        Assert.Equal(name, started);
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#state")).ToHaveTextAsync("he");
        Assert.DoesNotContain(errors, error => error.Contains("culture marker", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Should_show_the_served_pair_once_the_circuit_closes()
    {
        // Arrange — the state switched alone, with the server still serving English
        var (context, page) = await host.OpenPageAsync(await host.GetStateAddressAsync());
        await using var _ = context;
        await PageNavigations.GotoAsync(page, "state");
        await WaitForPanelAsync(page);
        var served = await GetDocumentAsync(page);
        await page.Locator("#switch-state").ClickAsync();
        await WaitForDocumentAsync(page, "he/rtl");

        // Act — a page without islands, whose circuit the client closes once nothing on the page needs it, letting go of its
        // registration
        await page.Locator("#go-state-static").ClickAsync();
        await Assertions.Expect(page.Locator("#page")).ToHaveTextAsync("state static");
        await WaitForRegistrationAsync(page, "server", isRegistered: false);

        // Assert
        Assert.NotEqual("he/rtl", served);
        await ExpectDocumentAsync(page, served);
    }

    [Theory]
    [MemberData(nameof(RoutingByArrival))]
    public async Task Should_show_the_reconnect_notice_in_hebrew_in_a_page_loaded_in_it_or_switched_to_it_in_place(string routing, string arrival)
    {
        // Arrange — the circuit's connection carried through a route the check drops, Blazor's waits between its attempts held, and
        // the page loaded in Hebrew, or loaded in English and switched to Hebrew in place
        var server = new DroppableServer();
        var (context, page) = await host.OpenPageAsync(await (routing == "interactive" ? host.GetInteractiveReconnectNoticeAddressAsync() : host.GetReconnectNoticeAddressAsync()));
        await using var _ = context;
        await TimerHold.InstallAsync(page, "blazor.web");
        await server.CarryAsync(page);
        await PageNavigations.GotoAsync(page, arrival == "loaded" ? "he/culture" : "culture");
        await WaitForPanelAsync(page);

        if (arrival == "switched")
        {
            await page.Locator("#lang-he").ClickAsync();
            await WaitForDocumentAsync(page, "he/rtl");
        }

        // Act
        await server.DropAsync();

        // Assert — the notice's texts, the time to Blazor's next attempt and their direction are all Hebrew, the page's culture, however
        // the page came to it
        Assert.Equal(ReconnectNotices.Hebrew, await ReconnectNotices.ExpectReconnectingInOneCultureAsync(page));
    }

    private Task<Uri> GetAddressAsync(string routing)
        => routing == "interactive" ? host.GetInteractiveAddressAsync() : host.GetAddressAsync();

    private async Task<(IBrowserContext Context, IPage Page)> OpenPageAsync(string routing, string engine)
    {
        var address = await GetAddressAsync(routing);

        return engine == "webkit" ? await host.OpenWebKitPageAsync(address) : await host.OpenPageAsync(address);
    }

    // The panel's switch held until the check releases it, and the key the check releases it and reads it by.
    private static async Task<string> HoldSwitchAsync(IPage page)
    {
        await page.Locator("#switch-later").ClickAsync();
        await Assertions.Expect(page.Locator("#held-switch")).ToHaveTextAsync("held");

        return await page.Locator("#held-switch-key").TextContentAsync() ?? string.Empty;
    }

    // A circuit's connection carried through a route: what the server sends reaches the page unless the check holds it, as nothing reaches
    // a browser that is away, and the check can drop the connection, as a network that goes does. A connection the page makes anew, as it
    // reconnects, is carried the same way.
    private sealed class HeldConnection
    {
        private readonly Lock _gate = new();
        private readonly Queue<IWebSocketFrame> _held = new();
        private TaskCompletionSource _heldChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private (IWebSocketRoute Page, IWebSocketRoute Server)? _connection;
        private bool _isHolding;

        // Carries the connection the page opens, forwarding what the server sends unless the check holds it.
        public void Carry(IWebSocketRoute page)
        {
            var server = page.ConnectToServer();
            server.OnMessage(frame =>
            {
                TaskCompletionSource heldChanged;

                lock (_gate)
                {
                    if (!_isHolding)
                    {
                        Send(page, frame);

                        return;
                    }

                    _held.Enqueue(frame);
                    heldChanged = _heldChanged;
                    _heldChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                heldChanged.SetResult();
            });

            lock (_gate)
            {
                _connection = (page, server);
            }
        }

        // From now on what the server sends is held.
        public void Hold()
        {
            lock (_gate)
            {
                _isHolding = true;
            }
        }

        // Waits until the server sent, while held, a frame naming text, as a call into the page names the function it calls, failing
        // once the server went the run's deadline without sending anything.
        public async Task WaitForHeldAsync(string text, CancellationToken cancellationToken)
        {
            var name = System.Text.Encoding.UTF8.GetBytes(text);

            while (true)
            {
                Task heldChanged;
                int count;

                lock (_gate)
                {
                    if (_held.Any(frame => frame.Binary is { } binary ? binary.AsSpan().IndexOf(name) >= 0 : frame.Text?.Contains(text, StringComparison.Ordinal) == true))
                    {
                        return;
                    }

                    heldChanged = _heldChanged.Task;
                    count = _held.Count;
                }

                try
                {
                    await heldChanged.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                }
                catch (TimeoutException exception)
                {
                    throw new TimeoutException($"The server sent no frame naming {text} while the browser was away; it sent {count} frames, and none for 30 seconds.", exception);
                }
            }
        }

        // What the server sent while held reaches the page, in order, and what it sends next reaches the page as it does.
        public void Release()
        {
            lock (_gate)
            {
                var page = _connection!.Value.Page;

                while (_held.TryDequeue(out var frame))
                {
                    Send(page, frame);
                }

                _isHolding = false;
            }
        }

        // The connection drops at both ends.
        public async Task DropAsync()
        {
            var (page, server) = _connection!.Value;
            await server.CloseAsync();
            await page.CloseAsync();
        }

        // A frame the server sends once the page's end of the connection has closed reaches nothing.
        private static void Send(IWebSocketRoute page, IWebSocketFrame frame)
        {
            try
            {
                if (frame.Binary is { } binary)
                {
                    page.Send(binary);
                }
                else
                {
                    page.Send(frame.Text!);
                }
            }
            catch (PlaywrightException)
            {
                // The page's end closed.
            }
        }
    }
}
