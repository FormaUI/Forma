namespace Forma.Framework.Browser.Interop.Text;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;

/// <summary>A text field's text as .NET holds it, following the edits the field sends and writing .NET's own changes through the field.</summary>
/// <remarks>
/// The field numbers its edits by revision across every registration of it, and .NET applies them in that order: an edit arriving ahead of its
/// predecessor waits for it, and one whose revision the text has already passed is dropped. An edit that cannot be applied, its inserted text
/// refused or broken on its way, its range outside the text, its revision further ahead than a field's edits reach, or the text it leaves
/// longer than the field's maximum length where it lengthens it, has the field send its whole text in its place, which is refused where it
/// is longer than the field's maximum length and the text .NET holds. A text of .NET's own is written
/// through the field, which answers the revision it then stands at; the edits arriving meanwhile wait, and those it supersedes are dropped,
/// one lost or still being read among them, with what they committed. A
/// write the field has not taken is made once it is attached, and again as the connection comes back, under the number it was first made
/// with, so a field that had taken it answers the revision it took it at and keeps what the reader typed since. Each change is handed to the
/// handler in turn, the next edit applied once the handler has finished with the last, so a change's work is done before the next arrives.
/// A change an edit makes carries the selection the field held after that edit, and the one it held as the edit's first input began.
/// The browser sends a field's edits in the order they happen and ahead of any action raised after them, so an action that settles the edits
/// before it reads the text sees every edit made before it; a field whose edits were attaching as the action began commits what it holds once
/// they land, since what the reader typed before they listened went unsent. An edit received after the action began, which a whole text asked
/// for meanwhile carries too, ends the action unsettled, since the text it would read is no longer the one the reader acted on. A whole text
/// lost on its way, or that could not be asked for, is asked for once more by an action settling the field; one refused waits for the reader's
/// next edit.
/// </remarks>
public sealed class DomTextEdits : IAsyncDisposable, IDomRegistrationHost<TextEditOptions>
{
    // The most revisions an edit stands ahead of the text while the edits between are on their way, far more than a field sends at once.
    private const int MaximumWaitingEdits = 256;

    private static readonly DomCapability<TextEditOptions> EditCapability = new(DomRoots.Engine, "edits", DescribeEdits);

    private readonly DomSession _session;
    private readonly DomRegistration<TextEditOptions> _registration;
    private readonly Func<TextChange, Task> _handler;
    private readonly SortedList<int, Arrival> _arrivals = [];
    private Arrival? _replacement;
    private TextEditOptions _options = new();
    private string _text;
    private int _revision;
    private int _receivedRevision;
    private string? _shownText;
    private string? _pendingText;
    private int _writeNumber;
    private bool _isApplying;
    private bool _isWriting;
    private bool _needsReplacement;
    private bool _isReplacementRequested;
    private bool _hasLostCommit;
    private bool _isFaulted;
    private bool _isRefused;
    private bool _isFaultReported;
    private bool _isRefusalReported;
    private Task _sync = Task.CompletedTask;
    private TaskCompletionSource? _changeSignal;

    /// <summary>Creates the edits of a text field holding <paramref name="text"/>, made through <paramref name="engine"/> and handing each change they make to <paramref name="handler"/>, which follow the field once synced with its element.</summary>
    public DomTextEdits(DomEngine engine, string? text, Func<TextChange, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(handler);

        _session = engine.Session;
        _handler = handler;
        _text = text ?? string.Empty;
        _shownText = text;
        _registration = new DomRegistration<TextEditOptions>(_session, EditCapability, this, isReleased: engine.IsDisposed);
        _session.AddEditTarget(_registration.Token, this);
    }

    /// <summary>The text as .NET holds it.</summary>
    public string Text
        => _text;

    /// <summary>Whether the field's edits have been released.</summary>
    public bool IsDisposed
        => _registration.IsDisposed;

    /// <summary>Whether the text can't follow the field's edits: an edit was lost on its way or fell outside the text, and the field's whole text, which replaces it, was refused, broke on its way, or could not be asked for, until a whole text or a write of .NET's own takes its place.</summary>
    public bool IsFaulted
        => _isFaulted;

