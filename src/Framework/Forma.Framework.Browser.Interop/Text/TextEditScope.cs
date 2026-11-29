namespace Forma.Framework.Browser.Interop.Text;

using System.Collections.Concurrent;

/// <summary>The text an action reads together, as a form's fields hold it, which it settles before it reads it.</summary>
/// <remarks>
/// A field that settles while another still waits joins the settle under way, which it reaches through the call's own flow, so the reader
/// editing it meanwhile fails the whole settle, as it would a field still waiting.
/// </remarks>
public sealed class TextEditScope
{
    private static readonly AsyncLocal<ConcurrentQueue<Func<bool>>?> SettledFields = new();

    private readonly List<Func<Task<bool>>> _settles = [];

    /// <summary>Takes into the scope the text <paramref name="settleAsync"/> settles, answering whether it holds every edit made before the call.</summary>
    public void Add(Func<Task<bool>> settleAsync)
    {
        ArgumentNullException.ThrowIfNull(settleAsync);

        _settles.Add(settleAsync);
    }

    /// <summary>Takes the text <paramref name="settleAsync"/> settles out of the scope.</summary>
    public void Remove(Func<Task<bool>> settleAsync)
        => _settles.Remove(settleAsync);

    /// <summary>Waits until the text of each participant holds every edit made in it before the call, and none made after.</summary>
    /// <returns>Whether every participant's text holds them, which one whose text can't follow its edits, or that the reader edited meanwhile, keeps from being so.</returns>
    public async Task<bool> SettleAsync()
    {
        ConcurrentQueue<Func<bool>> settledFields = [];
        SettledFields.Value = settledFields;

        var results = await Task.WhenAll(_settles.ToList().Select(settleAsync => settleAsync()));

        return results.All(isSettled => isSettled) && settledFields.All(isUnedited => isUnedited());
    }

    /// <summary>Takes into the scope's settle under way, where the call is part of one, a field that settled, whose text the action reads while <paramref name="isUnedited"/> answers true.</summary>
    internal static void JoinSettle(Func<bool> isUnedited)
        => SettledFields.Value?.Enqueue(isUnedited);
}
