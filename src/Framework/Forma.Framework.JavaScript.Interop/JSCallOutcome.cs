namespace Forma.Framework.JavaScript.Interop;

/// <summary>How a call that reports its failure rather than throwing it went.</summary>
internal enum JSCallOutcome
{
    /// <summary>The call ran and answered.</summary>
    Ran,

    /// <summary>The call didn't run: its module wouldn't import, the script threw, the runtime canceled it, or what it needed was released.</summary>
    Failed,

    /// <summary>A dropped connection cut the call short, leaving unknown whether the browser ran it.</summary>
    CutShort,

    /// <summary>The circuit is gone, so no call reaches the browser again.</summary>
    Disconnected,
}
