namespace Forma.Framework.Input.Interop.Tests;

using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class InputScopeTests
{
    private static readonly Guid Owner = Guid.CreateVersion7();

    [Fact]
    public async Task Should_hold_the_scope_active_once_the_call_ran()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new FakeJSObjectReference((_, _) => null);
        await using var scope = new InputScope(handle, CreateEnvironment(loggerFactory));

        // Act
        var ran = await scope.ActivateAsync();

        // Assert
        Assert.True(ran);
        Assert.True(scope.IsActive);
        Assert.Empty(loggerFactory.Entries);
    }

    [Fact]
    public async Task Should_log_the_dropped_circuit_at_debug_and_leave_the_scope_inactive()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new FakeJSObjectReference((_, _) => throw new JSDisconnectedException("The circuit is gone."));
        await using var scope = new InputScope(handle, CreateEnvironment(loggerFactory));

        // Act
        var ran = await scope.ActivateAsync();

        // Assert
        Assert.False(ran);
        Assert.False(scope.IsActive);
        var entry = Assert.Single(loggerFactory.Entries);
        Assert.Multiple(() =>
        {
            Assert.Equal(LogLevel.Debug, entry.Level);
            Assert.Contains("circuit dropped", entry.Message, StringComparison.Ordinal);
            Assert.Contains("activate", entry.Message, StringComparison.Ordinal);
            Assert.Contains(Owner.ToString(), entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Should_log_a_call_the_runtime_canceled_at_debug_and_leave_the_scope_inactive()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new FakeJSObjectReference((_, _) => throw new TaskCanceledException());
        await using var scope = new InputScope(handle, CreateEnvironment(loggerFactory));

        // Act
        var ran = await scope.ActivateAsync();

        // Assert
        Assert.False(ran);
        Assert.False(scope.IsActive);
        var entry = Assert.Single(loggerFactory.Entries);
        Assert.Multiple(() =>
        {
            Assert.Equal(LogLevel.Debug, entry.Level);
            Assert.Contains("activate", entry.Message, StringComparison.Ordinal);
            Assert.Contains("was canceled", entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Should_log_a_dispose_the_script_threw_under_at_debug_and_release_its_reference()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "dispose" ? throw new JSException("dispose is not a function") : null);
        var scope = new InputScope(handle, CreateEnvironment(loggerFactory));
        await scope.ActivateAsync();

        // Act
        await scope.DisposeAsync();

        // Assert
        Assert.False(scope.IsActive);
        var entry = Assert.Single(loggerFactory.Entries);
        Assert.Multiple(() =>
        {
            Assert.True(handle.IsDisposed);
            Assert.Equal(LogLevel.Debug, entry.Level);
            Assert.Contains("threw", entry.Message, StringComparison.Ordinal);
            Assert.Contains("dispose", entry.Message, StringComparison.Ordinal);
            Assert.Contains(Owner.ToString(), entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact(Timeout = 10_000)]
    public async Task Should_release_its_reference_where_a_dropped_connection_cut_its_dispose_short()
    {
        // Arrange — a dispose sent over a connection that went is never answered
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new RecordingJSObjectReference((_, _) => null);
        handle.Recorder.Hold("dispose");
        var runtime = new FakeJSRuntime((_, _) => null);
        var scope = new InputScope(handle, new JSEnvironment(runtime, loggerFactory.CreateLogger("scope"), Owner));
        var disposal = scope.DisposeAsync().AsTask();

        // Act
        JSConnection.Get(runtime).Renew();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, handle.DisposalCount);
    }

    [Fact(Timeout = 10_000)]
    public async Task Should_hold_the_scope_active_where_a_dropped_connection_cut_its_activation_short_and_log_it_at_debug()
    {
        // Arrange — an activation still on its way as the connection comes back
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new RecordingJSObjectReference((_, _) => null);
        handle.Recorder.Hold("activate");
        var runtime = new FakeJSRuntime((_, _) => null);
        await using var scope = new InputScope(handle, new JSEnvironment(runtime, loggerFactory.CreateLogger("scope"), Owner));
        var activating = scope.ActivateAsync().AsTask();
        handle.Recorder.Release("activate");

        // Act
        JSConnection.Get(runtime).Renew();

        // Assert
        Assert.True(await activating.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Multiple(
            () => Assert.True(scope.IsActive),
            () => Assert.Equal(2, handle.Recorder.GetCalls("activate").Count),
            () => Assert.Contains("activate", Assert.Single(loggerFactory.Entries).Message, StringComparison.Ordinal),
            () => Assert.Contains("cut short by a dropped connection", Assert.Single(loggerFactory.Entries).Message, StringComparison.Ordinal));
    }

    private static JSEnvironment CreateEnvironment(FakeLoggerFactory loggerFactory)
        => new(new FakeJSRuntime((_, _) => null), loggerFactory.CreateLogger("scope"), Owner);
}
