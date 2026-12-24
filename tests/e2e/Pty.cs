using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace JukeCheck;

// A terminal without a window on macOS.
static class Pty
{
    public static (Process App, int File) Start(string program, string argument, int w, int h)
    {
        var file = posix_openpt(2 | 0x20000);
        if (file < 0 || grantpt(file) != 0 || unlockpt(file) != 0) throw new InvalidOperationException("No terminal.");
        var name = Marshal.PtrToStringUTF8(ptsname(file))!;
        // macOS forgets the size until someone has the other end open.
        var other = open(name, 2 | 0x20000);
        Size(file, w, h);
        posix_spawn_file_actions_init(out var actions);
        posix_spawn_file_actions_addopen(ref actions, 0, name, 2, 0);
        posix_spawn_file_actions_adddup2(ref actions, 0, 1);
        posix_spawn_file_actions_adddup2(ref actions, 0, 2);
        posix_spawnattr_init(out var how);
        // A session of its own, and none of the other open files.
        posix_spawnattr_setflags(ref how, 0x0400 | 0x4000);
        var env = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>().Select(e => $"{e.Key}={e.Value}").Append(null).ToArray();
        var error = posix_spawn(out var id, program, ref actions, ref how, [program, argument, null], env);
        close(other);
        if (error != 0) throw new InvalidOperationException($"{program} does not start, error {error}.");
        var app = Process.GetProcessById(id);
        new Thread(() => waitpid(id, out _, 0)) { IsBackground = true }.Start();
        return (app, file);
    }

    public static void Size(int file, int w, int h)
    {
        var size = new WinSize { Rows = (ushort)h, Columns = (ushort)w, X = (ushort)(w * 10), Y = (ushort)(h * 20) };
        if (ioctl(file, unchecked((nint)0x80087467L), 0, 0, 0, 0, 0, 0, ref size) != 0) throw new InvalidOperationException("The size is not taken.");
    }

    // What a terminal tells its programs when its window is closed.
    public static void Hangup(int id) => kill(id, 1);

    struct WinSize { public ushort Rows, Columns, X, Y; }
    [DllImport("libc")] static extern int posix_openpt(int flags);
    [DllImport("libc")] static extern int open(string path, int flags);
    [DllImport("libc")] static extern int close(int file);
    [DllImport("libc")] static extern int grantpt(int file);
    [DllImport("libc")] static extern int unlockpt(int file);
    [DllImport("libc")] static extern nint ptsname(int file);
    [DllImport("libc")] static extern int ioctl(int file, nint what, nint a, nint b, nint c, nint d, nint e, nint f, ref WinSize size);
    [DllImport("libc")] static extern int posix_spawn_file_actions_init(out nint actions);
    [DllImport("libc")] static extern int posix_spawn_file_actions_addopen(ref nint actions, int file, string path, int flags, ushort mode);
    [DllImport("libc")] static extern int posix_spawn_file_actions_adddup2(ref nint actions, int from, int to);
    [DllImport("libc")] static extern int posix_spawnattr_init(out nint how);
    [DllImport("libc")] static extern int posix_spawnattr_setflags(ref nint how, short flags);
    [DllImport("libc")] static extern int posix_spawn(out int id, string path, ref nint actions, ref nint how, string?[] args, string?[] env);
    [DllImport("libc")] static extern int kill(int id, int signal);
    [DllImport("libc")] static extern int waitpid(int id, out int status, int options);
}
