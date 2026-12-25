namespace Forma.Tests.Blazor;

using System.Text.Json;

using Bunit;

using Forma.Framework.Browser.Interop;
using Forma.Tests.Browser;
using Forma.Tests.Interop;

using Microsoft.JSInterop;

/// <summary>A stand-in for the suggestions script under a bUnit context: it takes each field's suggestions attaching, sends the searches and the session ends a test makes through the owner's receiver as the browser does, and answers each dismissal as the browser does, holding the next attach or dismissal where a test asks.</summary>
public sealed class SuggestionsProbe
{
    private readonly BunitContext _context;
    private readonly AttachHandler _attach;
    private readonly DismissHandler _dismiss;
    private HeldAnswer? _heldAttach;
    private HeldAnswer? _heldDismissal;

    /// <summary>Sets the engine's module up on the context's interop, every interaction attaching.</summary>
    public SuggestionsProbe(BunitContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        Engine = context.JSInterop.SetupModule(FakeDomBrowser.EnginePath);
        Engine.Mode = JSRuntimeMode.Loose;
        _attach = new AttachHandler(this);
        Engine.AddInvocationHandler(_attach);
        _dismiss = new DismissHandler(this);
        Engine.AddInvocationHandler(_dismiss);
    }

    /// <summary>The engine's module, which the text field driver or a probe of another capability takes its own interactions on.</summary>
    public BunitJSModuleInterop Engine { get; }

    /// <summary>Every attach of a field's suggestions so far, in order.</summary>
    public IReadOnlyList<JSRuntimeInvocation> Attaches
        => [.. Engine.Invocations.Where(invocation => invocation.Identifier == "attach" && FakeDomBrowser.GetRequestField(invocation.Arguments, "capability") is "suggestions")];

    /// <summary>Every detach of a field's suggestions so far, in order.</summary>
    public IReadOnlyList<JSRuntimeInvocation> Detaches
    {
        get
        {
            var tokens = Attaches.Select(attach => (string?)FakeDomBrowser.GetRequestField(attach.Arguments, "token")).ToHashSet();

            return [.. Engine.Invocations.Where(invocation => invocation.Identifier == "detach" && tokens.Contains((string?)invocation.Arguments[1]))];
        }
    }

    /// <summary>How many times an owner asked the browser to close a field's list.</summary>
    public int Dismissals
        => Engine.Invocations.Count(invocation => invocation.Identifier == "invoke" && invocation.Arguments[3] is "dismiss");

    /// <summary>Reads a field of what an attach asked the browser for: <c>token</c>, <c>generation</c>, <c>capability</c>, <c>target</c> or <c>options</c>.</summary>
    public static object? GetRequestField(JSRuntimeInvocation attach, string field)
        => FakeDomBrowser.GetRequestField(attach.Arguments, field);

    /// <summary>Reads an option of what an attach asked the browser for.</summary>
    public static object? GetOption(JSRuntimeInvocation attach, string option)
        => FakeDomBrowser.GetOption(attach.Arguments, option);

    /// <summary>Holds the answer to the next attach of a field's suggestions until it is released, as a browser whose answer is on its way does.</summary>
    /// <returns>The attach, whose release lets its answer arrive, the suggestions attached.</returns>
    public HeldAnswer HoldAttach()
        => _heldAttach = new HeldAnswer(InteropAnswer.Of(true));

    /// <summary>Holds the answer to the next dismissal until it is released, as a browser whose answer is on its way does.</summary>
    /// <returns>The dismissal, whose release lets its answer arrive, the list closed.</returns>
    public HeldAnswer HoldDismissal()
        => _heldDismissal = new HeldAnswer(InteropAnswer.Of<bool?>(null));

