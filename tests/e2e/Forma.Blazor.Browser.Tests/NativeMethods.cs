namespace Forma.Blazor.Browser.Tests;

using System.Runtime.InteropServices;

/// <summary>The Win32 calls the checks make on an application's native windows and on the processes a browser runs.</summary>
internal static partial class NativeMethods
{
    /// <summary>The next top-level native window after <paramref name="after"/> whose class and title match.</summary>
    /// <param name="parent">The parent, zero for the desktop's top-level native windows.</param>
    /// <param name="after">The native window the search continues after, zero to start from the first.</param>
    /// <param name="className">The class, any where none is named.</param>
    /// <param name="title">The title, any where none is named.</param>
    /// <returns>The native window's handle, zero once none is left.</returns>
    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint FindWindowEx(nint parent, nint after, string? className, string? title);

    /// <summary>The thread that created the native window, and the process it belongs to.</summary>
    /// <param name="window">The native window's handle.</param>
    /// <param name="processId">The process the native window belongs to.</param>
    /// <returns>The thread's identifier.</returns>
    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    /// <summary>Whether the native window shows.</summary>
    /// <param name="window">The native window's handle.</param>
    /// <returns>Whether it shows.</returns>
    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindowVisible(nint window);

    /// <summary>Whether the native window keeps its text as Unicode, rather than in the system's ANSI code page.</summary>
    /// <param name="window">The native window's handle.</param>
    /// <returns>Whether it keeps Unicode.</returns>
    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindowUnicode(nint window);

    /// <summary>The system's ANSI code page.</summary>
    /// <returns>The code page's identifier.</returns>
    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint GetACP();

    /// <summary>The native window's title, copied into <paramref name="title"/>.</summary>
    /// <param name="window">The native window's handle.</param>
    /// <param name="title">The buffer the title is copied into.</param>
    /// <param name="length">The buffer's length, its terminating null included.</param>
    /// <returns>How many characters were copied.</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static unsafe partial int GetWindowText(nint window, char* title, int length);

    /// <summary>Has Windows call <paramref name="procedure"/>, on the calling thread as its messages are dispatched, for each event from <paramref name="eventMin"/> to <paramref name="eventMax"/> the process <paramref name="processId"/> names raises.</summary>
    /// <param name="eventMin">The first event reported.</param>
    /// <param name="eventMax">The last event reported.</param>
    /// <param name="module">The module holding the procedure, zero for one called out of the process raising the event.</param>
    /// <param name="procedure">The procedure, a <see cref="WinEventProcedure"/>'s pointer.</param>
    /// <param name="processId">The process whose events are reported.</param>
    /// <param name="threadId">The thread whose events are reported, zero for every thread of the process.</param>
    /// <param name="flags">How the procedure is called, zero for out of the process raising the event.</param>
    /// <returns>The hook, zero where it couldn't be set.</returns>
    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint SetWinEventHook(uint eventMin, uint eventMax, nint module, nint procedure, uint processId, uint threadId, uint flags);

    /// <summary>Stops the events <paramref name="hook"/> reports, called on the thread that set it.</summary>
    /// <param name="hook">The hook.</param>
    /// <returns>Whether it stopped.</returns>
    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWinEvent(nint hook);

    /// <summary>Takes the calling thread's next message, waiting for one.</summary>
    /// <param name="message">The message taken.</param>
    /// <param name="window">The window whose messages are taken, zero for every one of the thread's.</param>
    /// <param name="filterMin">The first message taken, zero for every one.</param>
    /// <param name="filterMax">The last message taken, zero for every one.</param>
    /// <returns>Zero once the message taken asks the thread to quit, a negative value on an error, and a positive one otherwise.</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int GetMessage(out NativeMessage message, nint window, uint filterMin, uint filterMax);

