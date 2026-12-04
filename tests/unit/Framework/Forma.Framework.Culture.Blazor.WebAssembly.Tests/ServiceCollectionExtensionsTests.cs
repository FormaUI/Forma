namespace Forma.Framework.Culture.Blazor.WebAssembly.Tests;

using System.Globalization;

using Forma.Framework.Culture.Browser.Interop;
using Forma.Framework.Culture.Router;
using Forma.Tests.Culture;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.JSInterop;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider CreateServices(FakeCultureCoordinatorBrowser browser, CultureArrangement arrangement = CultureArrangement.Coordinated, CultureSwitchPolicy? policy = null, bool isRouted = false, ICultureProvider? cultureProvider = null)
    {
        var services = new ServiceCollection()
            .AddSingleton<IJSRuntime>(browser.Runtime)
            .AddSingleton<NavigationManager>(new FakeNavigationManager(new Uri("https://example.com/app/"), new Uri("https://example.com/app/")));

        if (cultureProvider is not null)
        {
            services.AddSingleton(cultureProvider);
        }

        if (isRouted)
        {
            services.AddFormaCultureRouting(new CultureRouterOptions { DefaultCulture = "en", Routes = [new() { Token = "en", UICulture = new("en") }] });
        }

        return services.AddFormaCultureWebAssemblyIntegration(arrangement, policy).BuildServiceProvider();
    }

    // The runtime starts its hosted services from its root provider, apart from the scope its components resolve from.
    private static async Task StartAsync(ServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>())
        {
            await service.StartAsync(TestContext.Current.CancellationToken);
        }
    }

    private static object GetStart(FakeCultureCoordinatorBrowser browser)
        => Assert.Single(browser.Module.Recorder.GetCalls("register")).Arguments[3]!;

    private static IReadOnlyDictionary<string, string> GetStartAttributes(FakeCultureCoordinatorBrowser browser, string name)
        => (IReadOnlyDictionary<string, string>)InteropPayload.GetValue(GetStart(browser), name)!;

    private static string GetDefaults()
        => $"{CultureInfo.DefaultThreadCurrentCulture?.Name}/{CultureInfo.DefaultThreadCurrentUICulture?.Name}";

    private static string GetPatterns(ICultureState state)
        => $"{state.Culture.DateTimeFormat.ShortTimePattern}/{state.UICulture.DateTimeFormat.ShortTimePattern}";

    private static string GetDefaultPatterns()
        => $"{CultureInfo.DefaultThreadCurrentCulture?.DateTimeFormat.ShortTimePattern}/{CultureInfo.DefaultThreadCurrentUICulture?.DateTimeFormat.ShortTimePattern}";

    public sealed class Coordinated : IDisposable
    {
        private readonly ProcessCultureFixture _cultures = new();

        public void Dispose()
            => _cultures.Dispose();

        [Fact]
        public async Task Should_register_the_runtime_with_the_page_s_coordinator_as_it_starts_and_adopt_the_page_s_pair()
        {
            // Arrange — a runtime that starts in English, on a page the server rendered in Hebrew text with German formats
            var browser = new FakeCultureCoordinatorBrowser("de-DE", "he");
            await using var provider = CreateServices(browser);
            await using var scope = provider.CreateAsyncScope();

            // Act
            await StartAsync(provider);

            // Assert
            var state = scope.ServiceProvider.GetRequiredService<ICultureState>();
            Assert.Multiple(
                () => Assert.Equal("de-DE/he", $"{state.Culture.Name}/{state.UICulture.Name}"),
                () => Assert.Equal("de-DE/he", GetDefaults()));
        }

        [Fact]
        public async Task Should_hold_the_provider_s_cultures_for_the_page_s_pair_and_set_the_process_s_defaults_to_them()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser("de-DE", "he");
            await using var provider = CreateServices(browser, cultureProvider: new FakeCultureProvider());
            await using var scope = provider.CreateAsyncScope();

            // Act
            await StartAsync(provider);

            // Assert
            var state = scope.ServiceProvider.GetRequiredService<ICultureState>();
            var patterns = $"{FakeCultureProvider.ShortTimePattern}/{FakeCultureProvider.ShortTimePattern}";
            Assert.Multiple(
                () => Assert.Equal("de-DE/he", $"{state.Culture.Name}/{state.UICulture.Name}"),
                () => Assert.Equal(patterns, GetPatterns(state)),
                () => Assert.Equal(patterns, GetDefaultPatterns()));
        }

        [Fact]
        public async Task Should_carry_the_runtime_s_pair_and_the_state_policy_for_a_page_no_server_published()
        {
            // Arrange
            using var hebrew = new CultureFixture("he");
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = provider.CreateAsyncScope();

            // Act
            await StartAsync(provider);

            // Assert
            var marker = GetStartAttributes(browser, "marker");
            Assert.Multiple(
                () => Assert.Equal("he/he", $"{marker["data-culture"]}/{marker["data-ui-culture"]}"),
                () => Assert.Equal("state", Assert.Single(GetStartAttributes(browser, "policy")).Value),
                () => Assert.Equal("rtl", InteropPayload.GetValue(GetStart(browser), "direction")));
        }

        [Fact]
        public async Task Should_carry_the_policy_the_client_gives()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser, policy: new CultureSwitchPolicy { Persistence = CultureSwitchPersistence.Cookie, CookieName = "culture" });
            await using var scope = provider.CreateAsyncScope();

            // Act
            await StartAsync(provider);

            // Assert
            var policy = GetStartAttributes(browser, "policy");
            Assert.Equal("cookie culture", $"{policy["content"]} {policy["data-name"]}");
        }

        [Fact]
        public async Task Should_carry_the_address_policy_under_the_application_s_root_where_culture_addresses_are_registered()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser, isRouted: true);
            await using var scope = provider.CreateAsyncScope();

            // Act
            await StartAsync(provider);

            // Assert
            var policy = GetStartAttributes(browser, "policy");
            Assert.Equal("address /app/", $"{policy["content"]} {policy["data-root"]}");
        }

        [Fact]
        public async Task Should_go_on_in_the_pair_it_started_in_where_the_registration_fails()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser("he");
            browser.FailNext("register", new JSException("The page carries no valid culture marker."));
            await using var provider = CreateServices(browser);
            await using var scope = provider.CreateAsyncScope();

            // Act
            var exception = await Record.ExceptionAsync(() => StartAsync(provider));

            // Assert
            Assert.Multiple(
                () => Assert.Null(exception),
                () => Assert.Equal("en-US", scope.ServiceProvider.GetRequiredService<ICultureState>().UICulture.Name));
        }

        [Fact]
        public async Task Should_switch_through_the_page_s_coordinator_and_set_the_process_s_defaults_to_the_accepted_pair()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = provider.CreateAsyncScope();
            await StartAsync(provider);

            // Act
            await scope.ServiceProvider.GetRequiredService<ICultureSwitch>().SwitchAsync(CultureInfo.GetCultureInfo("de-DE"), CultureInfo.GetCultureInfo("he"));

            // Assert
            Assert.Multiple(
                () => Assert.Equal(("de-DE", "he", 1), browser.Accepted),
                () => Assert.Equal("de-DE/he", GetDefaults()));
        }

        [Fact(Timeout = 30_000)]
        public async Task Should_leave_the_runtime_in_the_later_of_two_switches_made_while_it_starts()
        {
            // Arrange — the runtime's registration still under way, which both switches wait for
            var browser = new FakeCultureCoordinatorBrowser();
            browser.HoldRegistrations();
            await using var provider = CreateServices(browser);
            await using var scope = provider.CreateAsyncScope();
            var starting = StartAsync(provider);
            var cultureSwitch = scope.ServiceProvider.GetRequiredService<ICultureSwitch>();
            var germanSwitch = cultureSwitch.SwitchAsync(CultureInfo.GetCultureInfo("de-DE"));
            var hebrewSwitch = cultureSwitch.SwitchAsync(CultureInfo.GetCultureInfo("he"));

            // Act
            browser.AnswerRegistrations();
            await starting.WaitAsync(TestContext.Current.CancellationToken);
            var germanFailure = await Record.ExceptionAsync(() => germanSwitch.WaitAsync(TestContext.Current.CancellationToken));
            await hebrewSwitch.WaitAsync(TestContext.Current.CancellationToken);

            // Assert — whichever request reached the page first
            Assert.Multiple(
                () => Assert.Equal([("de-DE", "de-DE", 1), ("he", "he", 2)], browser.Requested.OrderBy(request => request.Order)),
                () => Assert.True(germanFailure is null or OperationCanceledException, $"The earlier switch failed: {germanFailure}"),
                () => Assert.Equal("he/he", $"{browser.Accepted.Culture}/{browser.Accepted.UICulture}"));
        }
    }

    public sealed class Independent : IDisposable
    {
        private readonly ProcessCultureFixture _cultures = new();

        public void Dispose()
            => _cultures.Dispose();

        [Fact]
        public async Task Should_switch_the_runtime_alone_to_the_provider_s_cultures()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser, CultureArrangement.Independent, cultureProvider: new FakeCultureProvider());
            await using var scope = provider.CreateAsyncScope();
            await StartAsync(provider);

            // Act
            await scope.ServiceProvider.GetRequiredService<ICultureSwitch>().SwitchAsync(CultureInfo.GetCultureInfo("he"));

            // Assert
            var patterns = $"{FakeCultureProvider.ShortTimePattern}/{FakeCultureProvider.ShortTimePattern}";
            Assert.Multiple(
                () => Assert.Equal(patterns, GetPatterns(scope.ServiceProvider.GetRequiredService<ICultureState>())),
                () => Assert.Equal(patterns, GetDefaultPatterns()));
        }

        [Fact]
        public async Task Should_switch_the_runtime_alone_and_set_the_process_s_defaults_to_its_pair()
        {
            // Arrange
            var browser = new FakeCultureCoordinatorBrowser();
            await using var provider = CreateServices(browser, CultureArrangement.Independent);
            await using var scope = provider.CreateAsyncScope();
            await StartAsync(provider);

            // Act
            await scope.ServiceProvider.GetRequiredService<ICultureSwitch>().SwitchAsync(CultureInfo.GetCultureInfo("he"));

            // Assert
            var state = scope.ServiceProvider.GetRequiredService<ICultureState>();
            Assert.Multiple(
                () => Assert.Equal("he/he", $"{state.Culture.Name}/{state.UICulture.Name}"),
                () => Assert.Equal("he/he", $"{CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}"),
                () => Assert.Equal("he/he", GetDefaults()),
                () => Assert.Empty(browser.Runtime.Recorder.GetCalls("import")));
        }

        [Fact]
        public void Should_reject_a_switch_policy()
        {
            // Act
            var exception = Record.Exception(() => new ServiceCollection().AddFormaCultureWebAssemblyIntegration(CultureArrangement.Independent, CultureSwitchPolicy.Default));

            // Assert
            Assert.IsType<InvalidOperationException>(exception);
        }
    }

    public sealed class Registration
    {
        [Fact]
        public void Should_hold_one_culture_state_and_registration_for_the_runtime_with_culture_routing_registered_first()
        {
            // Act
            var services = new ServiceCollection()
                .AddFormaCultureRouting(new CultureRouterOptions { DefaultCulture = "en", Routes = [new() { Token = "en", UICulture = new("en") }] })
                .AddFormaCultureWebAssemblyIntegration();

            // Assert
            Assert.Multiple(
                () => Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ICultureState)).Lifetime),
                () => Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, descriptor => descriptor.ServiceType == typeof(CultureCoordinatorRegistration)).Lifetime));
        }
    }

    public sealed class Arrangement
    {
        [Fact]
        public void Should_reject_an_arrangement_it_does_not_name()
        {
            // Act
            var exception = Record.Exception(() => new ServiceCollection().AddFormaCultureWebAssemblyIntegration((CultureArrangement)7));

            // Assert
            Assert.IsType<ArgumentOutOfRangeException>(exception);
        }
    }
}
