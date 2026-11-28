namespace Forma.Framework.Themes.Blazor.WebView.Tests;

using System.Text.RegularExpressions;

using Forma.Framework.Localization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>An application registering Forma's theme, Harbor and Paper, a theme with a light scheme alone, beside the theme's WebView half, with the store a check gives it.</summary>
internal sealed class ThemeApplication : IDisposable
{
    private readonly ServiceProvider _provider;

    public ThemeApplication(FakeThemeStore? store = null)
    {
        var services = new ServiceCollection().AddLogging();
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
    public FakeWebViewDocuments OpenWebView(bool hasDocumentStartScripts = true)
    {
        var documents = new FakeWebViewDocuments(hasDocumentStartScripts);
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
internal sealed partial class FakeWebViewDocuments(bool hasDocumentStartScripts) : IWebViewDocuments
{
    private readonly List<string> _scripts = [];
    private readonly TaskCompletionSource _ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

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

    /// <summary>Completes once a script has run in the open document, the web view having followed a choice.</summary>
    public Task Ran
        => _ran.Task;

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
        _ran.TrySetResult();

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
    private readonly List<(int Count, TaskCompletionSource Received)> _waiters = [];
    private readonly Lock _lock = new();

    public ThemePreference? Preference { get; set; }

    public TaskCompletionSource<ThemePreference?>? HeldRead { get; init; }

    public bool FailsToRead { get; init; }

    public bool FailsToWrite { get; set; }

    public bool HoldsWrites { get; set; }

    public List<ThemePreference> Writes { get; } = [];

    /// <summary>Completes as the store receives its <paramref name="count"/>th write.</summary>
    public TaskCompletionSource WriteReceived(int count)
    {
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_lock)
        {
            _waiters.Add((count, received));
            Signal();
        }

        return received;
    }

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
                held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _heldWrites.Add(held);
            }

            Signal();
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

    /// <summary>Lets every held write complete.</summary>
    public void ReleaseWrites()
    {
        lock (_lock)
        {
            HoldsWrites = false;
            _heldWrites.ForEach(write => write.TrySetResult());
            _heldWrites.Clear();
        }
    }

    private void Signal()
    {
        foreach (var waiter in _waiters.Where(waiter => Writes.Count >= waiter.Count).ToArray())
        {
            waiter.Received.TrySetResult();
            _waiters.Remove(waiter);
        }
    }
}
