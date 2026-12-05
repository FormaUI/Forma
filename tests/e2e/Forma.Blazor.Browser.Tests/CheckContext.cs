namespace Forma.Blazor.Browser.Tests;

using System.Reflection;

/// <summary>The browser context a check acts through, whose closing ends what the check opened as <see cref="CheckLifetime"/> ends it: the context of its own, or, where every web view of an application shares one context, its web view, taking back what it routed and granted.</summary>
public class CheckContext : DispatchProxy
{
    private IBrowserContext _context = default!;
    private Func<Task> _end = default!;

    /// <summary>Creates the context a check acts through over <paramref name="context"/>, which <paramref name="end"/> ends the check in.</summary>
    /// <param name="context">The context the check's page opened in, its own or the one an application's web views share.</param>
    /// <param name="end">Ends what the check opened, as <see cref="CheckLifetime.AddEnd"/> returned it.</param>
    /// <returns>The context the check acts through.</returns>
    public static IBrowserContext Create(IBrowserContext context, Func<Task> end)
    {
        var proxy = Create<IBrowserContext, CheckContext>();
        var check = (CheckContext)(object)proxy;
        check._context = context;
        check._end = end;

        return proxy;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        return targetMethod.Name switch
        {
            nameof(IAsyncDisposable.DisposeAsync) => new ValueTask(_end()),
            nameof(IBrowserContext.CloseAsync) => _end(),
            _ => targetMethod.Invoke(_context, args),
        };
    }
}
