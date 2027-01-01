namespace Forma.Framework.Browser.Blazor.Server.Tests;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Browser;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Xunit;

public sealed class BrowserCircuitHandlerTests
{
    private static readonly ElementReference Viewport = new("viewport");

    private static FakeDomBrowser CreateBrowser()
        => new((path, identifier, _) => (path, identifier) switch
        {
            (FakeDomBrowser.WatcherPath, "attach") => new ScrollState(false, true, 0, 0),
            (FakeDomBrowser.EnginePath, "attach") => true,
            (FakeDomBrowser.EnginePath, "invoke") => true,
            _ => null,
        });

    private static ServiceProvider CreateServices(FakeDomBrowser browser)
        => new ServiceCollection()
            .AddSingleton<IJSRuntime>(browser.Runtime)
            .AddFormaBrowserServerIntegration()
            .BuildServiceProvider();

    private static Task<IDomObservation<ScrollWatchOptions, ScrollState>> WatchAsync(DomWatcher watcher, ElementReference element)
        => watcher.GetElement(element).Scroll.WatchAsync(_ => Task.CompletedTask, new ScrollWatchOptions());

    // The circuit is not read by the handler, and a test cannot make one.
    private static Task ConnectAsync(IServiceProvider services)
        => Assert.Single(services.GetServices<CircuitHandler>()).OnConnectionUpAsync(null!, TestContext.Current.CancellationToken);

    private static Task CloseAsync(IServiceProvider services)
        => Assert.Single(services.GetServices<CircuitHandler>()).OnCircuitClosedAsync(null!, TestContext.Current.CancellationToken);

    // A scope whose circuit's first connection has come up, as it does as the circuit starts.
    private static async Task<AsyncServiceScope> StartCircuitAsync(ServiceProvider provider)
    {
        var scope = provider.CreateAsyncScope();
        await ConnectAsync(scope.ServiceProvider);

        return scope;
    }

    public sealed class Connection
    {
        [Fact]
        public async Task Should_keep_the_runtime_s_connection_as_the_circuit_s_first_connection_comes_up()
        {
            // Arrange
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            var first = JSConnection.Get(browser.Runtime).Token;

            // Act
            await using var scope = await StartCircuitAsync(provider);

            // Assert
            Assert.False(first.IsCancellationRequested);
            Assert.Equal(first, JSConnection.Get(browser.Runtime).Token);
        }

        [Fact]
        public async Task Should_renew_the_runtime_s_connection_each_time_the_circuit_s_connection_comes_back()
        {
            // Arrange
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var first = JSConnection.Get(browser.Runtime).Token;

            // Act
            await ConnectAsync(scope.ServiceProvider);
            var second = JSConnection.Get(browser.Runtime).Token;
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.Multiple(
                () => Assert.True(first.IsCancellationRequested),
                () => Assert.True(second.IsCancellationRequested),
                () => Assert.False(JSConnection.Get(browser.Runtime).Token.IsCancellationRequested));
        }

        [Fact(Timeout = 10_000)]
        public async Task Should_end_a_call_the_runtime_stopped_waiting_for_while_the_circuit_s_connection_was_down_as_it_comes_back()
        {
            // Arrange — a drop outlasting the runtime's own timeout, which ends a call the drop left unanswered
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var connection = JSConnection.Get(browser.Runtime);
            var crossed = connection.Token;
            await Assert.Single(scope.ServiceProvider.GetServices<CircuitHandler>()).OnConnectionDownAsync(null!, TestContext.Current.CancellationToken);
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);
            var isWaitingUntilTheConnectionComesUp = !waiting.IsCompleted;

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.True(isWaitingUntilTheConnectionComesUp);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(waiting.IsCanceled);
            Assert.True(crossed.IsCancellationRequested);
        }

