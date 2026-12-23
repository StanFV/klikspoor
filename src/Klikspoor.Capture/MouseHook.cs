using System.ComponentModel;
using System.Runtime.InteropServices;
using Klikspoor.Core.Model;
using static Klikspoor.Capture.NativeMethods;

namespace Klikspoor.Capture;

/// <summary>
/// Global mouse hook on its own thread, so a busy interface never delays the pointer.
/// The handler runs inside the hook and must return at once.
/// </summary>
public sealed class MouseHook : IDisposable
{
    private readonly Action<MouseClick> handler;
    private readonly HookProc callback; // Kept in a field so the garbage collector leaves it alone.
    private readonly Thread thread;
    private readonly TaskCompletionSource<uint> started = new();
    private bool disposed;

    public MouseHook(Action<MouseClick> handler)
    {
        this.handler = handler;
        callback = OnMouse;
        thread = new Thread(Run) { IsBackground = true, Name = "Klikspoor muishook", Priority = ThreadPriority.Highest };
        thread.Start();
        started.Task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        PostThreadMessage(started.Task.Result, WM_QUIT, 0, 0);
        thread.Join();
    }

    private void Run()
    {
        // Creates the message queue before Dispose can post to it.
        PeekMessage(out _, 0, 0, 0, 0);
        var hook = SetWindowsHookEx(WH_MOUSE_LL, callback, GetModuleHandle(null), 0);
        if (hook == 0)
        {
            started.SetException(new Win32Exception(Marshal.GetLastPInvokeError()));
            return;
        }

        started.SetResult(GetCurrentThreadId());
        while (GetMessage(out _, 0, 0, 0) > 0)
        {
        }

        UnhookWindowsHookEx(hook);
    }

    private nint OnMouse(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            ClickButton? button = (int)message switch
            {
                WM_LBUTTONDOWN => ClickButton.Left,
                WM_RBUTTONDOWN => ClickButton.Right,
                WM_MBUTTONDOWN => ClickButton.Middle,
                _ => null,
            };
            if (button is { } pressed)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(data);
                handler(new MouseClick(new PixelPoint(info.Point.X, info.Point.Y), pressed, info.Time));
            }
        }

        return CallNextHookEx(0, code, message, data);
    }
}
