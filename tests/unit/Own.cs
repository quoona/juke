using System.Runtime.CompilerServices;

// They share one folder.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Juke.Tests;

static class Own
{
    // Before anything of juke wakes up: the tests never see the real sign-in of this computer.
    [ModuleInitializer]
    internal static void Folder()
    {
        var folder = Directory.CreateTempSubdirectory("juke-tests-").FullName;
        Environment.SetEnvironmentVariable("JUKE_DATA", folder);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(folder, true);
    }
}
