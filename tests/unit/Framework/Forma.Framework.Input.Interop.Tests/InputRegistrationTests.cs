namespace Forma.Framework.Input.Interop.Tests;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Input.Click;
using Forma.Framework.Input.Drop;
using Forma.Framework.Input.Interop.Tests.Support;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Input.Pointer;
using Forma.Framework.Input.Wheel;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class InputRegistrationTests
{
    private const string OwnerCategory = "Forma.Blazor.Components.Owner";

    private static readonly InputProfile Profile = new() { InputRoutes = [new InputRoute("test.next", new KeyBinding("ArrowDown"))] };
    private static readonly InputProfile OtherProfile = new() { InputRoutes = [new InputRoute("test.previous", new KeyBinding("ArrowUp"))] };
    private static readonly ElementReference Element = new("element");
    private static readonly Guid OwnerId = Guid.CreateVersion7();

    public sealed class Registering
    {
        [Fact]
        public async Task Should_register_the_element_once_wanted()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));

            // Act
            await registration.SyncAsync(Element, Profile);

            // Assert
            var call = Assert.Single(script.Module.Calls, call => call.Identifier == "register");
            Assert.Multiple(
                () => Assert.True(registration.IsRegistered),
                () => Assert.Same(Profile, call.Arguments![1]),
                () => Assert.Same(registration, Assert.IsType<DotNetObjectReference<InputRegistration>>(call.Arguments![2]).Value));
        }

        [Fact]
        public async Task Should_leave_an_unrendered_element_alone()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));

            // Act
            await registration.SyncAsync(default, Profile);

            // Assert
            Assert.False(registration.IsRegistered);
            Assert.DoesNotContain(script.Module.Calls, call => call.Identifier == "register");
        }

        [Fact]
        public async Task Should_release_the_element_once_no_longer_wanted()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.SyncAsync(Element, Profile, shouldRegister: false);

            // Assert
            Assert.False(registration.IsRegistered);
            Assert.Contains(script.Handle.Calls, call => call.Identifier == "dispose");
        }

        [Fact]
        public async Task Should_start_afresh_on_another_element()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.SyncAsync(new ElementReference("other"), Profile);

            // Assert
            var registrations = script.Module.Calls.Where(call => call.Identifier == "register").ToList();
            Assert.Multiple(
                () => Assert.Equal(2, registrations.Count),
                () => Assert.Equal("other", Assert.IsType<ElementReference>(registrations[1].Arguments![0]).Id),
                () => Assert.Contains(script.Handle.Calls, call => call.Identifier == "dispose"));
        }

        [Fact]
        public async Task Should_start_afresh_when_the_elements_counted_inside_change()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            await registration.SyncAsync(Element, Profile, within: [new ElementReference("first-trigger")]);

            // Act — the same trigger again through another reference, then another trigger
            await registration.SyncAsync(Element, Profile, within: [new ElementReference("first-trigger")]);
            await registration.SyncAsync(Element, Profile, within: [new ElementReference("second-trigger")]);

            // Assert
            var registrations = script.Module.Calls.Where(call => call.Identifier == "register").ToList();
            Assert.Multiple(
                () => Assert.Equal(2, registrations.Count),
                () => Assert.Single(script.Handle.Calls, call => call.Identifier == "dispose"));
        }

        [Fact]
        public async Task Should_ask_again_on_the_next_sync_after_the_router_refused()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(refuses: true);
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.SyncAsync(Element, Profile);

            // Assert
            Assert.False(registration.IsRegistered);
            Assert.Equal(2, script.Module.Calls.Count(call => call.Identifier == "register"));
        }
    }

    public sealed class KeepingInStep
    {
        [Fact]
        public async Task Should_push_a_profile_that_changed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.SyncAsync(Element, Profile);
            await registration.SyncAsync(Element, OtherProfile);

            // Assert
            var update = Assert.Single(script.Handle.Calls, call => call.Identifier == "update");
            Assert.Same(OtherProfile, update.Arguments![0]);
        }

        [Fact]
        public async Task Should_hold_the_registration_active_while_asked_and_let_go_after()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));

            // Act
            await registration.SyncAsync(Element, Profile, isActive: true);
            var heldActive = registration.IsActive;
            await registration.SyncAsync(Element, Profile, isActive: false);

            // Assert — registered active in the one call that registers it
            var register = Assert.Single(script.Module.Calls, call => call.Identifier == "register");
            Assert.Multiple(
                () => Assert.True(heldActive),
                () => Assert.Equal(true, register.Arguments![4]),
                () => Assert.False(registration.IsActive),
                () => Assert.Equal(["release"], script.Handle.Calls.Select(call => call.Identifier).Where(identifier => identifier is "activate" or "release")));
        }

        [Fact]
        public async Task Should_activate_a_registration_made_inactive_once_asked()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));

            // Act
            await registration.SyncAsync(Element, Profile);
            await registration.SyncAsync(Element, Profile, isActive: true);

            // Assert
            var register = Assert.Single(script.Module.Calls, call => call.Identifier == "register");
            Assert.Multiple(
                () => Assert.Equal(false, register.Arguments![4]),
                () => Assert.True(registration.IsActive),
                () => Assert.Equal(["activate"], script.Handle.Calls.Select(call => call.Identifier).Where(identifier => identifier is "activate" or "release")));
        }
    }

    public sealed class InFlight
    {
        [Fact]
        public async Task Should_release_a_registration_that_lands_after_the_element_stopped_being_wanted()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(holdsRegister: true);
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            var pending = registration.SyncAsync(Element, Profile);

            // Act
            var release = registration.SyncAsync(Element, Profile, shouldRegister: false);
            script.Held!.Answer(script.Handle);
            await pending;
            await release;

            // Assert
            Assert.False(registration.IsRegistered);
            Assert.Contains(script.Handle.Calls, call => call.Identifier == "dispose");
        }

        [Fact]
        public async Task Should_apply_a_profile_that_changed_while_the_registration_was_in_flight()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(holdsRegister: true);
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            var pending = registration.SyncAsync(Element, Profile);

            // Act
            var change = registration.SyncAsync(Element, OtherProfile);
            script.Held!.Answer(script.Handle);
            await pending;
            await change;

            // Assert
            var update = Assert.Single(script.Handle.Calls, call => call.Identifier == "update");
            Assert.Same(OtherProfile, update.Arguments![0]);
        }

        [Fact]
        public async Task Should_register_once_when_syncs_overlap()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(holdsRegister: true);
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            var first = registration.SyncAsync(Element, Profile);

            // Act
            var second = registration.SyncAsync(Element, Profile);
            script.Held!.Answer(script.Handle);
            await first;
            await second;

            // Assert
            Assert.True(registration.IsRegistered);
            Assert.Equal(1, script.Module.Calls.Count(call => call.Identifier == "register"));
        }

        [Fact]
        public async Task Should_return_from_a_sync_made_while_a_registration_is_in_flight_once_the_registration_lands()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(holdsRegister: true);
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            var first = registration.SyncAsync(Element, Profile);

            // Act
            var second = registration.SyncAsync(Element, Profile, isActive: true);
            var isReturnedEarly = second.IsCompleted;
            script.Held!.Answer(script.Handle);
            await first;
            await second;

            // Assert
            Assert.Multiple(
                () => Assert.False(isReturnedEarly),
                () => Assert.True(registration.IsActive));
        }

        [Fact]
        public async Task Should_release_a_registration_in_flight_once_it_lands_without_its_disposal_waiting_for_it()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript(holdsRegister: true);
            await using var router = CreateRouter(script, loggerFactory);
            var registration = new InputRegistration(router, CreateOwner(loggerFactory));
            var pending = registration.SyncAsync(Element, Profile);

            // Act
            var disposal = registration.DisposeAsync();
            var isDisposedAtOnce = disposal.IsCompleted;
            var isReleasedEarly = script.Handle.Calls.Any(call => call.Identifier == "dispose");
            script.Held!.Answer(script.Handle);
            await pending;
            await script.Handle.Released.WaitAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.True(isDisposedAtOnce),
                () => Assert.False(isReleasedEarly),
                () => Assert.False(registration.IsRegistered),
                () => Assert.Contains(script.Handle.Calls, call => call.Identifier == "dispose"));
        }
    }

    public sealed class Owning
    {
        [Fact]
        public async Task Should_forward_actions_and_dismissals_to_its_owner()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            var actions = new List<string>();
            var dismissals = new List<DismissReason>();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(
                router,
                CreateOwner(loggerFactory),
                (action, _) => { actions.Add(action); return Task.CompletedTask; },
                (_, reason) => { dismissals.Add(reason); return Task.CompletedTask; });
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.HandleInputActionAsync("test.next", new InputKeyInfo { Type = "keydown", Key = "ArrowDown" });
            await registration.HandleDismissAsync(DismissBehavior.Dismiss, DismissReason.Escape);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["test.next"], actions),
                () => Assert.Equal([DismissReason.Escape], dismissals));
        }
    }

    public sealed class Refusing
    {
        [Theory]
        [InlineData("test.previous")]
        [InlineData("")]
        [InlineData(null)]
        public async Task Should_refuse_and_log_an_action_no_route_of_its_names(string? action)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            var actions = new List<string>();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory), (performed, _) => { actions.Add(performed); return Task.CompletedTask; });
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.HandleInputActionAsync(action!, new InputKeyInfo { Type = "keydown", Key = "ArrowDown" });

            // Assert
            Assert.Multiple(
                () => Assert.Empty(actions),
                () => Assert.Contains(loggerFactory.Entries, IsOwnersRefusal));
        }

        [Theory]
        [InlineData("none")]
        [InlineData("no type")]
        [InlineData("key without a key")]
        [InlineData("key naming no key")]
        [InlineData("key without modifiers")]
        [InlineData("key at no time")]
        [InlineData("pointer of no type")]
        [InlineData("pointer past the viewport")]
        [InlineData("wheel turned past any amount")]
        [InlineData("drop carrying no kinds")]
        [InlineData("drop carrying a missing kind")]
        public async Task Should_refuse_and_log_an_action_carrying_an_input_that_can_t_be_read(string malformation)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            var actions = new List<string>();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory), (performed, _) => { actions.Add(performed); return Task.CompletedTask; });
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.HandleInputActionAsync("test.next", CreateMalformedInput(malformation)!);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(actions),
                () => Assert.Contains(loggerFactory.Entries, IsOwnersRefusal));
        }

        [Fact]
        public async Task Should_refuse_and_log_a_dismissal_naming_a_behavior_or_a_reason_the_router_doesn_t_have()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            var dismissals = new List<DismissReason>();
            await using var router = CreateRouter(script, loggerFactory);
            await using var registration = new InputRegistration(router, CreateOwner(loggerFactory), onDismiss: (_, reason) => { dismissals.Add(reason); return Task.CompletedTask; });
            await registration.SyncAsync(Element, Profile);

            // Act
            await registration.HandleDismissAsync((DismissBehavior)7, DismissReason.Escape);
            await registration.HandleDismissAsync(DismissBehavior.Dismiss, (DismissReason)9);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(dismissals),
                () => Assert.Equal(2, loggerFactory.Entries.Count(IsOwnersRefusal)));
        }

        [Fact]
        public async Task Should_refuse_and_log_a_host_action_no_host_route_names()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var script = new RecordingScript();
            var handler = new RecordingActionHandler();
            var options = new InputRouterOptions { Routes = [new InputRoute("host.save", new KeyBinding("s"))] };
            await using var router = new InputRouter(new FakeJSRuntime((identifier, _) => identifier == "import" ? script.Module : null), loggerFactory.CreateLogger<InputRouter>(), options, handler);

            // Act
            await router.HandleInputActionAsync("host.delete", new InputKeyInfo { Type = "keydown", Key = "Delete" });
            await router.HandleInputActionAsync("host.save", null!);
            await router.HandleInputActionAsync("host.save", new InputKeyInfo { Type = "keydown", Key = "s" });

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["host.save"], handler.Actions),
                () => Assert.Equal(2, loggerFactory.Entries.Count(entry => entry.Level == LogLevel.Debug && entry.Category == typeof(InputRouter).FullName && entry.Message.Contains("and was refused", StringComparison.Ordinal))));
        }

        private static InputInfo? CreateMalformedInput(string malformation)
            => malformation switch
            {
                "none" => null,
                "no type" => new InputKeyInfo { Type = null!, Key = "ArrowDown" },
                "key without a key" => new InputKeyInfo { Type = "keydown", Key = null! },
                "key naming no key" => new InputKeyInfo { Type = "keydown", Key = string.Empty },
                "key without modifiers" => new InputKeyInfo { Type = "keydown", Key = "ArrowDown", Modifiers = null! },
                "key at no time" => new InputKeyInfo { Type = "keydown", Key = "ArrowDown", Timestamp = double.PositiveInfinity },
                "pointer of no type" => new InputPointerInfo { Type = "click", PointerType = (PointerType)42 },
                "pointer past the viewport" => new InputPointerInfo { Type = "click", ClientX = double.PositiveInfinity },
                "wheel turned past any amount" => new InputWheelInfo { Type = "wheel", DeltaY = double.NegativeInfinity },
                "drop carrying no kinds" => new InputDropInfo { Type = "drop", Data = null! },
                "drop carrying a missing kind" => new InputDropInfo { Type = "drop", Data = ["Files", null!] },
                _ => throw new ArgumentOutOfRangeException(nameof(malformation), malformation, null),
            };

        /// <summary>A host's handler that records the actions it performs.</summary>
        private sealed class RecordingActionHandler : IInputActionHandler
        {
            public List<string> Actions { get; } = [];

            public Task HandleAsync(string action, InputInfo input)
            {
                Actions.Add(action);

                return Task.CompletedTask;
            }
        }
    }

    private static InputRouter CreateRouter(RecordingScript script, FakeLoggerFactory loggerFactory)
        => new(new FakeJSRuntime((identifier, _) => identifier switch
        {
            "import" => script.Module,
            "Forma.InputRouter.configure" => null,
            _ => throw new JSException($"'{identifier}' is neither the router's import nor its entry."),
        }), loggerFactory.CreateLogger<InputRouter>(), new InputRouterOptions());

    // The environment of the component owning a registration, which logs under the component's own category and identity.
    private static JSEnvironment CreateOwner(FakeLoggerFactory loggerFactory)
        => new(new FakeJSRuntime((_, _) => null), loggerFactory.CreateLogger(OwnerCategory), OwnerId);

    // Whether a log entry records a refusal under the owning component.
    private static bool IsOwnersRefusal(FakeLogEntry entry)
        => entry.Level == LogLevel.Debug
        && entry.Category == OwnerCategory
        && entry.Message.Contains(OwnerId.ToString(), StringComparison.Ordinal)
        && entry.Message.Contains("and was refused", StringComparison.Ordinal);

    /// <summary>The router's script as the tests see it: a module answering register, and the handle register hands back, each recording its calls; the page's entry takes the host's policy.</summary>
    private sealed class RecordingScript
    {
        public RecordingScript(bool refuses = false, bool holdsRegister = false)
        {
            Handle = new RecordingHandle();
            Held = holdsRegister ? new HeldJSObjectReference("register", (_, _) => null) : null;
            Module = new RecordingModule(
                identifier => identifier switch
                {
                    "register" when refuses => throw new JSException("refused"),
                    "register" => Handle,
                    _ => null,
                },
                Held);
        }

        public RecordingModule Module { get; }

        public RecordingHandle Handle { get; }

        public HeldJSObjectReference? Held { get; }
    }

    private sealed record Call(string Identifier, object?[]? Arguments);

    private sealed class RecordingModule(Func<string, object?> respond, HeldJSObjectReference? held) : IJSObjectReference
    {
        public List<Call> Calls { get; } = [];

        [SuppressMessage("Design", "CA1031", Justification = "The call faults with whatever the function throws, as a runtime call does.")]
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(new Call(identifier, args));

            if (held is not null && identifier == "register")
            {
                return held.InvokeAsync<TValue>(identifier, args);
            }

            try
            {
                return ValueTask.FromResult((TValue)respond(identifier)!);
            }
            catch (Exception ex)
            {
                return ValueTask.FromException<TValue>(ex);
            }
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
            => ValueTask.CompletedTask;
    }

    private sealed class RecordingHandle : IJSObjectReference
    {
        private readonly TaskCompletionSource _released = new();

        public List<Call> Calls { get; } = [];

        public Task Released
            => _released.Task;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(new Call(identifier, args));

            return ValueTask.FromResult<TValue>(default!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
        {
            _released.TrySetResult();

            return ValueTask.CompletedTask;
        }
    }

    public sealed class RouteKeys
    {
        [Fact]
        public void Should_name_each_key_its_routes_take_in_once_in_their_order()
        {
            // Arrange
            var profile = new InputProfile
            {
                InputRoutes =
                [
                    new InputRoute("test.next", new KeyBinding("ArrowDown"), new KeyBinding("ArrowUp") { Modifiers = new ModifierRequirement { Shift = true } }),
                    new InputRoute("test.choose", new KeyBinding("Enter"), new KeyBinding("ArrowDown")),
                ],
            };

            // Act
            var keys = InputRegistration.GetRouteKeys(profile);

            // Assert
            Assert.Equal("ArrowDown ArrowUp Enter", keys);
        }

        [Fact]
        public void Should_leave_out_a_key_bound_with_a_modifier_other_than_shift_one_bound_as_it_is_released_and_a_binding_of_no_key()
        {
            // Arrange
            var profile = new InputProfile
            {
                InputRoutes =
                [
                    new InputRoute("test.save", KeyBinding.Shortcut("s")),
                    new InputRoute("test.word", new KeyBinding("ArrowLeft") { Modifiers = new ModifierRequirement { Alt = true } }),
                    new InputRoute("test.release", new KeyBinding("Escape") { MatchesRelease = true }),
                    new InputRoute("test.find", new TypingBinding()),
                ],
            };

            // Act
            var keys = InputRegistration.GetRouteKeys(profile);

            // Assert
            Assert.Null(keys);
        }
    }

    public sealed class RouteClicks
    {
        [Fact]
        public void Should_name_the_button_of_each_click_its_routes_take_in_once_a_binding_of_any_button_the_primary()
        {
            // Arrange
            var profile = new InputProfile
            {
                InputRoutes =
                [
                    new InputRoute("test.choose", new ClickBinding { Button = 0 }, new ClickBinding { Button = 0, Modifiers = new ModifierRequirement { Shift = true } }),
                    new InputRoute("test.pick", new ClickBinding()),
                ],
            };

            // Act
            var buttons = InputRegistration.GetRouteClicks(profile);

            // Assert
            Assert.Equal("0", buttons);
        }

        [Fact]
        public void Should_leave_out_a_click_bound_with_a_modifier_other_than_shift_a_double_click_and_a_binding_of_no_click()
        {
            // Arrange
            var profile = new InputProfile
            {
                InputRoutes =
                [
                    new InputRoute("test.open", new ClickBinding { Button = 0, Modifiers = new ModifierRequirement { Primary = true } }),
                    new InputRoute("test.extend", new ClickBinding { Button = 0, Modifiers = new ModifierRequirement { Alt = true } }),
                    new InputRoute("test.edit", new ClickBinding { Button = 0, IsDouble = true }),
                    new InputRoute("test.next", new KeyBinding("ArrowDown")),
                ],
            };

            // Act
            var buttons = InputRegistration.GetRouteClicks(profile);

            // Assert
            Assert.Null(buttons);
        }
    }
}
