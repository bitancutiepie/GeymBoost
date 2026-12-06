using System.Diagnostics;

namespace GameBoost.Core.Services;

public interface IRecoveryTaskManager
{
    bool RegisterCrashRecoveryTask(string executablePath);
    bool UnregisterCrashRecoveryTask();
}

public sealed class RecoveryTaskManager : IRecoveryTaskManager
{
    public const string TaskName = "GameBoost_CrashRecovery";

    public bool RegisterCrashRecoveryTask(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return false;

        var args = $"/Create /TN \"{TaskName}\" /SC ONLOGON /RL HIGHEST /F /TR \"\\\"{executablePath}\\\" --recover-if-dirty\"";
        return RunSchtasks(args);
    }

    public bool UnregisterCrashRecoveryTask()
    {
        var args = $"/Delete /TN \"{TaskName}\" /F";
        return RunSchtasks(args);
    }

    private static bool RunSchtasks(string arguments)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            if (proc is null) return false;
            proc.WaitForExit(5000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
