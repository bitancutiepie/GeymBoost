using System.Runtime.InteropServices;

namespace GameBoost.Core.Interop;

public static class ServiceControlNative
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryStatus = 0x0004;
    private const uint ServiceStart = 0x0010;
    private const uint ServiceStop = 0x0020;
    private const uint ServiceControlStop = 0x00000001;

    private const uint StateStopped = 0x00000001;
    private const uint StateRunning = 0x00000004;

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public uint dwServiceType;
        public uint dwCurrentState;
        public uint dwControlsAccepted;
        public uint dwWin32ExitCode;
        public uint dwServiceSpecificExitCode;
        public uint dwCheckPoint;
        public uint dwWaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManagerW(string? lpMachineName, string? lpDatabaseName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenServiceW(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatus(IntPtr hService, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ControlService(IntPtr hService, uint dwControl, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartServiceW(IntPtr hService, uint dwNumServiceArgs, IntPtr lpServiceArgVectors);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr hSCObject);

    public static bool TryIsServiceRunning(string serviceName, out bool isRunning)
    {
        isRunning = false;
        IntPtr scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero) return false;

        try
        {
            IntPtr svc = OpenServiceW(scm, serviceName, ServiceQueryStatus);
            if (svc == IntPtr.Zero) return false;

            try
            {
                if (!QueryServiceStatus(svc, out var status)) return false;
                isRunning = status.dwCurrentState == StateRunning;
                return true;
            }
            finally
            {
                CloseServiceHandle(svc);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    public static async Task<(bool Success, string Message)> StopServiceAsync(string serviceName, TimeSpan timeout, CancellationToken ct)
    {
        IntPtr scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero) return (false, "Cannot open SCM");

        try
        {
            IntPtr svc = OpenServiceW(scm, serviceName, ServiceQueryStatus | ServiceStop);
            if (svc == IntPtr.Zero) return (false, "Service not found or access denied");

            try
            {
                if (!QueryServiceStatus(svc, out var status)) return (false, "Status query failed");
                if (status.dwCurrentState == StateStopped) return (true, "Already stopped");

                if (!ControlService(svc, ServiceControlStop, out _))
                {
                    int err = Marshal.GetLastWin32Error();
                    return (false, $"Stop refused (Win32 {err})");
                }

                var deadline = DateTime.UtcNow + timeout;
                while (DateTime.UtcNow < deadline)
                {
                    ct.ThrowIfCancellationRequested();
                    if (QueryServiceStatus(svc, out status) && status.dwCurrentState == StateStopped)
                    {
                        return (true, "Stopped");
                    }
                    await Task.Delay(150, ct);
                }

                return (false, "Stop timed out");
            }
            finally
            {
                CloseServiceHandle(svc);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    public static async Task<(bool Success, string Message)> StartServiceAsync(string serviceName, TimeSpan timeout, CancellationToken ct)
    {
        IntPtr scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero) return (false, "Cannot open SCM");

        try
        {
            IntPtr svc = OpenServiceW(scm, serviceName, ServiceQueryStatus | ServiceStart);
            if (svc == IntPtr.Zero) return (false, "Service not found or access denied");

            try
            {
                if (!QueryServiceStatus(svc, out var status)) return (false, "Status query failed");
                if (status.dwCurrentState == StateRunning) return (true, "Already running");

                if (!StartServiceW(svc, 0, IntPtr.Zero))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err == 1056) return (true, "Already running"); // ERROR_SERVICE_ALREADY_RUNNING
                    return (false, $"Start refused (Win32 {err})");
                }

                var deadline = DateTime.UtcNow + timeout;
                while (DateTime.UtcNow < deadline)
                {
                    ct.ThrowIfCancellationRequested();
                    if (QueryServiceStatus(svc, out status) && status.dwCurrentState == StateRunning)
                    {
                        return (true, "Started");
                    }
                    await Task.Delay(150, ct);
                }

                return (false, "Start timed out");
            }
            finally
            {
                CloseServiceHandle(svc);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }
}
