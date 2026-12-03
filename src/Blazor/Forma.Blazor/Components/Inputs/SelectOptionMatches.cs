namespace Forma.Blazor.Components.Inputs;

/// <summary>The options a host found for the text a reader typed, and how many match it in all.</summary>
/// <param name="Options">The options found, in the order the list shows them.</param>
public sealed record SelectOptionMatches<TValue>(IReadOnlyList<SelectOption<TValue>> Options)
{
    /// <summary>The options found, in the order the list shows them.</summary>
    public IReadOnlyList<SelectOption<TValue>> Options { get; } = Options ?? throw new ArgumentNullException(nameof(Options));

    /// <summary>How many options match the text in all.</summary>
    public int? TotalCount
    {
        get;
        init
        {
            if (value is { } totalCount)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(totalCount, nameof(TotalCount));
            }

            field = value;
        }
    }

    /// <summary>Whether more options match the text than the host found.</summary>
    internal bool HasMore
        => TotalCount is { } totalCount && totalCount > Options.Count;
}
