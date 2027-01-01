namespace Forma.Framework.Browser.Testing;

using System.Text;
using System.Text.Json;

using AngleSharp.Dom;

using Bunit;

using Forma.Framework.Browser.Interop;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A stand-in for the text fields' edits script under a bUnit context: it takes each field's attach, sends the edits the reader's typing makes through the owner's receiver as the browser does, and answers the owner's writes, its requests for a field's whole text and its commits of what a field holds.</summary>
public sealed class TextFieldDriver
{
    // The attribute bUnit writes an element's reference into.
    private const string ElementReferenceAttribute = "blazor:elementReference";

    // The capability a text field's edits attach as.
    private const string EditsCapability = "edits";

    private readonly BunitContext _context;
    private readonly List<Field> _fields = [];
    private readonly AttachHandler _attach;
    private readonly WriteHandler _write;
    private readonly ResendHandler _resend;
    private readonly FlushHandler _flush;
    private HeldAttach? _heldAttach;

    /// <summary>Sets the engine's module up on the context's interop, every other interaction attaching.</summary>
    public TextFieldDriver(BunitContext context)
        : this(context, SetupEngine(context))
    {
    }

    /// <summary>Takes the text fields' edits on <paramref name="engine"/>, an engine module set up already.</summary>
    public TextFieldDriver(BunitContext context, BunitJSModuleInterop engine)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(engine);