    /// <summary>Whether the text can't follow the field's edits because the field's whole text was refused, for its length or because it can't be read, rather than lost on its way.</summary>
    public bool IsRefused
        => _isFaulted && _isRefused;

    // Every edit received is applied, and nothing of .NET's own waits to be written.
    private bool IsSettled
        => !_isApplying && !_isWriting && _pendingText is null && _replacement is null && !_needsReplacement && _arrivals.Count == 0;

    // A field's maximum length counts UTF-16 code units, each at most three bytes of UTF-8.
    private long AcceptedLength
        => _options.MaxLength is { } maxLength ? 3L * maxLength : _session.TransferOptions.MaximumLength;

    // A field's whole text can also be as long as a text .NET put there past its maximum length, which the reader can shorten and not lengthen.
    private long ReplacementLength
        => _options.MaxLength is { } maxLength ? 3L * Math.Max(maxLength, _text.Length) : _session.TransferOptions.MaximumLength;

    /// <summary>The text a field renders as its value while its component shows <paramref name="text"/>.</summary>
    /// <remarks>
    /// While the text shown is the one .NET holds, the field keeps the text it was last rendered or written with, so a render never reverts typing
    /// that outpaced it; a text of .NET's own is rendered as it is written.
    /// </remarks>
    public string? GetShownText(string? text)
        => (text ?? string.Empty) == (_pendingText ?? _text) ? _shownText : text;

