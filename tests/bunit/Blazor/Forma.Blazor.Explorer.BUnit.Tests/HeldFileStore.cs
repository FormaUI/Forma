namespace Forma.Blazor.Explorer.BUnit.Tests;

using Forma.Framework.Resources;

/// <summary>A file store that holds each save until a test lets the named file through, recording the files it saved.</summary>
public sealed class HeldFileStore : IFileStore
{
    private readonly Dictionary<string, TaskCompletionSource> _holds = [];
    private readonly List<string> _saved = [];

    /// <summary>The names of the files the store saved, in the order it saved them.</summary>
    public IReadOnlyList<string> Saved
        => _saved;

    /// <summary>Lets the save of the file named <paramref name="name"/> through, whether it has started or not.</summary>
    public void Release(string name)
        => GetHold(name).TrySetResult();

    /// <inheritdoc />
    public ValueTask<bool> DeleteAsync(ResourceInfo resource, CancellationToken cancellationToken)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public ValueTask<FileSaveResult> SaveAsync(FileContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        return new(GetHold(content.Name).Task.ContinueWith(
            _ =>
            {
                _saved.Add(content.Name);

                return FileSaveResult.Saved(new ResourceInfo($"/stored/{content.Name}") { Size = content.Size });
            },
            cancellationToken,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default));
    }

    private TaskCompletionSource GetHold(string name)
    {
        if (!_holds.TryGetValue(name, out var hold))
        {
            hold = new TaskCompletionSource();
            _holds[name] = hold;
        }

        return hold;
    }
}