        _context = context;
        _attach = new AttachHandler(this);
        _write = new WriteHandler(this);
        _resend = new ResendHandler(this);
        _flush = new FlushHandler(this);
        engine.AddInvocationHandler(_attach);
        engine.AddInvocationHandler(_write);
        engine.AddInvocationHandler(_resend);
        engine.AddInvocationHandler(_flush);
    }

    /// <summary>Holds the next field's edits attaching until the attach is released, the field taking what the reader types meanwhile unsent, as one whose script is still loading does.</summary>
    /// <returns>The attach, whose release lets the field's edits listen.</returns>
    public HeldAttach HoldAttach()
        => _heldAttach = new HeldAttach(this);

    /// <summary>Leaves <paramref name="text"/> in <paramref name="fieldElement"/> as the reader types it, sending the edit at once where the field's edits listen and send each edit as it is typed. The first typing since the field's last edit takes the selection it held as the edit's previous one.</summary>
    /// <returns>A task that completes once the field's edits have taken the edit.</returns>
    public Task TypeAsync(IElement fieldElement, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var field = GetField(fieldElement);
        field.Value = text;

        if (!field.HasInputBegun)
        {
            field.HasInputBegun = true;
            field.PreviousSelection = field.Selection;
        }

        return field.SendsOnInput ? SendAsync(field, isCommit: false) : Task.CompletedTask;
    }

    /// <summary>Leaves the selection of <paramref name="fieldElement"/> between <paramref name="start"/> and <paramref name="end"/>, in the offsets the field counts its text in, which each edit it sends from then on carries.</summary>
    public void Select(IElement fieldElement, int start, int end)
        => GetField(fieldElement).Selection = new TextRange { Start = start, End = end };

    /// <summary>Commits the edit of <paramref name="fieldElement"/>, as the field does losing the focus.</summary>
    /// <returns>A task that completes once the field's edits have taken the commit.</returns>
    public Task CommitAsync(IElement fieldElement)
        => SendAsync(GetField(fieldElement), isCommit: true);

    /// <summary>Leaves <paramref name="text"/> in <paramref name="fieldElement"/> and commits it, as the reader does typing and leaving the field.</summary>
    /// <returns>A task that completes once the field's edits have taken the commit.</returns>
    public async Task ChangeAsync(IElement fieldElement, string text)
    {
        await TypeAsync(fieldElement, text).ConfigureAwait(false);
        await CommitAsync(fieldElement).ConfigureAwait(false);
    }

    /// <summary>Leaves <paramref name="text"/> in <paramref name="fieldElement"/> and commits it as the browser sends a text too long for one message, its inserted text streamed and held on its way until the edit is released.</summary>
    /// <returns>The edit, whose release lets its text arrive.</returns>
    public HeldEdit CommitHeld(IElement fieldElement, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var field = GetField(fieldElement);
        field.Value = text;
        var (start, removed, inserted) = Diff(field.Sent, field.Value);
        field.Sent = field.Value;
        field.IsCommitted = true;
        var revision = ++field.Revision;
        var stream = new TextStreamReference(Encoding.UTF8.GetBytes(inserted));
        var transfer = new JSTransfer { Stream = stream, IsText = true };
        var delivery = _context.Renderer.Dispatcher.InvokeAsync(() => field.Receiver.EditAsync(field.Token, revision, start, removed, transfer, isCommit: true, field.Selection, TakePreviousSelection(field)));

        return new HeldEdit(stream, delivery);
    }

    /// <summary>Leaves <paramref name="text"/> in <paramref name="fieldElement"/> and commits it as the browser sends a text too long for one message, its stream breaking on its way, and the whole text the browser then sends in its place breaking too, so the field's edits can't follow it until the reader's next edit or an action asks for it again.</summary>
    /// <returns>A task that completes once the field's edits have lost the replacement.</returns>
    public Task CommitBrokenAsync(IElement fieldElement, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var field = GetField(fieldElement);
        field.Value = text;
        var (start, removed, inserted) = Diff(field.Sent, field.Value);
        field.Sent = field.Value;
        field.IsCommitted = true;
        var revision = ++field.Revision;
        field.BreaksNextReplacement = true;

        return _context.Renderer.Dispatcher.InvokeAsync(() => field.Receiver.EditAsync(field.Token, revision, start, removed, CreateBrokenTransfer(inserted), isCommit: true, field.Selection, TakePreviousSelection(field)));
    }

    /// <summary>Has <paramref name="fieldElement"/> take no text of the owner's own from then on, as a field whose script the owner's writes don't reach.</summary>
    public void RefuseWrites(IElement fieldElement)
        => GetField(fieldElement).RefusesWrites = true;

    /// <summary>The text <paramref name="fieldElement"/> holds.</summary>
    public string GetText(IElement fieldElement)
        => GetField(fieldElement).Value;

    // The text a transfer carries inline, as the browser sends one within the transfer's budget.
    private static JSTransfer CreateInlineTransfer(string text)
        => new() { Value = CreateAnswer(text) };

    // A text's stream that breaks as it is read.
    private static JSTransfer CreateBrokenTransfer(string text)
    {
        var stream = new TextStreamReference(Encoding.UTF8.GetBytes(text), new IOException("The stream broke on its way."));
        stream.Release();

        return new() { Stream = stream, IsText = true };
    }

    // The JSON the browser answers a value as.
    private static JsonElement CreateAnswer<TValue>(TValue value)
        => JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web);

    // The selection the field held as its next edit's first typing began, which goes with that edit.
    private static TextRange? TakePreviousSelection(Field field)
    {
        var previousSelection = field.PreviousSelection;
        field.PreviousSelection = null;
        field.HasInputBegun = false;

        return previousSelection;
    }

    private static BunitJSModuleInterop SetupEngine(BunitContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var engine = context.JSInterop.SetupModule(DomRoots.Engine.Path);
        engine.Mode = JSRuntimeMode.Loose;
        engine.Setup<JsonElement>("attach", _ => true).SetResult(CreateAnswer(true));

        return engine;
    }

    // The edit that turns one text into another, never parting a surrogate pair, as the browser computes it.
    private static (int Start, int Removed, string Inserted) Diff(string before, string after)
    {
        var shortest = Math.Min(before.Length, after.Length);
        var start = 0;

        while (start < shortest && before[start] == after[start])
        {
            start++;
        }

        if (start > 0 && char.IsHighSurrogate(before[start - 1]))
        {
            start--;
        }

        var end = 0;

        while (end < shortest - start && before[before.Length - 1 - end] == after[after.Length - 1 - end])
        {
            end++;
        }

        if (end > 0 && char.IsLowSurrogate(before[^end]))
        {
            end--;
        }

        return (start, before.Length - start - end, after[start..^end]);
    }

    // A field is found by the reference its element was rendered with. bUnit leaves the reference empty on an element it draws again, so
    // every lookup first notes the id of each field's element still carrying its reference, and a field is found by that id, or as the one
    // field whose reference no element in the markup carries.
    private Field GetField(IElement fieldElement)
    {
        ArgumentNullException.ThrowIfNull(fieldElement);

        IEnumerable<IElement> elements = fieldElement.GetRoot() is IParentNode root ? root.QuerySelectorAll("*") : [];
        var carriedReferences = new HashSet<string>();

        foreach (var element in elements)
        {
            if (element.GetAttribute(ElementReferenceAttribute) is { Length: > 0 } reference)
            {
                carriedReferences.Add(reference);

                foreach (var candidate in _fields.Where(candidate => candidate.ElementId == reference && !string.IsNullOrEmpty(element.Id)))
                {
                    candidate.DomId = element.Id;
                }
            }
        }

        var elementId = fieldElement.GetAttribute(ElementReferenceAttribute);
        var redrawnFields = _fields.Where(candidate => !carriedReferences.Contains(candidate.ElementId ?? string.Empty)).ToList();

        return (string.IsNullOrEmpty(elementId) ? null : _fields.LastOrDefault(candidate => candidate.ElementId == elementId))
            ?? (string.IsNullOrEmpty(fieldElement.Id) ? null : _fields.LastOrDefault(candidate => candidate.DomId == fieldElement.Id))
            ?? (string.IsNullOrEmpty(elementId) && redrawnFields.Count == 1 ? redrawnFields[0] : null)
            ?? throw new InvalidOperationException($"No text field's edits are attached to <{fieldElement.LocalName}>.");
    }

    private Field? FindField(object? runtimeKey, object? token)
        => _fields.SingleOrDefault(field => field.RuntimeKey == (string?)runtimeKey && field.Token == (string?)token);

    // A field whose edits don't listen yet sends nothing; what the reader typed meanwhile goes as they attach.
    private Task SendAsync(Field field, bool isCommit)
    {
        if (!field.IsListening || (field.Value == field.Sent && !isCommit))
        {
            return Task.CompletedTask;
        }

        var (start, removed, inserted) = Diff(field.Sent, field.Value);
        field.Sent = field.Value;
        field.IsCommitted = isCommit;
        var revision = ++field.Revision;

        return _context.Renderer.Dispatcher.InvokeAsync(() => field.Receiver.EditAsync(field.Token, revision, start, removed, CreateInlineTransfer(inserted), isCommit, field.Selection, TakePreviousSelection(field)));
    }

    /// <summary>An edit whose text is streamed and held on its way.</summary>
    public sealed class HeldEdit
    {
        private readonly TextStreamReference _stream;
        private readonly Task _delivery;

        internal HeldEdit(TextStreamReference stream, Task delivery)
        {
            _stream = stream;
            _delivery = delivery;
        }

        /// <summary>Lets the edit's text arrive.</summary>
        /// <returns>A task that completes once the field's edits have taken it.</returns>
        public Task ReleaseAsync()
        {
            _stream.Release();

            return _delivery;
        }
    }

    /// <summary>A field's edits attaching, held until released.</summary>
    public sealed class HeldAttach
    {
        private readonly TextFieldDriver _driver;
        private readonly TaskCompletionSource<JsonElement> _answer = new();
        private Field? _field;

        internal HeldAttach(TextFieldDriver driver)
        {
            _driver = driver;
        }

        /// <summary>Lets the field's edits listen, on the renderer, sending what the reader typed meanwhile as the field holding the focus does, ahead of the attach's answer.</summary>
        /// <returns>A task that completes once the field has taken the release.</returns>
        /// <exception cref="InvalidOperationException">No field's edits have begun attaching.</exception>
        public async Task ReleaseAsync()
        {
            var field = _field ?? throw new InvalidOperationException("No text field's edits have begun attaching.");
            var dispatcher = _driver._context.Renderer.Dispatcher;

            await dispatcher.InvokeAsync(() => Release(field)).ConfigureAwait(false);
            await dispatcher.InvokeAsync(static () => { }).ConfigureAwait(false);
        }

        internal Task<JsonElement> Hold(Field field)
        {
            _field = field;
            field.IsListening = false;

            return _answer.Task;
        }

        private void Release(Field field)
        {
            field.IsListening = true;

            if (field.SendsOnInput)
            {
                _ = _driver.SendAsync(field, isCommit: false);
            }

            _answer.SetResult(CreateAnswer(true));
        }
    }

    /// <summary>A field's edits as the browser keeps them: the text it holds, the text it last sent, the selection it sends with each edit, the revision it stands at, whether they listen and whether the last edit sent committed.</summary>
    internal sealed class Field(string runtimeKey, string token, DomReceiver receiver)
    {
        public string RuntimeKey { get; } = runtimeKey;

        public string Token { get; } = token;

        public DomReceiver Receiver { get; } = receiver;

        public string? ElementId { get; set; }

        public string? DomId { get; set; }

        public bool SendsOnInput { get; set; }

        public string Value { get; set; } = string.Empty;

        public string Sent { get; set; } = string.Empty;

        public TextRange? Selection { get; set; }

        public TextRange? PreviousSelection { get; set; }

        public bool HasInputBegun { get; set; }

        public int Revision { get; set; }

        public (int Number, int Revision)? Write { get; set; }

        public bool BreaksNextReplacement { get; set; }

        public bool RefusesWrites { get; set; }

        public bool IsListening { get; set; } = true;

        public bool IsCommitted { get; set; } = true;
    }

    /// <summary>A text's stream that opens once it is released, as a long text's chunks are still on their way, and breaks as it opens where it carries a failure.</summary>
    internal sealed class TextStreamReference(byte[] bytes, IOException? failure = null) : IJSStreamReference
    {
        // Plain, so the reader's continuation runs where the test releases it.
        private readonly TaskCompletionSource _release = new();

        /// <inheritdoc />
        public long Length
            => bytes.Length;

        /// <summary>Lets the stream open.</summary>
        public void Release()
            => _release.TrySetResult();

        /// <inheritdoc />
        public async ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            await _release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            return failure is null ? new MemoryStream(bytes, writable: false) : throw failure;
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
            => ValueTask.CompletedTask;
    }

    /// <summary>Attaches a field's edits, which go on from where its previous attach left them.</summary>
    private sealed class AttachHandler(TextFieldDriver driver)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "attach" && invocation.Arguments is [.., DomAttachRequest { Capability: EditsCapability }], isCatchAllHandler: false)
    {
        protected override Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            var runtimeKey = (string)invocation.Arguments[0]!;
            var request = (DomAttachRequest)invocation.Arguments[^1]!;
            var options = JsonSerializer.SerializeToElement(request.Options, request.Options.GetType(), JsonSerializerOptions.Web);
            var field = driver.FindField(runtimeKey, request.Token);

            if (field is null)
            {
                var text = options.GetProperty("text").GetString()!;
                field = new Field(runtimeKey, request.Token, ((DotNetObjectReference<DomReceiver>)invocation.Arguments[1]!).Value)
                {
                    Value = text,
                    Sent = text,
                    Revision = options.GetProperty("revision").GetInt32(),
                };
                driver._fields.Add(field);
            }

            field.ElementId = request.Target.Id;
            field.SendsOnInput = options.GetProperty("sendsOnInput").GetBoolean();

            if (driver._heldAttach is { } heldAttach)
            {
                driver._heldAttach = null;

                return heldAttach.Hold(field);
            }

            return Task.FromResult(CreateAnswer(true));
        }
    }

    /// <summary>Commits what a field holds where it holds an edit not yet committed, sending the commit ahead of answering the revision it then stands at, as the browser's message does.</summary>
    private sealed class FlushHandler(TextFieldDriver driver)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "invoke" && invocation.Arguments[3] is "flush", isCatchAllHandler: false)
    {
        protected override Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            if (driver.FindField(invocation.Arguments[0], invocation.Arguments[1]) is not { } field)
            {
                return Task.FromResult(CreateAnswer<int?>(null));
            }

            if (field.Value != field.Sent || !field.IsCommitted)
            {
                _ = driver.SendAsync(field, isCommit: true);
            }

            return Task.FromResult(CreateAnswer<int?>(field.Revision));
        }
    }

    /// <summary>Writes a text of the owner's own into a field, answering the revision it then stands at.</summary>
    private sealed class WriteHandler(TextFieldDriver driver)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "invoke" && invocation.Arguments[3] is "write", isCatchAllHandler: false)
    {
        protected override Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            if (driver.FindField(invocation.Arguments[0], invocation.Arguments[1]) is not { } field || field.RefusesWrites)
            {
                return Task.FromResult(CreateAnswer<int?>(null));
            }

            // A write made again, as one whose answer a dropped connection lost, was taken once.
            var number = (int)invocation.Arguments[5]!;

            if (field.Write is { } write && write.Number == number)
            {
                return Task.FromResult(CreateAnswer<int?>(write.Revision));
            }

            field.Value = field.Sent = (string)invocation.Arguments[4]!;
            field.Write = (number, ++field.Revision);

            return Task.FromResult(CreateAnswer<int?>(field.Revision));
        }
    }

    /// <summary>Sends the owner a field's whole text where the owner's copy stands at another revision, ahead of answering, as the browser's message does.</summary>
    private sealed class ResendHandler(TextFieldDriver driver)
        : JSRuntimeInvocationHandlerBase<JsonElement>(invocation => invocation.Identifier == "invoke" && invocation.Arguments[3] is "resend", isCatchAllHandler: false)
    {
        protected override async Task<JsonElement> HandleAsync(JSRuntimeInvocation invocation)
        {
            if (driver.FindField(invocation.Arguments[0], invocation.Arguments[1]) is not { } field || (int)invocation.Arguments[4]! == field.Revision)
            {
                return CreateAnswer(false);
            }

            var text = field.BreaksNextReplacement ? CreateBrokenTransfer(field.Sent) : CreateInlineTransfer(field.Sent);
            field.BreaksNextReplacement = false;
            await field.Receiver.ReplaceAsync(field.Token, field.Revision, text).ConfigureAwait(false);

            return CreateAnswer(true);
        }
    }
}
