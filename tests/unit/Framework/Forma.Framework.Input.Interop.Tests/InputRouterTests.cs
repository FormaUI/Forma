namespace Forma.Framework.Input.Interop.Tests;

using Forma.Framework.Input.Keyboard;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class InputRouterTests
{
    // The router's host entry on the page, as the input interop's startup module publishes it.
    private const string Configure = "Forma.InputRouter.configure";
    private const string RegisterHost = "Forma.InputRouter.registerHost";

    private static readonly InputProfile Profile = new() { InputRoutes = [new InputRoute("test.next", new KeyBinding("ArrowDown"))] };
    private static readonly ElementReference Element = new("element");

    public sealed class Configuration
    {
        [Fact(Timeout = 10_000)]
        public async Task Should_report_the_host_s_policy_unsent_once_the_runtime_s_timeout_ends_a_push_the_browser_never_answers()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var router = new InputRouter(new TimingOutJSRuntime(), loggerFactory.CreateLogger<InputRouter>(), new InputRouterOptions(), new IgnoringActionHandler());

            // Act
            var isConfigured = await router.ConfigureAsync().WaitAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.False(isConfigured);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Contains("was canceled", entry.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_send_the_host_s_policy_and_routes_to_the_page_s_entry_before_the_push_returns()
        {
            // Arrange — the page yet to answer either call
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(Configure);
            runtime.Recorder.Hold(RegisterHost);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions { Routes = [new InputRoute("host.save", new KeyBinding("s"))] });

            // Act
            var configuring = router.ConfigureAsync();
            var sent = runtime.Recorder.Calls.Select(call => call.Identifier).ToList();
            runtime.Recorder.GetCalls(Configure).Single().Complete(null);
            runtime.Recorder.GetCalls(RegisterHost).Single().Complete(handle);
            var isConfigured = await configuring;

            // Assert
            Assert.Multiple(
                () => Assert.Equal([Configure, RegisterHost], sent),
                () => Assert.True(isConfigured));
        }

        [Fact]
        public async Task Should_send_the_host_s_policy_alone_where_the_host_declares_no_routes()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var isConfigured = await router.ConfigureAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Equal([Configure], runtime.Recorder.Calls.Select(call => call.Identifier)),
                () => Assert.True(isConfigured));
        }

        [Fact]
        public async Task Should_send_the_host_s_policy_and_routes_once_for_every_caller()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions { Routes = [new InputRoute("host.save", new KeyBinding("s"))] });

            // Act
            await Task.WhenAll(router.ConfigureAsync(), router.ConfigureAsync());

            // Assert
            Assert.Multiple(
                () => Assert.Single(runtime.Recorder.GetCalls(Configure)),
                () => Assert.Single(runtime.Recorder.GetCalls(RegisterHost)));
        }

        [Fact]
        public async Task Should_answer_unconfigured_and_send_again_where_the_page_publishes_no_entry()
        {
            // Arrange — a page whose entry is missing, as one that never ran the startup module
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((identifier, _) => throw new JSException($"Could not find '{identifier}'."));
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var first = await router.ConfigureAsync();
            var second = await router.ConfigureAsync();

            // Assert
            Assert.Multiple(
                () => Assert.False(first),
                () => Assert.False(second),
                () => Assert.Equal(2, runtime.Recorder.GetCalls(Configure).Count));
        }
    }

    public sealed class Registration
    {
        [Fact]
        public async Task Should_register_a_scope_while_the_host_s_policy_is_still_on_its_way()
        {
            // Arrange — the page yet to answer the host's policy
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "register" ? handle : null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(Configure);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var registering = router.RegisterAsync<object>(Element, Profile).AsTask();
            var callsWhileConfiguring = module.Recorder.Calls.Select(call => call.Identifier).ToList();
            runtime.Recorder.GetCalls(Configure).Single().Complete(null);
            var scope = await registering;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["register"], callsWhileConfiguring),
                () => Assert.NotNull(scope),
                () => Assert.False(handle.IsDisposed));
        }

        [Fact]
        public async Task Should_release_a_scope_that_landed_where_the_host_s_policy_did_not()
        {
            // Arrange — the page throwing on the host's policy and the module taking the registration
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "register" ? handle : null);
            var runtime = new RecordingJSRuntime((identifier, _) => identifier == "import" ? module : throw new JSException("refused"));
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var scope = await router.RegisterAsync<object>(Element, Profile);

            // Assert
            Assert.Multiple(
                () => Assert.Null(scope),
                () => Assert.True(handle.IsDisposed));
        }

        [Fact]
        public async Task Should_register_a_scope_held_active_in_the_one_call()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "register" ? handle : null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var scope = await router.RegisterAsync<object>(Element, Profile, isActive: true);

            // Assert
            var register = Assert.Single(module.Recorder.Calls);
            Assert.Multiple(
                () => Assert.Equal("register", register.Identifier),
                () => Assert.Equal(true, register.Arguments![4]),
                () => Assert.True(scope?.IsActive));
        }

        [Fact]
        public async Task Should_import_its_script_ahead_once_for_the_registrations_after_it()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "register" ? handle : null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var isLoaded = await router.TryLoadAsync();
            var importsBefore = runtime.Recorder.GetCalls("import").Count;
            var scope = await router.RegisterAsync<object>(Element, Profile);

            // Assert — one import, made by the preload, and the registration sent on the module it loaded
            Assert.Multiple(
                () => Assert.True(isLoaded),
                () => Assert.Equal(1, importsBefore),
                () => Assert.Single(runtime.Recorder.GetCalls("import")),
                () => Assert.NotNull(scope));
        }
    }

    public sealed class KeyShortcuts
    {
        // The keys the page answers for two actions, the first bound to two keys and the second to none, and for one action alone.
        private static readonly string[] TwoActionsKeys = ["ArrowUp h", ""];
        private static readonly string[] OneActionKeys = ["ArrowUp"];

        [Fact]
        public async Task Should_read_the_keys_each_action_is_bound_to_on_a_scope_from_the_page_once_the_host_s_policy_is_there()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "keyShortcuts" ? TwoActionsKeys : null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var shortcuts = await router.GetKeyShortcutsAsync(Element, ["test.up", "test.down"]);

            // Assert
            var call = Assert.Single(module.Recorder.GetCalls("keyShortcuts"));
            Assert.Multiple(
                () => Assert.Equal(["ArrowUp h", ""], shortcuts),
                () => Assert.Equal(["test.up", "test.down"], (IReadOnlyList<string>)call.Arguments[1]!),
                () => Assert.Single(runtime.Recorder.GetCalls(Configure)));
        }

        [Fact]
        public async Task Should_answer_nothing_where_the_page_answers_another_number_of_actions()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new RecordingJSObjectReference((identifier, _) => identifier == "keyShortcuts" ? OneActionKeys : null);
            var runtime = CreateRuntime(module, handle);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var shortcuts = await router.GetKeyShortcutsAsync(Element, ["test.up", "test.down"]);

            // Assert
            Assert.Null(shortcuts);
        }

        [Fact]
        public async Task Should_ask_the_page_nothing_where_the_host_s_policy_did_not_reach_it()
        {
            // Arrange — a page whose entry is missing, as one that never ran the startup module
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((identifier, _) => throw new JSException($"Could not find '{identifier}'."));
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());

            // Act
            var shortcuts = await router.GetKeyShortcutsAsync(Element, ["test.up"]);

            // Assert
            Assert.Multiple(
                () => Assert.Null(shortcuts),
                () => Assert.Empty(runtime.Recorder.GetCalls("import")));
        }
    }

    public sealed class Reconnection
    {
        [Fact]
        public async Task Should_push_the_host_s_policy_again_once_a_dropped_connection_cut_it_short()
        {
            // Arrange — the policy still on its way as the connection comes back
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(Configure);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());
            var configuring = router.ConfigureAsync();
            runtime.Recorder.Release(Configure);

            // Act
            JSConnection.Get(runtime).Renew();

            // Assert
            Assert.True(await configuring);
            Assert.Equal(2, runtime.Recorder.GetCalls(Configure).Count);
        }

        [Fact]
        public async Task Should_push_the_host_s_policy_no_more_once_a_closed_circuit_cut_it_short()
        {
            // Arrange — the policy still on its way as the circuit closes
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(Configure);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());
            var configuring = router.ConfigureAsync();
            runtime.Recorder.Release(Configure);

            // Act
            JSConnection.Get(runtime).End();

            // Assert
            Assert.False(await configuring);
            Assert.Single(runtime.Recorder.GetCalls(Configure));
        }

        [Fact]
        public async Task Should_answer_configured_to_a_caller_that_came_with_the_new_connection_to_a_push_the_old_one_cut_short()
        {
            // Arrange — a caller that arrives after the connection came back, before the push's first caller resumes
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(Configure);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());
            var dispatcher = new QueuedSynchronizationContext();
            var previousContext = SynchronizationContext.Current;
            Task<bool> earlier;
            Task<bool> later;
            SynchronizationContext.SetSynchronizationContext(dispatcher);

            try
            {
                earlier = router.ConfigureAsync();
                runtime.Recorder.Release(Configure);

                // The runtime ends the calls of the connection that went off the dispatcher, so what resumes on it is queued.
                SynchronizationContext.SetSynchronizationContext(null);
                JSConnection.Get(runtime).Renew();
                SynchronizationContext.SetSynchronizationContext(dispatcher);
                later = router.ConfigureAsync();

                // Act
                dispatcher.RunQueued();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }

            // Assert
            Assert.True(await earlier);
            Assert.True(await later);
            Assert.Equal(2, runtime.Recorder.GetCalls(Configure).Count);
        }

        [Fact]
        public async Task Should_register_again_a_scope_whose_answer_a_dropped_connection_lost_leaving_one_registration()
        {
            // Arrange — the page registered the scope, and the connection dropped before its answer came back
            using var loggerFactory = new FakeLoggerFactory();
            await using var registered = new RecordingJSObjectReference((_, _) => null);
            await using var reregistered = new RecordingJSObjectReference((_, _) => null);
            var handles = new Queue<RecordingJSObjectReference>([registered, reregistered]);
            await using var module = new FakeJSObjectReference((identifier, _) => identifier == "register" ? handles.Dequeue() : null);
            var runtime = CreateRuntime(module, registered);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());
            runtime.Attachments.LosesAnswers = true;
            var registering = router.RegisterAsync<object>(Element, Profile).AsTask();
            runtime.Attachments.LosesAnswers = false;

            // Act
            JSConnection.Get(runtime).Renew();

            // Assert
            await using var scope = await registering;
            Assert.NotNull(scope);
            Assert.Multiple(
                () => Assert.Single(registered.Recorder.GetCalls("dispose")),
                () => Assert.Empty(reregistered.Recorder.GetCalls("dispose")),
                () => Assert.Single(runtime.Attachments.Keys));
        }

        [Fact]
        public async Task Should_register_the_host_s_routes_again_under_their_key_once_a_dropped_connection_cut_them_short()
        {
            // Arrange — the host's routes still on their way as the connection comes back
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((_, _) => null);
            var runtime = CreateRuntime(module, handle);
            runtime.Recorder.Hold(RegisterHost);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions { Routes = [new InputRoute("host.save", new KeyBinding("s"))] });
            var configuring = router.ConfigureAsync();
            runtime.Recorder.Release(RegisterHost);

            // Act
            JSConnection.Get(runtime).Renew();

            // Assert — the page releases what an earlier generation under the key registered
            Assert.True(await configuring);
            var registrations = runtime.Recorder.GetCalls(RegisterHost);
            Assert.Multiple(
                () => Assert.Equal(2, registrations.Count),
                () => Assert.Equal(registrations[0].Arguments[0], registrations[1].Arguments[0]),
                () => Assert.Equal(1, registrations[0].Arguments[1]),
                () => Assert.Equal(2, registrations[1].Arguments[1]));
        }

        [Fact]
        public async Task Should_register_again_a_scope_a_dropped_connection_cut_short_behind_the_host_s_policy_it_cut_short()
        {
            // Arrange — the policy and the registration sent behind it both on their way as the connection comes back
            using var loggerFactory = new FakeLoggerFactory();
            List<string> crossings = [];
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var scopeHandle = new FakeJSObjectReference((_, _) => null);
            await using var module = new FakeJSObjectReference((identifier, _) => identifier == "register" ? Cross(crossings, identifier, scopeHandle) : null);
            var runtime = new RecordingJSRuntime((identifier, _) => identifier switch
            {
                "import" => module,
                Configure => Cross(crossings, identifier, null),
                RegisterHost => handle,
                _ => throw new JSException($"'{identifier}' is neither the router's import nor its entry."),
            });
            runtime.Recorder.Hold(Configure);
            await using var router = CreateRouter(runtime, loggerFactory, new InputRouterOptions());
            runtime.Attachments.LosesAnswers = true;
            var registering = router.RegisterAsync<object>(Element, Profile).AsTask();
            runtime.Recorder.Release(Configure);
            runtime.Attachments.LosesAnswers = false;

            // Act
            JSConnection.Get(runtime).Renew();

            // Assert
            await using var scope = await registering;
            Assert.NotNull(scope);
            Assert.Equal(["register", Configure, "register"], crossings);
        }
    }

    // Records what crossed to the page, in the order it crossed, answering what the page answers.
    private static object? Cross(List<string> crossings, string identifier, object? answer)
    {
        crossings.Add(identifier);

        return answer;
    }

    private static InputRouter CreateRouter(RecordingJSRuntime runtime, FakeLoggerFactory loggerFactory, InputRouterOptions options)
        => new(runtime, loggerFactory.CreateLogger<InputRouter>(), options, new IgnoringActionHandler());

    // A page whose router module is imported as module and whose host entry takes the host's policy and answers its routes'
    // registration with handle.
    private static RecordingJSRuntime CreateRuntime(IJSObjectReference module, IJSObjectReference handle)
        => new((identifier, _) => identifier switch
        {
            "import" => module,
            Configure => null,
            RegisterHost => handle,
            _ => throw new JSException($"'{identifier}' is neither the router's import nor its entry."),
        });

    /// <summary>A dispatcher that runs what is posted to it only when asked, as a renderer's runs its queue in turn.</summary>
    private sealed class QueuedSynchronizationContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _posted = [];

        public override void Post(SendOrPostCallback d, object? state)
            => _posted.Enqueue((d, state));

        public void RunQueued()
        {
            while (_posted.TryDequeue(out var work))
            {
                work.Callback(work.State);
            }
        }
    }

    /// <summary>A host's handler that performs nothing.</summary>
    private sealed class IgnoringActionHandler : IInputActionHandler
    {
        public Task HandleAsync(string action, InputInfo input)
            => Task.CompletedTask;
    }
}