    /// <summary>Sends the search the field attached last makes for <paramref name="session"/> at <paramref name="revision"/>, on the renderer.</summary>
    /// <returns>A task that completes as the field's suggestions have handled the search.</returns>
    public Task SearchAsync(int session, int revision, string trigger, string text, int fieldLength)
    {
        var (receiver, token) = GetReceiver();

        return _context.Renderer.Dispatcher.InvokeAsync(() => receiver.SearchSuggestionsAsync(token, session, revision, trigger, text, fieldLength));
    }

    /// <summary>Sends the end of <paramref name="session"/> for the field attached last, as the browser does once the reader dismisses its list or accepts a suggestion, on the renderer.</summary>
    /// <returns>A task that completes as the field's suggestions have ended the session.</returns>
    public Task EndAsync(int session)
    {
        var (receiver, token) = GetReceiver();

        return _context.Renderer.Dispatcher.InvokeAsync(() => receiver.EndSuggestionsAsync(token, session));
    }

    /// <summary>Sends the search the field attached last makes, with the renderer held meanwhile, after <paramref name="answer"/> has completed an earlier search's answer off it, so the field's suggestions take the search ahead of that answer.</summary>
    /// <returns>A task that completes once the renderer has acted on the earlier answer, with the task that completes as the field's suggestions have handled the search.</returns>
    public async Task<Task> SearchPastAnswerAsync(Action answer, int session, int revision, string trigger, string text, int fieldLength)
    {
        ArgumentNullException.ThrowIfNull(answer);

        var (receiver, token) = GetReceiver();
        Task? searching = null;

        // The answer completes on a thread of its own while the renderer waits, so its continuation is queued behind the search.
        await _context.Renderer.Dispatcher.InvokeAsync(() =>
        {
            var answering = new Thread(() => answer());
            answering.Start();
            answering.Join();
            searching = receiver.SearchSuggestionsAsync(token, session, revision, trigger, text, fieldLength);
        }).ConfigureAwait(false);
        await _context.Renderer.Dispatcher.InvokeAsync(static () => { }).ConfigureAwait(false);

        return searching!;
    }

    // The receiver and token of the field whose suggestions attached last.
    private (DomReceiver Receiver, string Token) GetReceiver()
    {
        var attach = Attaches.Count > 0 ? Attaches[^1] : throw new InvalidOperationException("No field's suggestions have attached.");

        return (((DotNetObjectReference<DomReceiver>)attach.Arguments[1]!).Value, (string)FakeDomBrowser.GetRequestField(attach.Arguments, "token")!);
    }

    /// <summary>A call whose answer is held until released.</summary>
    public sealed class HeldAnswer
    {
        // Plain, so the call's continuation runs inline where the release completes it.
        private readonly TaskCompletionSource<JsonElement> _answer = new();
        private readonly JsonElement _released;

        internal HeldAnswer(JsonElement released)
        {
            _released = released;
        }

        internal Task<JsonElement> Answer
            => _answer.Task;

        /// <summary>Lets the answer arrive.</summary>
        public void Release()
            => _answer.SetResult(_released);
    }

    /// <summary>Answers each attach that it attached, or holds the next attach of a field's suggestions where the test asked.</summary>
    private sealed class AttachHandler(SuggestionsProbe probe)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "attach", isCatchAllHandler: false)
    {
        protected override Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            if (probe._heldAttach is { } heldAttach && FakeDomBrowser.GetRequestField(invocation.Arguments, "capability") is "suggestions")
            {
                probe._heldAttach = null;

                return heldAttach.Answer;
            }

            return Task.FromResult(InteropAnswer.Of(true));
        }
    }

    /// <summary>Answers each dismissal with nothing, as the browser does, or holds it where the test asked.</summary>
    private sealed class DismissHandler(SuggestionsProbe probe)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "invoke" && invocation.Arguments[3] is "dismiss", isCatchAllHandler: false)
    {
        protected override Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            if (probe._heldDismissal is { } heldDismissal)
            {
                probe._heldDismissal = null;

                return heldDismissal.Answer;
            }

            return Task.FromResult(InteropAnswer.Of<bool?>(null));
        }
    }
}
