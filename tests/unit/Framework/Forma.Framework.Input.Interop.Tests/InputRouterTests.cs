namespace Forma.Framework.Input.Interop.Tests;

using Forma.Framework.Input.Keyboard;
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
            var scope = await router.RegisterAsync<object>(Element, Profile, owner: null, parent: null, within: null, isActive: true);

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

    /// <summary>A host's handler that performs nothing.</summary>
    private sealed class IgnoringActionHandler : IInputActionHandler
    {
        public Task HandleAsync(string action, InputInfo input)
            => Task.CompletedTask;
    }
}