        [Fact]
        public async Task Should_end_the_runtime_s_connection_as_the_circuit_closes()
        {
            // Arrange
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var crossed = JSConnection.Get(browser.Runtime).Token;

            // Act
            await Assert.Single(scope.ServiceProvider.GetServices<CircuitHandler>()).OnCircuitClosedAsync(null!, TestContext.Current.CancellationToken);

            // Assert
            Assert.True(crossed.IsCancellationRequested);
        }
    }

    public sealed class Reconnecting
    {
        [Fact]
        public async Task Should_have_each_text_field_send_its_whole_text_where_net_holds_another_revision()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var bridge = scope.ServiceProvider.GetRequiredService<DomBridge>();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), bridge);
            await using var engine = new DomEngine(watcher);
            await using var edits = new DomTextEdits(engine, "Ada", _ => Task.CompletedTask);
            await edits.SyncAsync(new ElementReference("notes"), "Ada", new TextEditOptions { SendsOnInput = true });

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            var resend = Assert.Single(browser.Engine.Recorder.GetCalls("invoke"));
            Assert.Multiple(
                () => Assert.Equal("resend", resend.Arguments[3]),
                () => Assert.Equal(0, resend.Arguments[4]));
        }

        [Fact]
        public async Task Should_call_nothing_while_nothing_is_observed()
        {
            // Arrange
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.Empty(browser.Runtime.Recorder.Calls);
        }

        [Fact]
        public async Task Should_refresh_every_established_observation_of_the_circuit_in_one_call()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var bridge = scope.ServiceProvider.GetRequiredService<DomBridge>();
            var first = Guid.CreateVersion7();
            var second = Guid.CreateVersion7();
            await using var firstWatcher = new DomWatcher(browser.CreateEnvironment(loggerFactory, first), bridge);
            await using var secondWatcher = new DomWatcher(browser.CreateEnvironment(loggerFactory, second), bridge);
            await WatchAsync(firstWatcher, Viewport);
            await WatchAsync(firstWatcher, new ElementReference("other"));
            await WatchAsync(secondWatcher, Viewport);

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            var refresh = Assert.Single(browser.Watcher.Recorder.GetCalls("refreshAll"));
            Assert.Equal(
                $$"""[{"runtimeKey":"{{first}}","registrations":[{"token":"1","generation":1},{"token":"2","generation":1}]},{"runtimeKey":"{{second}}","registrations":[{"token":"1","generation":1}]}]""",
                InteropPayload.ToJson(refresh.Arguments[0]));
        }

        [Fact]
        public async Task Should_name_each_observation_under_its_current_generation_and_leave_out_a_released_one()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var runtimeId = Guid.CreateVersion7();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory, runtimeId), scope.ServiceProvider.GetRequiredService<DomBridge>());
            var replaced = await watcher.GetElement(Viewport).Scroll.WatchAsync(_ => Task.CompletedTask, new ScrollWatchOptions());
            var released = await watcher.GetElement(new ElementReference("other")).Scroll.WatchAsync(_ => Task.CompletedTask, new ScrollWatchOptions());
            await replaced.SyncAsync(Viewport, new ScrollWatchOptions { Axis = ScrollAxis.Block });
            await released.DisposeAsync();

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            var refresh = Assert.Single(browser.Watcher.Recorder.GetCalls("refreshAll"));
            Assert.Equal($$"""[{"runtimeKey":"{{runtimeId}}","registrations":[{"token":"1","generation":2}]}]""", InteropPayload.ToJson(refresh.Arguments[0]));
        }

        [Fact]
        public async Task Should_call_nothing_for_an_owner_released_before_the_connection_returned()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            await WatchAsync(watcher, Viewport);
            await watcher.DisposeAsync();

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.Empty(browser.Watcher.Recorder.GetCalls("refreshAll"));
        }

        [Fact]
        public async Task Should_leave_a_watcher_with_a_bridge_of_its_own_to_its_own_refresh()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await WatchAsync(watcher, Viewport);

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.Empty(browser.Watcher.Recorder.GetCalls("refreshAll"));
        }

        [Fact]
        public async Task Should_establish_again_under_a_new_generation_an_observation_whose_attach_the_connection_left_unanswered()
        {
            // Arrange — the attach crossed the connection that went, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            browser.Watcher.Recorder.Hold("attach");
            var watch = WatchAsync(watcher, Viewport);
            await browser.Watcher.Recorder.WaitForCallAsync("attach", _ => true);
            browser.Watcher.Recorder.Release("attach");

            // Act
            await ConnectAsync(scope.ServiceProvider);
            var observation = await watch;

            // Assert
            var attaches = browser.Watcher.Recorder.GetCalls("attach");
            Assert.Multiple(
                () => Assert.Equal(2, attaches.Count),
                () => Assert.Equal(2, FakeDomBrowser.GetRequestField(attaches[^1], "generation")),
                () => Assert.Equal(new ScrollState(false, true, 0, 0), observation.Current));
        }

        [Fact]
        public async Task Should_import_again_an_entry_whose_import_the_connection_left_unanswered_and_establish_what_waited_on_it()
        {
            // Arrange — the entry's import crossed the connection that went, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            browser.Runtime.Recorder.Hold("import");
            var watch = WatchAsync(watcher, Viewport);
            await browser.Runtime.Recorder.WaitForCallAsync("import", _ => true);
            browser.Runtime.Recorder.Release("import");

            // Act
            await ConnectAsync(scope.ServiceProvider);
            await watch;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, browser.CountImports(FakeDomBrowser.WatcherPath)),
                () => Assert.Single(browser.Watcher.Recorder.GetCalls("attach")));
        }

        [Fact]
        public async Task Should_send_again_a_release_the_connection_left_unanswered()
        {
            // Arrange — the owner's release crossed the connection that went, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            await WatchAsync(watcher, Viewport);
            browser.Watcher.Recorder.Hold("release");
            var release = watcher.DisposeAsync().AsTask();
            await browser.Watcher.Recorder.WaitForCallAsync("release", _ => true);
            browser.Watcher.Recorder.Release("release");

            // Act
            await ConnectAsync(scope.ServiceProvider);
            await release;

            // Assert
            Assert.Equal(2, browser.Watcher.Recorder.GetCalls("release").Count);
        }

        [Fact]
        public async Task Should_establish_once_an_observation_the_browser_answered_before_the_connection_went()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            await WatchAsync(watcher, Viewport);

            // Act
            await ConnectAsync(scope.ServiceProvider);

            // Assert
            Assert.Single(browser.Watcher.Recorder.GetCalls("attach"));
        }

        [Fact]
        public async Task Should_write_again_a_text_whose_write_the_connection_left_unanswered()
        {
            // Arrange — .NET's text crossed the connection that went, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = new FakeDomBrowser((path, identifier, args) => (path, identifier) switch
            {
                (FakeDomBrowser.EnginePath, "attach") => true,
                (FakeDomBrowser.EnginePath, "invoke") when (string?)args[3] == "write" => 1,
                (FakeDomBrowser.EnginePath, "invoke") => true,
                _ => null,
            });
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            await using var engine = new DomEngine(watcher);
            await using var edits = new DomTextEdits(engine, "Ada", _ => Task.CompletedTask);
            var notes = new ElementReference("notes");
            var options = new TextEditOptions { SendsOnInput = true };
            await edits.SyncAsync(notes, "Ada", options);
            browser.Engine.Recorder.Hold("invoke");
            var sync = edits.SyncAsync(notes, "Grace", options);
            await browser.Engine.Recorder.WaitForCallAsync("invoke", call => (string?)call.Arguments[3] == "write");
            browser.Engine.Recorder.Release("invoke");

            // Act
            await ConnectAsync(scope.ServiceProvider);
            await sync;

            // Assert
            var writes = browser.Engine.Recorder.GetCalls("invoke").Where(call => (string?)call.Arguments[3] == "write").ToList();
            Assert.Multiple(
                () => Assert.Equal(2, writes.Count),
                () => Assert.Equal("Grace", writes[^1].Arguments[4]));
        }
    }

    public sealed class Closing
    {
        [Fact]
        public async Task Should_attach_no_observation_again_whose_attach_the_closed_circuit_left_unanswered()
        {
            // Arrange — the attach crossed the connection the circuit closed on, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            browser.Watcher.Recorder.Hold("attach");
            var watch = WatchAsync(watcher, Viewport);
            await browser.Watcher.Recorder.WaitForCallAsync("attach", _ => true);
            browser.Watcher.Recorder.Release("attach");

            // Act
            await CloseAsync(scope.ServiceProvider);
            await watch;

            // Assert
            Assert.Single(browser.Watcher.Recorder.GetCalls("attach"));
        }

        [Fact]
        public async Task Should_send_no_release_again_that_the_closed_circuit_left_unanswered()
        {
            // Arrange — the owner's release crossed the connection the circuit closed on, and its answer never comes
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var provider = CreateServices(browser);
            await using var scope = await StartCircuitAsync(provider);
            var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory), scope.ServiceProvider.GetRequiredService<DomBridge>());
            await WatchAsync(watcher, Viewport);
            browser.Watcher.Recorder.Hold("release");
            var release = watcher.DisposeAsync().AsTask();
            await browser.Watcher.Recorder.WaitForCallAsync("release", _ => true);
            browser.Watcher.Recorder.Release("release");

            // Act
            await CloseAsync(scope.ServiceProvider);
            await release;

            // Assert
            Assert.Single(browser.Watcher.Recorder.GetCalls("release"));
        }
    }
}
