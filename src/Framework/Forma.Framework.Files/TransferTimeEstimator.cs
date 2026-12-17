namespace Forma.Framework.Files;

/// <summary>Projects how long a transfer's remainder needs from what it has moved so far.</summary>
internal static class TransferTimeEstimator
{
    /// <summary>The time the remaining bytes need at the observed rate, where a <see cref="TimeSpan"/> holds it.</summary>
    internal static TimeSpan? EstimateRemainingTime(long bytesTransferred, long totalBytes, TimeSpan elapsedTime)
    {
        var rate = elapsedTime.TotalSeconds > 0 ? bytesTransferred / elapsedTime.TotalSeconds : 0;
        var remainingBytes = totalBytes - bytesTransferred;

        if (rate <= 0 || remainingBytes <= 0)
        {
            return null;
        }

        var remainingSeconds = remainingBytes / rate;

        return remainingSeconds < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(remainingSeconds) : null;
    }
}