    /// <summary>Brings the edits in step with the field: <paramref name="element"/> sending them as <paramref name="options"/> sets out, with <paramref name="text"/> written through it where it differs from the text .NET holds.</summary>
    /// <exception cref="ArgumentException">The options name an empty count output.</exception>
    public async Task SyncAsync(ElementReference element, string? text, TextEditOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.MaxLength is { } maxLength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1, nameof(options));
        }

        if (options.CountOutputId is { } countOutputId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(countOutputId, nameof(options));
        }

        if (IsDisposed)
        {
            return;
        }

        if ((text ?? string.Empty) != (_pendingText ?? _text))
        {
            _pendingText = text ?? string.Empty;
            _shownText = text;
            _writeNumber++;
        }
        else if (_pendingText is null && text is not null)
        {
            // The component's string takes the place of an equal one the edits hold, as a whole text the field sent again leaves, so the
            // renders after this one compare the two at once.
            _text = text;
        }

        _options = options;
        var sync = _sync = _registration.SyncAsync(element, options, shouldApply: true);
        await sync;
        await WriteAsync();
    }

    /// <summary>Waits until the text holds every edit the field sent before the call, and none it sent after, an attach under way having landed first; a field whose edits were attaching commits what it holds.</summary>
    /// <returns>Whether the text holds them, which it doesn't where it can't follow the field's edits or the reader edited the field meanwhile.</returns>
    public async Task<bool> SettleAsync()
    {
        // Every edit the field sent before the call has been received, by the browser's own order, so the text stands at this revision as the call is made.
        var target = Math.Max(_revision, _receivedRevision);
        var wasAttached = _registration.IsActive;
        await _sync;

        if (IsDisposed || !_registration.IsActive)
        {
            return !IsFaulted;
        }

        // What the reader typed before the edits listened went unsent, so the field commits it, ahead of answering the revision it stands at.
        if (!wasAttached && await _registration.TryInvokeAsync("invoke", DomJsonContext.Default.NullableInt32, createsState: false, _session.RuntimeKey, _registration.Token, _registration.Generation, "flush") is { } flushedRevision)
        {
            target = flushedRevision;
        }

        var hasAskedAgain = false;

        while (!IsDisposed)
        {
            // An edit the reader made after the call ends it, since the text it would read is no longer the one the reader acted on.
            if (_receivedRevision > target)
            {
                return false;
            }

            if (_pendingText is not null && !_isWriting)
            {
                await WriteAsync();

                if (_pendingText is not null)
                {
                    return false;
                }
            }

            // A whole text lost on its way is asked for once more, as the reader left it; one refused waits for the reader to change it, and a
            // write of .NET's own under way takes the place of either.
            if (IsFaulted && !_isReplacementRequested && !_isApplying && !_isWriting)
            {
                if (_isRefused || hasAskedAgain)
                {
                    return false;
                }

                hasAskedAgain = true;
                await ApplyAsync();
                continue;
            }

            if (IsSettled && _revision >= target)
            {
                // A form's other fields may still be settling, and the reader can edit this one meanwhile.
                TextEditScope.JoinSettle(() => _receivedRevision <= target);

                return true;
            }

            // An edit sent ahead of the call that hasn't arrived was lost, and the field's whole text takes its place, asked for once.
            if (!_needsReplacement && !_isApplying && (IsSettled || (_arrivals.Count > 0 && !_arrivals.ContainsKey(_revision + 1))))
            {
                _needsReplacement = true;
                await ApplyAsync();
                continue;
            }

            await (_changeSignal ??= new TaskCompletionSource()).Task;
        }

        return !IsFaulted;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => _registration.DisposeAsync();

    /// <summary>Takes the edit the field made at <paramref name="revision"/>, with the selection it held after it and the one it held as the edit's first input began.</summary>
    internal Task ReceiveEditAsync(int revision, int startIndex, int removedLength, JSTransfer insertedText, bool isCommit, TextRange? selection, TextRange? previousSelection)
        => ReceiveAsync(new Arrival(revision, insertedText, startIndex, removedLength, isCommit, Selection: selection, PreviousSelection: previousSelection));

    /// <summary>Takes the field's whole text at <paramref name="revision"/>, in place of the edits that led to it.</summary>
    internal Task ReceiveReplacementAsync(int revision, JSTransfer text)
        => ReceiveAsync(new Arrival(revision, text));

    /// <summary>Writes a text the field has not taken, and has the field send its whole text where it stands at another revision, as the connection comes back.</summary>
    internal async Task ResyncAsync()
    {
        if (IsDisposed || !_registration.IsActive)
        {
            return;
        }

        // A replacement asked for before the connection went may never have been sent.
        _isReplacementRequested = false;
        await WriteAsync();

        if (!_isReplacementRequested)
        {
            await RequestReplacementAsync();
        }

        await ReportFaultAsync();
        SignalChange();
    }

    /// <inheritdoc />
    async Task<bool> IDomRegistrationHost<TextEditOptions>.EstablishAsync(ElementReference element, TextEditOptions options, int generation)
        => await _registration.TryInvokeAsync("attach", DomJsonContext.Default.Boolean, createsState: true, _session.RuntimeKey, _session.Receiver, new DomAttachRequest
        {
            Token = _registration.Token,
            Generation = generation,
            Capability = EditCapability.Name,
            Target = element,
            Options = (EditsDescription)EditCapability.DescribeOptions(options) with { Text = _text, Revision = _revision },
        });

    /// <inheritdoc />
    void IDomRegistrationHost<TextEditOptions>.OnEstablished(int generation)
    {
    }

    /// <inheritdoc />
    void IDomRegistrationHost<TextEditOptions>.OnInvalidated()
    {
        // Edits outlive a generation, since the field numbers them across its registrations; they go with the registration's release alone.
        if (IsDisposed)
        {
            _ = DiscardAsync();
            SignalChange();
        }
    }

    private async Task ReceiveAsync(Arrival arrival)
    {
        var isPassed = arrival.IsReplacement ? arrival.Revision < _revision : arrival.Revision <= _revision;

        // An edit further ahead than the field's edits reach is released unread, and the field sends its whole text in its place.
        if (!IsDisposed && !isPassed && !arrival.IsReplacement && (long)arrival.Revision - _revision > MaximumWaitingEdits)
        {
            DomLog.EditTooFarAhead(_session.Logger, _registration.Token, arrival.Revision, _session.RuntimeId);
            await arrival.Transfer.DiscardAsync();
            MarkLost(arrival);
            await ApplyAsync();
            return;
        }

        // Taken before anything is awaited, so an action raised after the arrival finds the field at its revision.
        _receivedRevision = Math.Max(_receivedRevision, arrival.Revision);

        if (IsDisposed || isPassed || (!arrival.IsReplacement && !_arrivals.TryAdd(arrival.Revision, arrival)))
        {
            // A replacement the text has passed answers the request for it, as one taken does.
            if (arrival.IsReplacement)
            {
                _isReplacementRequested = false;
            }

            await arrival.Transfer.DiscardAsync();
            return;
        }

        if (arrival.IsReplacement)
        {
            if (_replacement is { } earlierReplacement)
            {
                await earlierReplacement.Transfer.DiscardAsync();
            }

            _replacement = arrival;
        }

        // A write the field hasn't taken holds what arrives, so an arrival makes it again first.
        if (_pendingText is not null)
        {
            await WriteAsync();
            return;
        }

        await ApplyAsync();
    }

    private async Task WriteAsync()
    {
        if (_isWriting)
        {
            return;
        }

        _isWriting = true;
        var hasWritten = false;

        try
        {
            while (!IsDisposed && _registration.IsActive && _pendingText is { } text)
            {
                var connection = _session.Connection;
                var revision = await _registration.TryInvokeAsync("invoke", DomJsonContext.Default.NullableInt32, createsState: false, _session.RuntimeKey, _registration.Token, _registration.Generation, "write", text, _writeNumber);

                // A write the browser hadn't answered as its connection went is made again over the next, under its number, so a field that took it answers where it took it.
                if (revision is not { } writtenRevision)
                {
                    if (connection.IsCancellationRequested)
                    {
                        continue;
                    }

                    break;
                }

                if (_pendingText == text)
                {
                    _pendingText = null;
                }

                await AdoptAsync(text, writtenRevision);

                // The field holds .NET's text in place of every edit made before the write, those lost and what they committed among them.
                _needsReplacement = false;
                _isFaulted = false;
                _hasLostCommit = false;
                hasWritten = true;
            }
        }
        finally
        {
            _isWriting = false;
        }

        // A pass follows a write alone, so a sync with nothing to write leaves a field whose whole text was refused to its next arrival.
        if (hasWritten)
        {
            await ApplyAsync();
        }

        SignalChange();
    }

    // The field sends its replacement ahead of answering, so the request is marked as made before the call goes out.
    private async Task RequestReplacementAsync()
    {
        _isReplacementRequested = true;

        var connection = _session.Connection;
        var isSent = await _registration.TryInvokeAsync("invoke", DomJsonContext.Default.Boolean, createsState: false, _session.RuntimeKey, _registration.Token, _registration.Generation, "resend", _revision);

        if (!isSent)
        {
            _isReplacementRequested = false;

            // A request the browser hadn't answered as its connection went is made again over the next.
            if (connection.IsCancellationRequested && !IsDisposed && _registration.IsActive)
            {
                await RequestReplacementAsync();
                return;
            }

            // A whole text that could not be asked for may be the reader's as it stands, so it is lost rather than refused.
            if (_needsReplacement)
            {
                MarkFaulted(isRefused: false);
            }
        }
    }

    // One pass at a time applies what has arrived in revision order, none while a write of .NET's own is under way or waiting, and a pass asks
    // for a replacement once at most, so a field that can't be reached is asked again by the next arrival or reconnection rather than in a loop.
    private async Task ApplyAsync()
    {
        if (_isApplying || _isWriting || _pendingText is not null)
        {
            return;
        }

        _isApplying = true;

        try
        {
            var hasRequested = false;

            while (!IsDisposed && !_isWriting && _pendingText is null)
            {
                // A replacement refused is asked for again by the next arrival rather than in this pass.
                if (_replacement is { } replacement)
                {
                    _replacement = null;
                    hasRequested = true;
                    await ReplaceAsync(replacement);
                }
                else if (_needsReplacement)
                {
                    if (hasRequested || _isReplacementRequested)
                    {
                        break;
                    }

                    hasRequested = true;
                    await RequestReplacementAsync();
                }
                else if (_arrivals.TryGetValue(_revision + 1, out var edit))
                {
                    _arrivals.Remove(edit.Revision);
                    await ApplyEditAsync(edit);
                }
                else
                {
                    break;
                }
            }
        }
        finally
        {
            _isApplying = false;
        }

        await ReportFaultAsync();
        SignalChange();
    }

    // The handler hears as the text starts or stops being unable to follow the field, or its whole text goes from refused to lost or back,
    // the text being the last it held.
    private async Task ReportFaultAsync()
    {
        if ((IsFaulted != _isFaultReported || IsRefused != _isRefusalReported) && !IsDisposed)
        {
            await NotifyAsync(isCommit: false);
        }
    }

    private void SignalChange()
    {
        var changeSignal = _changeSignal;
        _changeSignal = null;
        changeSignal?.TrySetResult();
    }

    private async Task ApplyEditAsync(Arrival edit)
    {
        string? insertedText;

        try
        {
            insertedText = await edit.Transfer.ReadTextAsync(AcceptedLength) ?? string.Empty;
        }
        catch (JSTransferException ex)
        {
            DomLog.EditLost(_session.Logger, ex, _registration.Token, edit.Revision, _session.RuntimeId);
            insertedText = null;
        }

        // A write of .NET's own that landed while the edit was read took its place.
        if (edit.Revision <= _revision)
        {
            return;
        }

        if (insertedText is null)
        {
            MarkLost(edit);
            return;
        }

        if (edit.StartIndex < 0 || edit.RemovedLength < 0 || edit.StartIndex > _text.Length || edit.RemovedLength > _text.Length - edit.StartIndex)
        {
            DomLog.EditMisplaced(_session.Logger, _registration.Token, edit.Revision, _session.RuntimeId);
            MarkLost(edit);
            return;
        }

        // The field's maximum length holds here as the browser holds it, so an edit may shorten a longer text of .NET's own but lengthen none past it,
        // and a field with none holds no more than its whole text can carry.
        var editedLength = (long)_text.Length - edit.RemovedLength + insertedText.Length;

        if (editedLength > (_options.MaxLength ?? _session.TransferOptions.MaximumLength) && editedLength > _text.Length)
        {
            DomLog.EditTooLong(_session.Logger, _registration.Token, edit.Revision, _session.RuntimeId);
            MarkLost(edit);
            return;
        }

        // An edit replacing the whole text, as a paste into an empty field does, leaves the text it inserted, and one that removes and inserts
        // nothing, as a commit of what the field already sent does, leaves the very string the component holds, which a render then compares
        // with its own at once rather than character by character.
        var previousLength = _text.Length;

        if (edit.RemovedLength == _text.Length)
        {
            _text = insertedText;
        }
        else if (edit.RemovedLength > 0 || insertedText.Length > 0)
        {
            _text = string.Concat(_text.AsSpan(0, edit.StartIndex), insertedText, _text.AsSpan(edit.StartIndex + edit.RemovedLength));
        }

        // The selection after the edit stands in the text it leaves, and the one its first input began at in the text before it.
        var selection = TakeSelection(edit.Selection, _text.Length, edit.Revision);
        var previousSelection = TakeSelection(edit.PreviousSelection, previousLength, edit.Revision);

        _revision = edit.Revision;
        await NotifyAsync(edit.IsCommit, selection, previousSelection);
    }

    // A selection starting before its text, ending before it starts or ending past its text is refused, and the edit stands without it;
    // each character a source counts takes at least one in the text, so none ends past it.
    private TextRange? TakeSelection(TextRange? selection, int textLength, int revision)
    {
        if (selection is not null && (selection.Start < 0 || selection.End < selection.Start || selection.End > textLength))
        {
            DomLog.SelectionMisplaced(_session.Logger, _registration.Token, revision, _session.RuntimeId);
            return null;
        }

        return selection;
    }

    private async Task ReplaceAsync(Arrival replacement)
    {
        _isReplacementRequested = false;

        if (replacement.Revision < _revision)
        {
            await replacement.Transfer.DiscardAsync();
            return;
        }

        string? text;
        var isRefused = false;

        try
        {
            text = await replacement.Transfer.ReadTextAsync(ReplacementLength) ?? string.Empty;
        }
        catch (JSTransferException ex)
        {
            DomLog.EditLost(_session.Logger, ex, _registration.Token, replacement.Revision, _session.RuntimeId);
            text = null;
            isRefused = ex.IsRefused;
        }

        // A field's whole text is no longer than its maximum length allows, or than a longer text of .NET's own the reader shortens.
        if (text is not null && _options.MaxLength is { } maxLength && text.Length > Math.Max(maxLength, _text.Length))
        {
            DomLog.ReplacementTooLong(_session.Logger, _registration.Token, replacement.Revision, _session.RuntimeId);
            text = null;
            isRefused = true;
        }

        // A text lost at a revision .NET holds, as a write of its own that landed while the text was read leaves it, needs no replacing.
        if (text is null)
        {
            _needsReplacement |= replacement.Revision > _revision;

            if (_needsReplacement)
            {
                MarkFaulted(isRefused);
            }

            return;
        }

        // A write of .NET's own that landed while the text was read took its place.
        if (replacement.Revision < _revision)
        {
            return;
        }

        _needsReplacement = false;
        _isFaulted = false;
        await AdoptAsync(text, replacement.Revision);

        var isCommit = _hasLostCommit;
        _hasLostCommit = false;
        await NotifyAsync(isCommit);
    }

    // The text stands at the revision given, and every edit it supersedes is dropped, a commit among them carried by what replaced it.
    private async Task AdoptAsync(string text, int revision)
    {
        _text = text;
        _revision = Math.Max(_revision, revision);

        while (_arrivals.Count > 0 && _arrivals.Keys[0] <= _revision)
        {
            var supersededArrival = _arrivals.Values[0];
            _arrivals.RemoveAt(0);
            _hasLostCommit |= supersededArrival.IsCommit;
            await supersededArrival.Transfer.DiscardAsync();
        }
    }

    private static EditsDescription DescribeEdits(TextEditOptions options)
        => new()
        {
            SendsOnInput = options.SendsOnInput,
            Count = options.CountOutputId is { } output ? new CountDescription { Output = output, MaxLength = options.MaxLength } : null,
        };

    private void MarkLost(Arrival edit)
    {
        _needsReplacement = true;
        _hasLostCommit |= edit.IsCommit;
    }

    private void MarkFaulted(bool isRefused)
    {
        _isFaulted = true;
        _isRefused = isRefused;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure is the owner's, logged under it, and leaves later edits to be applied.")]
    private async Task NotifyAsync(bool isCommit, TextRange? selection = null, TextRange? previousSelection = null)
    {
        try
        {
            _isFaultReported = IsFaulted;
            _isRefusalReported = IsRefused;
            await _handler(new TextChange { Text = _text, IsCommit = isCommit, Selection = selection, PreviousSelection = previousSelection, IsFaulted = _isFaultReported, IsRefused = _isRefusalReported });
        }
        catch (Exception ex)
        {
            DomLog.HandlerFailed(_session.Logger, ex, EditCapability.Name, _registration.Token, _registration.Generation, _session.RuntimeId);
        }
    }

    private async Task DiscardAsync()
    {
        List<Arrival> arrivals = [.. _arrivals.Values];
        _arrivals.Clear();

        if (_replacement is { } replacement)
        {
            arrivals.Add(replacement);
            _replacement = null;
        }

        foreach (var arrival in arrivals)
        {
            await arrival.Transfer.DiscardAsync();
        }
    }

    /// <summary>What arrived from the field: an edit at its revision, with the selections the field held after it and as its first input began, or the field's whole text at the revision it stands at.</summary>
    private sealed record Arrival(int Revision, JSTransfer Transfer, int StartIndex = 0, int RemovedLength = 0, bool IsCommit = false, bool IsReplacement = false, TextRange? Selection = null, TextRange? PreviousSelection = null)
    {
        public Arrival(int revision, JSTransfer text)
            : this(revision, text, IsReplacement: true)
        {
        }
    }

    /// <summary>The edits as the browser reads them: whether the field sends each as it is typed, the count it shows, and the text .NET holds with its revision.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record EditsDescription
    {
        public required bool SendsOnInput { get; init; }

        public CountDescription? Count { get; init; }

        public string Text { get; init; } = string.Empty;

        public int Revision { get; init; }
    }

    /// <summary>The count as the browser reads it: the element whose text shows it, and the most the field accepts.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record CountDescription
    {
        public required string Output { get; init; }

        public required int? MaxLength { get; init; }
    }
}
