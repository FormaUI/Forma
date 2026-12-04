namespace Forma.Blazor.Browser.Tests;

/// <summary>How a check ends what it opened, however it ends, so nothing it opened runs on into the checks after it.</summary>
public static class CheckLifetime
{
    /// <summary>Runs <paramref name="end"/>, which ends what a check opened, after <paramref name="failure"/> stopped the check, reporting both where ending fails too.</summary>
    /// <param name="end">Ends what the check opened, such as closing its context.</param>
    /// <param name="failure">The failure that stopped the check.</param>
    /// <returns>A task that completes once what the check opened has ended.</returns>
    /// <exception cref="AggregateException">Ending failed too; it holds <paramref name="failure"/> first and the ending's own failure after it.</exception>
    public static async Task EndAfterFailureAsync(Func<Task> end, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(end);
        ArgumentNullException.ThrowIfNull(failure);

        try
        {
            await end().ConfigureAwait(false);
        }
        catch (Exception endFailure)
        {
            throw new AggregateException(failure, endFailure);
        }
    }
}
