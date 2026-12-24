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
        // Only the pretend Spotify of tests/e2e may change the age, so this one counts for nothing.
        Environment.SetEnvironmentVariable("JUKE_BUILT", "2001-01-01");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(folder, true);
    }
}
