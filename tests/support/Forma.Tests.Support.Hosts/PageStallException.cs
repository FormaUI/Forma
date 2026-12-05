namespace Forma.Tests.Hosts;

/// <summary>A wait on a page that ended because the page stopped: nothing it does moved for the stall window, or its main thread didn't answer.</summary>
public sealed class PageStallException : TimeoutException
{
    /// <summary>Creates the exception.</summary>
    public PageStallException()
    {
    }

    /// <summary>Creates the exception, saying what the wait was for and how the page stopped.</summary>
    /// <param name="message">What the wait was for and how the page stopped.</param>
    public PageStallException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception, saying what the wait was for and how the page stopped, from the timeout that ended it.</summary>
    /// <param name="message">What the wait was for and how the page stopped.</param>
    /// <param name="innerException">The timeout that ended the wait.</param>
    public PageStallException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