    /// <summary>Looks at the calling thread's messages, which gives a thread that has none yet a queue for them.</summary>
    /// <param name="message">The message looked at.</param>
    /// <param name="window">The window whose messages are looked at, zero for every one of the thread's.</param>
    /// <param name="filterMin">The first message looked at, zero for every one.</param>
    /// <param name="filterMax">The last message looked at, zero for every one.</param>
    /// <param name="removal">Whether the message looked at is taken, zero for not.</param>
    /// <returns>Whether a message was there.</returns>
    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PeekMessage(out NativeMessage message, nint window, uint filterMin, uint filterMax, uint removal);

    /// <summary>Dispatches <paramref name="message"/> to its window's procedure, or an event's to its hook's.</summary>
    /// <param name="message">The message.</param>
    /// <returns>What the procedure returned.</returns>
    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint DispatchMessage(in NativeMessage message);

    /// <summary>Posts <paramref name="message"/> to the queue of the thread <paramref name="threadId"/> names.</summary>
    /// <param name="threadId">The thread.</param>
    /// <param name="message">The message.</param>
    /// <param name="wParam">The message's first parameter.</param>
    /// <param name="lParam">The message's second parameter.</param>
    /// <returns>Whether the message was posted.</returns>
    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostThreadMessage(uint threadId, uint message, nint wParam, nint lParam);

    /// <summary>The calling thread's identifier.</summary>
    /// <returns>The identifier.</returns>
    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint GetCurrentThreadId();

    /// <summary>What Windows calls for each event a hook reports.</summary>
    /// <param name="hook">The hook.</param>
    /// <param name="eventType">The event.</param>
    /// <param name="window">The window the event concerns.</param>
    /// <param name="objectId">The object the event concerns, zero for the window itself.</param>
    /// <param name="childId">The child the event concerns, zero for the object itself.</param>
    /// <param name="eventThread">The thread that raised the event.</param>
    /// <param name="eventTime">When the event was raised.</param>
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void WinEventProcedure(nint hook, uint eventType, nint window, int objectId, int childId, uint eventThread, uint eventTime);

    /// <summary>A message a thread takes from its queue.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeMessage
    {
        /// <summary>The window the message is for.</summary>
        public nint Window;

        /// <summary>The message.</summary>
        public uint Message;

        /// <summary>Its first parameter.</summary>
        public nint WParam;

        /// <summary>Its second parameter.</summary>
        public nint LParam;

        /// <summary>When it was posted.</summary>
        public uint Time;

        /// <summary>Where the pointer stood across, as it was posted.</summary>
        public int PointerX;

        /// <summary>Where the pointer stood down, as it was posted.</summary>
        public int PointerY;

        /// <summary>What Windows keeps beside it.</summary>
        public uint Private;
    }

    /// <summary>Posts <paramref name="message"/> to the native window's queue.</summary>
    /// <param name="window">The native window's handle.</param>
    /// <param name="message">The message.</param>
    /// <param name="wParam">The message's first parameter.</param>
    /// <param name="lParam">The message's second parameter.</param>
    /// <returns>Whether the message was posted.</returns>
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    /// <summary>The basic information Windows keeps on a process, its parent's identifier among it.</summary>
    /// <param name="process">The process's handle.</param>
    /// <param name="informationClass">What is read, <c>0</c> for the basic information.</param>
    /// <param name="information">The information read.</param>
    /// <param name="length">The information's size, in bytes.</param>
    /// <param name="returnLength">How many bytes were read.</param>
    /// <returns>Zero where the information was read, an NTSTATUS failure otherwise.</returns>
    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int NtQueryInformationProcess(nint process, int informationClass, out ProcessBasicInformation information, int length, out int returnLength);

    /// <summary>A process's basic information.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ProcessBasicInformation
    {
        /// <summary>Its exit status.</summary>
        public nint ExitStatus;

        /// <summary>Where its environment block stands.</summary>
        public nint PebBaseAddress;

        /// <summary>The processors it runs on.</summary>
        public nint AffinityMask;

        /// <summary>Its base priority.</summary>
        public nint BasePriority;

        /// <summary>Its identifier.</summary>
        public nint UniqueProcessId;

        /// <summary>The identifier of the process that started it.</summary>
        public nint InheritedFromUniqueProcessId;
    }
}
