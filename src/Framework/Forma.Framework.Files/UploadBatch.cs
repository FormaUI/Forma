namespace Forma.Framework.Files;

using Forma.Framework.Resources;

/// <summary>The files of one upload run as a whole: its clock, its aggregates, and each file's place in it.</summary>
/// <param name="clock">The clock the run and each of its files are measured on.</param>
public sealed class UploadBatch(TimeProvider clock)
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly List<UploadFile> _files = [];
    private long _startTimestamp;
    private TimeSpan? _duration;

    /// <summary>The files in the batch, in the order they upload.</summary>
    public IReadOnlyList<UploadFile> Files
        => _files;

    /// <summary>How many files the batch holds.</summary>
    public int Count
        => _files.Count;

    /// <summary>The file at the given position.</summary>
    public UploadFile this[int index]
        => _files[index];

    /// <summary>Whether any file still waits its turn.</summary>
    public bool HasPending
        => _files.Exists(file => file.State == UploadState.Pending);

    /// <summary>How many files have started.</summary>
    public int StartedCount
        => _files.Count(file => file.State > UploadState.Pending);

    /// <summary>How many files reached the store.</summary>
    public int CompletedCount
        => _files.Count(file => file.State == UploadState.Completed);

    /// <summary>How many bytes the whole batch holds.</summary>
    public long TotalBytes
        => Sum(static file => file.TotalBytes);

    /// <summary>How many of the batch's bytes have reached the store.</summary>
    public long BytesTransferred
        => Sum(static file => file.BytesTransferred);

    /// <summary>How long the run has been going, or ran in total.</summary>
    public TimeSpan Elapsed
        => _duration ?? (_startTimestamp == 0 ? TimeSpan.Zero : _clock.GetElapsedTime(_startTimestamp));

    /// <summary>How fast the batch's bytes are moving, in bytes per second.</summary>
    public double BytesPerSecond
        => Elapsed.TotalSeconds > 0 ? BytesTransferred / Elapsed.TotalSeconds : 0;

    /// <summary>How long the rest of the batch needs at the current rate.</summary>
    public TimeSpan? EstimatedTimeRemaining
        => TransferTimeEstimator.EstimateRemainingTime(BytesTransferred, TotalBytes, Elapsed);

    // A sum past what a long holds is the largest a long holds.
    private long Sum(Func<UploadFile, long> selector)
    {
        var total = 0L;
        foreach (var file in _files)
        {
            var bytes = selector(file);
            total = bytes > long.MaxValue - total ? long.MaxValue : total + bytes;
        }

        return total;
    }

    /// <summary>Empties the batch and resets its clock.</summary>
    public void Clear()
    {
        _files.Clear();
        _startTimestamp = 0;
        _duration = null;
    }

    /// <summary>Adds a file waiting to upload, measured on the batch's clock.</summary>
    public void Add(string name, long size)
        => _files.Add(new UploadFile(name, size) { Clock = _clock });

    /// <summary>Starts the run's clock.</summary>
    public void BeginUpload()
    {
        _startTimestamp = _clock.GetTimestamp();
        _duration = null;
    }

    /// <summary>Stops the run's clock.</summary>
    public void EndUpload()
        => _duration = _startTimestamp == 0 ? TimeSpan.Zero : _clock.GetElapsedTime(_startTimestamp);

    /// <summary>Records how far one file's transfer has come.</summary>
    public void UpdateFileProgress(int index, int percent, long bytesTransferred)
        => _files[index] = _files[index] with { ProgressPercentage = percent, BytesTransferred = bytesTransferred };

    /// <summary>Moves one file to a state.</summary>
    /// <remarks>Entering <see cref="UploadState.Uploading"/> starts the file's clock, and a later state stops it.</remarks>
    public void SetFileState(int index, UploadState state, int? percent = null)
    {
        var file = _files[index];
        var isStarting = state == UploadState.Uploading;

        _files[index] = file with
        {
            State = state,
            ProgressPercentage = percent ?? file.ProgressPercentage,
            StartTimestamp = isStarting ? _clock.GetTimestamp() : file.StartTimestamp,
            Duration = isStarting || file.StartTimestamp == 0 ? null : _clock.GetElapsedTime(file.StartTimestamp)
        };
    }

    /// <summary>Moves one file to <see cref="UploadState.Refused"/>, with the store's refusal of it.</summary>
    public void RefuseFile(int index, FileRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);

        SetFileState(index, UploadState.Refused);
        _files[index] = _files[index] with { Refusal = refusal };
    }

    /// <summary>Moves every file still pending, from the given position on, to a state.</summary>
    public void TransitionPendingFiles(int startIndex, UploadState state)
    {
        for (var index = startIndex; index < _files.Count; index++)
        {
            if (_files[index].State == UploadState.Pending)
            {
                _files[index] = _files[index] with { State = state };
            }
        }
    }
}
