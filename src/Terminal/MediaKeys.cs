using System.Runtime.InteropServices;

namespace Juke;

// Play, next, previous and stop on the keyboard, also while another window is in front. 0 play, 1 next, 2 back, 3 stop.
public sealed class MediaKeys : IDisposable
{
    static readonly int[] Keys = [0xb3, 0xb0, 0xb1, 0xb2];
    readonly uint thread;
    readonly Thread worker;

    public MediaKeys(Action<int> pressed)
    {
        using var ready = new ManualResetEventSlim();
        uint id = 0;
        worker = new Thread(() =>
        {
            id = GetCurrentThreadId();
            // Another player may hold a key already. Then it keeps it.
            for (var i = 0; i < Keys.Length; i++) RegisterHotKey(0, i, 0x4000, Keys[i]);
            ready.Set();
            while (GetMessageW(out var message, 0, 0, 0) > 0) if (message.Kind == 0x312) pressed((int)message.What);
            for (var i = 0; i < Keys.Length; i++) UnregisterHotKey(0, i);
        }, 128 * 1024) { IsBackground = true, Name = "media keys" };
        worker.Start();
        ready.Wait();
        thread = id;
    }

    // The keys are free again when this comes back.
    public void Dispose()
    {
        PostThreadMessageW(thread, 0x12, 0, 0);
        worker.Join(500);
    }

    struct Message { public nint Window; public uint Kind; public nint What, More; public uint Time; public int X, Y; }
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint window, int id, int modifiers, int key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")] static extern int GetMessageW(out Message message, nint window, uint first, uint last);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint thread, uint message, nint what, nint more);
}
