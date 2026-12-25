namespace Forma.Framework.Browser.Interop;

using Forma.Framework.JavaScript.Interop;

using Microsoft.JSInterop;

/// <summary>An owner's receiver of what its registrations report from the browser: the states its observations measure, the edits its text fields make and the searches their suggestions send.</summary>
/// <remarks>What the browser sends is refused rather than thrown on: a report naming no registration or carrying no value is discarded and logged under the owner.</remarks>
public sealed class DomReceiver
{
    private readonly DomSession _session;

    internal DomReceiver(DomSession session)
    {
        _session = session;
    }

    /// <summary>Delivers the state the observation holding <paramref name="token"/> measured under <paramref name="generation"/>.</summary>
    /// <returns>A task that completes as the observation takes the state.</returns>
    [JSInvokable]
    public Task NotifyAsync(string token, int generation, JSTransfer state)
    {
        if (token is null || state is null)
        {
            return RefuseAsync("notify", state);
        }

        return _session.DeliverAsync(token, generation, state);
    }

    /// <summary>Delivers the edit the text field whose edits <paramref name="token"/> holds made at <paramref name="revision"/>: from <paramref name="startIndex"/>, <paramref name="removedLength"/> characters removed and <paramref name="insertedText"/> put in their place, with <paramref name="selection"/>, the selection the field held after it, and <paramref name="previousSelection"/>, the one it held as the edit's first input began, each where it held one.</summary>
    /// <returns>A task that completes as the field's edits take the edit.</returns>
    [JSInvokable]
    public Task EditAsync(string token, int revision, int startIndex, int removedLength, JSTransfer insertedText, bool isCommit, TextRange? selection, TextRange? previousSelection)
    {
        if (token is null || insertedText is null)
        {
            return RefuseAsync("edit", insertedText);
        }

        return _session.TryGetEditTarget(token, out var edits) ? edits.ReceiveEditAsync(revision, startIndex, removedLength, insertedText, isCommit, selection, previousSelection) : insertedText.DiscardAsync().AsTask();
    }

    /// <summary>Delivers the whole text of the field whose edits <paramref name="token"/> holds, at <paramref name="revision"/>, in place of the edits that led to it.</summary>
    /// <returns>A task that completes as the field's edits take the text.</returns>
    [JSInvokable]
    public Task ReplaceAsync(string token, int revision, JSTransfer text)
    {
        if (token is null || text is null)
        {
            return RefuseAsync("replace", text);
        }

        return _session.TryGetEditTarget(token, out var edits) ? edits.ReceiveReplacementAsync(revision, text) : text.DiscardAsync().AsTask();
    }

    /// <summary>Delivers the search the text field whose suggestions <paramref name="token"/> holds sent for <paramref name="session"/> at <paramref name="revision"/>: the <paramref name="trigger"/>, the search <paramref name="text"/> and the <paramref name="fieldLength"/> of the field's text.</summary>
    /// <returns>A task that completes as the field's suggestions have handled the search.</returns>
    [JSInvokable]
    public Task SearchSuggestionsAsync(string token, int session, int revision, string trigger, string text, int fieldLength)
    {
        if (token is null || trigger is null || text is null)
        {
            return RefuseAsync("search", null);
        }

        return _session.TryGetSuggestionTarget(token, out var suggestions) ? suggestions.ReceiveSearchAsync(session, revision, trigger, text, fieldLength) : Task.CompletedTask;
    }

    /// <summary>Delivers the end the reader gave <paramref name="session"/>, dismissing its list or accepting a suggestion, in the text field whose suggestions <paramref name="token"/> holds.</summary>
    /// <returns>A task that completes as the field's suggestions have ended the session.</returns>
    [JSInvokable]
    public Task EndSuggestionsAsync(string token, int session)
    {
        if (token is null)
        {
            return RefuseAsync("end", null);
        }

        return _session.TryGetSuggestionTarget(token, out var suggestions) ? suggestions.ReceiveEndAsync(session) : Task.CompletedTask;
    }

    private Task RefuseAsync(string operation, JSTransfer? transfer)
    {
        DomLog.ReportRefused(_session.Logger, operation, _session.RuntimeId);

        return transfer?.DiscardAsync().AsTask() ?? Task.CompletedTask;
    }
}
