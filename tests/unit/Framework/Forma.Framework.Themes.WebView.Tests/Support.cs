namespace Forma.Framework.Themes.WebView.Tests;

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

using Forma.Framework.Localization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

/// <summary>An application registering Forma's theme, Harbor and Paper, a theme with a light scheme alone, beside the theme's WebView half, with the store a check gives it, written on the scheduler the check gives it.</summary>
internal sealed class ThemeApplication : IDisposable
{
    private readonly ServiceProvider _provider;

    public ThemeApplication(FakeThemeStore? store = null, TaskScheduler? writeScheduler = null)
    {
        var services = new ServiceCollection().AddLogging();

        // Registered first, so the theme's WebView half keeps it.
        if (writeScheduler is not null)
        {
            services.AddSingleton(provider => new ApplicationThemeCoordinator(
                provider.GetRequiredService<IThemeState>(),
                provider.GetRequiredService<ThemeRegistry>(),
                provider.GetRequiredService<ILogger<ApplicationThemeCoordinator>>(),
                writeScheduler,
                provider.GetService<IThemePreferenceStore>()));
        }

        services.AddFormaThemeWebViewIntegration();
        services.AddFormaThemes(themes =>
        {
            themes.Add(Define("forma", ColorSchemes.Light | ColorSchemes.Dark));
            themes.Add(Define("harbor", ColorSchemes.Light | ColorSchemes.Dark));
            themes.Add(Define("paper", ColorSchemes.Light));
        });

        if (store is not null)
        {
            services.TryAddSingleton<IThemePreferenceStore>(store);
        }

        _provider = services.BuildServiceProvider();
    }

    public IThemeState State
        => _provider.GetRequiredService<IThemeState>();

    public IThemeSwitch Switch
        => _provider.GetRequiredService<IThemeSwitch>();

    public static ThemeDefinition Define(string name, ColorSchemes schemes)
        => new(name, LocalizableText.For<ThemeApplication>(name), schemes, $"css/{name}.css");

    /// <summary>Opens a web view, attaching its documents as its platform does before its first navigation.</summary>
    /// <remarks>The web view attaches on no synchronization context, as a web view with no UI thread of its own, so it follows each choice on the thread that accepts it, as the switch is accepted.</remarks>
    public FakeWebViewDocuments OpenWebView(bool hasDocumentStartScripts = true, bool failsFirstAdd = false)
    {
        var documents = new FakeWebViewDocuments(hasDocumentStartScripts, failsFirstAdd);
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);

        try
        {
            _provider.GetRequiredService<WebViewThemes>().Attach(documents);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }

        return documents;
    }

    public void Dispose()
        => _provider.Dispose();
}

/// <summary>A web view's documents: the document-start scripts it holds, and the scripts run in the document it shows, each read as the choice it draws.</summary>
internal sealed partial class FakeWebViewDocuments(bool hasDocumentStartScripts, bool failsFirstAdd = false) : IWebViewDocuments
{
    private readonly List<string> _scripts = [];
    private bool _failsNextAdd = failsFirstAdd;

    public bool HasDocumentStartScripts
        => hasDocumentStartScripts;

    /// <summary>Whether the web view is gone, which fails every call into it.</summary>
    public bool IsGone { get; set; }

    public int Calls { get; private set; }

    /// <summary>The choices the document-start scripts the web view holds draw, in the order they were added.</summary>
    public IReadOnlyList<string> DocumentStartChoices
        => [.. _scripts.Select(ReadChoice)];

    /// <summary>The choices the scripts run in the open document drew, in the order they ran.</summary>
    public List<string> OpenDocumentChoices { get; } = [];

    public static string ReadChoice(string script)
    {
        var match = ChoicePattern().Match(script);

        return $"{match.Groups["theme"].Value}/{match.Groups["scheme"].Value}";
    }

    public Task<IDisposable> AddDocumentStartScriptAsync(string script)
    {
        Calls++;

        if (IsGone)
        {
            throw new InvalidOperationException("The web view is gone.");
        }

        if (_failsNextAdd)
        {
            _failsNextAdd = false;

            return Task.FromException<IDisposable>(new InvalidOperationException("The web view refused the script."));
        }

        _scripts.Add(script);

        return Task.FromResult<IDisposable>(new Removal(() => _scripts.Remove(script)));
    }

    public Task RunAsync(string script)
    {
        Calls++;

        if (IsGone)
        {
            throw new InvalidOperationException("The web view is gone.");
        }

        OpenDocumentChoices.Add(ReadChoice(script));

        return Task.CompletedTask;
    }

    [GeneratedRegex("'data-forma-theme', '(?<theme>[^']*)'.*'data-forma-scheme', '(?<scheme>[^']*)'")]
    private static partial Regex ChoicePattern();

    private sealed class Removal(Action remove) : IDisposable
    {
        public void Dispose()
            => remove();
    }
}

/// <summary>An application's store: it answers a read at once or holds it until the check answers, and keeps each write, holding writes while <see cref="HoldsWrites"/> is set or failing them while <see cref="FailsToWrite"/> is.</summary>
internal sealed class FakeThemeStore : IThemePreferenceStore
{
    private readonly List<TaskCompletionSource> _heldWrites = [];
    private readonly Lock _lock = new();

    public ThemePreference? Preference { get; set; }

    public TaskCompletionSource<ThemePreference?>? HeldRead { get; init; }

    public bool FailsToRead { get; init; }

    public bool FailsToWrite { get; set; }

    public bool HoldsWrites { get; set; }

    public List<ThemePreference> Writes { get; } = [];

    public ValueTask<ThemePreference?> ReadAsync(CancellationToken cancellationToken)
    {
        if (FailsToRead)
        {
            throw new InvalidOperationException("The store is down.");
        }

        return HeldRead is { } held ? new ValueTask<ThemePreference?>(held.Task) : ValueTask.FromResult(Preference);
    }

    public async ValueTask WriteAsync(ThemePreference preference, CancellationToken cancellationToken)
    {
        TaskCompletionSource? held = null;

        lock (_lock)
        {
            Writes.Add(preference);

            if (HoldsWrites)
            {
                held = new TaskCompletionSource();
                _heldWrites.Add(held);
            }
        }

        if (held is not null)
        {
            await held.Task.ConfigureAwait(false);
        }

        if (FailsToWrite)
        {
            throw new InvalidOperationException("The store is down.");
        }

        Preference = preference;
    }

    /// <summary>Lets every held write complete, running what awaits each before it returns where it is called on a thread with no synchronization context.</summary>
    public void ReleaseWrites()
    {
        lock (_lock)
        {
            HoldsWrites = false;
            _heldWrites.ForEach(write => write.TrySetResult());
            _heldWrites.Clear();
        }
    }
}

/// <summary>A scheduler holding each task started on it until the check runs it, on the check's own thread, in the order they were started.</summary>
internal sealed class QueuedTaskScheduler : TaskScheduler
{
    private readonly ConcurrentQueue<Task> _tasks = [];

    /// <summary>Runs every task waiting, and every task one of them starts on the scheduler, until none waits.</summary>
    public void RunPending()
    {
        while (_tasks.TryDequeue(out var task))
        {
            TryExecuteTask(task);
        }
    }

    /// <inheritdoc />
    protected override IEnumerable<Task> GetScheduledTasks()
        => [.. _tasks];

    /// <inheritdoc />
    protected override void QueueTask(Task task)
        => _tasks.Enqueue(task);

    /// <inheritdoc />
    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        => false;
}
