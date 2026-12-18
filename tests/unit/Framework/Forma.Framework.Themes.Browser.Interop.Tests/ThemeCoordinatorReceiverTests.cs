namespace Forma.Framework.Themes.Browser.Interop.Tests;

using Forma.Framework.Localization;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class ThemeCoordinatorReceiverTests
{
    private static ThemeRegistry CreateRegistry()
    {
        var options = new ThemeOptions { Default = new ThemeChoice("harbor", ColorSchemePreference.System) };
        options.Add(new ThemeDefinition("harbor", LocalizableText.For<ThemeCoordinatorReceiverTests>("Harbor"), ColorSchemes.Light | ColorSchemes.Dark, "harbor.css"));

        return new ThemeRegistry(options);
    }

    private static ThemeCoordinatorRegistration CreateRegistration(ILoggerFactory loggerFactory, IThemePreferenceStore store)
        => new(
            new IgnoredThemeStateIntegration(),
            CreateRegistry(),
            new RecordingJSRuntime((identifier, _) => throw new InvalidOperationException($"The test runs no script, so '{identifier}' isn't called.")),
            new Logger<ThemeCoordinatorRegistration>(loggerFactory),
            store);

    [Fact]
    public async Task Should_refuse_a_switch_as_unavailable_where_its_registration_failed_as_it_started()
    {
        // Arrange — a runtime whose connection is down fails the registration before it waits on anything
        using var loggerFactory = new FakeLoggerFactory();
        await using var registration = new ThemeCoordinatorRegistration(
            new IgnoredThemeStateIntegration(),
            CreateRegistry(),
            FakeJSRuntime.Throwing(new JSDisconnectedException("The circuit is gone.")),
            new Logger<ThemeCoordinatorRegistration>(loggerFactory),
            new RecordingThemePreferenceStore());
        var registering = registration.RegisterAsync();

        // Act
        var exception = await Record.ExceptionAsync(() => registration.RequestAsync(new ThemeChoice("harbor", ColorSchemePreference.Dark)));

        // Assert
        Assert.Multiple(
            () => Assert.True(registering.IsFaulted),
            () => Assert.IsType<InvalidOperationException>(exception));
    }

    [Theory]
    [InlineData(9_007_199_254_740_992)]
    [InlineData(long.MaxValue)]
    public async Task Should_refuse_and_log_a_write_at_a_revision_past_the_highest_a_preference_takes(long revision)
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        var store = new RecordingThemePreferenceStore();
        await using var registration = CreateRegistration(loggerFactory, store);

        // Act
        var exception = await Record.ExceptionAsync(() => new ThemeCoordinatorReceiver(registration).WriteStoreAsync("harbor", "dark", revision));

        // Assert
        Assert.Multiple(
            () => Assert.Null(exception),
            () => Assert.Empty(store.Writes),
            () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("which was refused", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Should_write_the_store_at_the_highest_revision_a_preference_takes()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        var store = new RecordingThemePreferenceStore();
        await using var registration = CreateRegistration(loggerFactory, store);

        // Act
        await new ThemeCoordinatorReceiver(registration).WriteStoreAsync("harbor", "dark", 9_007_199_254_740_991);

        // Assert
        Assert.Equal(9_007_199_254_740_991, Assert.Single(store.Writes).Revision);
    }

    [Fact]
    public async Task Should_hand_a_switch_requested_after_a_store_write_failed_its_own_failure()
    {
        // Arrange — the store fails a write the page asked for another runtime's switch, and the page then fails this runtime's switch
        using var loggerFactory = new FakeLoggerFactory();
        await using var pageRegistration = new RecordingJSObjectReference((identifier, _) => identifier == "request" ? throw new JSException("The page's coordinator failed.") : null);
        await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "register" ? pageRegistration : null);
        await using var registration = new ThemeCoordinatorRegistration(
            new IgnoredThemeStateIntegration(),
            CreateRegistry(),
            new RecordingJSRuntime((identifier, _) => identifier == "import" ? module : null),
            new Logger<ThemeCoordinatorRegistration>(loggerFactory),
            new FailingThemePreferenceStore());
        await registration.RegisterAsync();
        var writeFailure = await Record.ExceptionAsync(() => new ThemeCoordinatorReceiver(registration).WriteStoreAsync("harbor", "dark", 1));

        // Act
        var exception = await Record.ExceptionAsync(() => registration.RequestAsync(new ThemeChoice("harbor", ColorSchemePreference.Light)));

        // Assert
        Assert.Multiple(
            () => Assert.IsType<IOException>(writeFailure),
            () => Assert.IsType<JSException>(exception));
    }

    /// <summary>A theme state integration that applies nothing.</summary>
    private sealed class IgnoredThemeStateIntegration : IThemeStateIntegration
    {
        public Task ApplyAsync(AcceptedTheme acceptedTheme)
            => Task.CompletedTask;
    }

    /// <summary>A store that records each preference it is asked to keep.</summary>
    private sealed class RecordingThemePreferenceStore : IThemePreferenceStore
    {
        public List<ThemePreference> Writes { get; } = [];

        public ValueTask<ThemePreference?> ReadAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<ThemePreference?>(null);

        public ValueTask WriteAsync(ThemePreference preference, CancellationToken cancellationToken)
        {
            Writes.Add(preference);

            return ValueTask.CompletedTask;
        }
    }

    /// <summary>A store whose every write fails, as one that can't be reached does.</summary>
    private sealed class FailingThemePreferenceStore : IThemePreferenceStore
    {
        public ValueTask<ThemePreference?> ReadAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<ThemePreference?>(null);

        public ValueTask WriteAsync(ThemePreference preference, CancellationToken cancellationToken)
            => ValueTask.FromException(new IOException("The store couldn't be reached."));
    }
}
