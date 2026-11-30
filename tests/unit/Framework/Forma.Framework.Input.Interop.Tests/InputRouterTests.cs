namespace Forma.Framework.Input.Interop.Tests;

using Forma.Framework.Input.Interop.Tests.Support;
using Forma.Framework.Input.Keyboard;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class InputRouterTests
{
    private static readonly InputProfile Profile = new() { InputRoutes = [new InputRoute("test.next", new KeyBinding("ArrowDown"))] };
    private static readonly ElementReference Element = new("element");

    [Fact]
    public async Task Should_register_a_scope_while_the_host_s_policy_is_still_on_its_way()
    {
        // Arrange — the script yet to answer the host's policy
        using var loggerFactory = new FakeLoggerFactory();
        var calls = new List<string>();
        await using var handle = new FakeJSObjectReference((_, _) => null);
        await using var module = new HeldJSObjectReference("configure", (identifier, _) => Record(calls, identifier, handle));
        await using var router = CreateRouter(module, loggerFactory, new InputRouterOptions());

        // Act
        var registering = router.RegisterAsync<object>(Element, Profile).AsTask();
        var callsWhileConfiguring = calls.ToList();
        module.Answer(null);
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
        // Arrange — the script throwing on the host's policy and taking the registration
        using var loggerFactory = new FakeLoggerFactory();
        await using var handle = new FakeJSObjectReference((_, _) => null);
        await using var module = new FakeJSObjectReference((identifier, _) => identifier == "configure" ? throw new JSException("refused") : handle);
        await using var router = CreateRouter(module, loggerFactory, new InputRouterOptions());

        // Act
        var scope = await router.RegisterAsync<object>(Element, Profile);

        // Assert
        Assert.Multiple(
            () => Assert.Null(scope),
            () => Assert.True(handle.IsDisposed));
    }

    [Fact]
    public async Task Should_send_the_host_s_routes_while_its_policy_is_still_on_its_way()
    {
        // Arrange — the script yet to answer the host's policy
        using var loggerFactory = new FakeLoggerFactory();
        var calls = new List<string>();
        await using var handle = new FakeJSObjectReference((_, _) => null);
        await using var module = new HeldJSObjectReference("configure", (identifier, _) => Record(calls, identifier, handle));
        var options = new InputRouterOptions { Routes = [new InputRoute("host.save", new KeyBinding("s"))] };
        await using var router = CreateRouter(module, loggerFactory, options, new IgnoringActionHandler());

        // Act
        var configuring = router.ConfigureAsync();
        var callsWhileConfiguring = calls.ToList();
        module.Answer(null);
        var isConfigured = await configuring;

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["registerHost"], callsWhileConfiguring),
            () => Assert.True(isConfigured));
    }

    private static InputRouter CreateRouter(IJSObjectReference module, FakeLoggerFactory loggerFactory, InputRouterOptions options, IInputActionHandler? hostHandler = null)
        => new(new FakeJSRuntime((identifier, _) => identifier == "import" ? module : throw new JSException($"'{identifier}' is not an import.")), loggerFactory.CreateLogger<InputRouter>(), options, hostHandler);

    // Records a call the script answers, answering a registration with its scope's handle.
    private static IJSObjectReference? Record(List<string> calls, string identifier, IJSObjectReference handle)
    {
        calls.Add(identifier);

        return identifier is "register" or "registerHost" ? handle : null;
    }

    /// <summary>A host's handler that performs nothing.</summary>
    private sealed class IgnoringActionHandler : IInputActionHandler
    {
        public Task HandleAsync(string action, InputInfo input)
            => Task.CompletedTask;
    }
}
