using System.Runtime.InteropServices;

namespace GameBoost.Core.Interop;

public sealed record WlanInterfaceInfo(Guid InterfaceGuid, string Description, bool IsConnected);

public static class WlanNative
{
    private const uint WlanClientVersionVista = 2;
    private const int WlanInterfaceStateConnected = 1;
    private const int OpCodeBackgroundScanEnabled = 2;
    private const int OpCodeMediaStreamingMode = 3;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;
        public int isState;
    }

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(
        IntPtr hClientHandle,
        ref Guid pInterfaceGuid,
        int opCode,
        IntPtr pReserved,
        out uint pdwDataSize,
        out IntPtr ppData,
        out int pWlanOpcodeValueType);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanSetInterface(
        IntPtr hClientHandle,
        ref Guid pInterfaceGuid,
        int opCode,
        uint dwDataSize,
        ref int pData,
        IntPtr pReserved);

    public static IReadOnlyList<WlanInterfaceInfo> GetConnectedInterfaces()
    {
        var results = new List<WlanInterfaceInfo>();
        if (WlanOpenHandle(WlanClientVersionVista, IntPtr.Zero, out _, out var clientHandle) != 0)
        {
            return results;
        }

        try
        {
            if (WlanEnumInterfaces(clientHandle, IntPtr.Zero, out var listPtr) != 0 || listPtr == IntPtr.Zero)
            {
                return results;
            }

            try
            {
                int count = Marshal.ReadInt32(listPtr, 0);
                int itemSize = Marshal.SizeOf<WLAN_INTERFACE_INFO>();
                IntPtr current = IntPtr.Add(listPtr, 8); // dwNumberOfItems (4) + dwIndex (4)

                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(IntPtr.Add(current, i * itemSize));
                    if (info.isState == WlanInterfaceStateConnected)
                    {
                        results.Add(new WlanInterfaceInfo(info.InterfaceGuid, info.strInterfaceDescription.Trim(), true));
                    }
                }
            }
            finally
            {
                WlanFreeMemory(listPtr);
            }
        }
        finally
        {
            WlanCloseHandle(clientHandle, IntPtr.Zero);
        }

        return results;
    }

    public static bool TryQueryInterfaceFlags(Guid interfaceGuid, out bool backgroundScanEnabled, out bool mediaStreamingMode)
    {
        backgroundScanEnabled = true;
        mediaStreamingMode = false;

        if (WlanOpenHandle(WlanClientVersionVista, IntPtr.Zero, out _, out var clientHandle) != 0)
        {
            return false;
        }

        try
        {
            var g = interfaceGuid;
            bool okBg = TryQueryBool(clientHandle, ref g, OpCodeBackgroundScanEnabled, out backgroundScanEnabled);
            bool okStream = TryQueryBool(clientHandle, ref g, OpCodeMediaStreamingMode, out mediaStreamingMode);
            return okBg || okStream;
        }
        finally
        {
            WlanCloseHandle(clientHandle, IntPtr.Zero);
        }
    }

    public static bool TrySetInterfaceFlags(Guid interfaceGuid, bool backgroundScanEnabled, bool mediaStreamingMode, out uint lastError)
    {
        lastError = 0;
        if (WlanOpenHandle(WlanClientVersionVista, IntPtr.Zero, out _, out var clientHandle) != 0)
        {
            lastError = 1;
            return false;
        }

        try
        {
            var g = interfaceGuid;
            int bgVal = backgroundScanEnabled ? 1 : 0;
            uint err1 = WlanSetInterface(clientHandle, ref g, OpCodeBackgroundScanEnabled, sizeof(int), ref bgVal, IntPtr.Zero);

            int streamVal = mediaStreamingMode ? 1 : 0;
            uint err2 = WlanSetInterface(clientHandle, ref g, OpCodeMediaStreamingMode, sizeof(int), ref streamVal, IntPtr.Zero);

            lastError = err1 != 0 ? err1 : err2;
            return err1 == 0 || err2 == 0;
        }
        finally
        {
            WlanCloseHandle(clientHandle, IntPtr.Zero);
        }
    }

    private static bool TryQueryBool(IntPtr clientHandle, ref Guid interfaceGuid, int opCode, out bool value)
    {
        value = false;
        uint rc = WlanQueryInterface(clientHandle, ref interfaceGuid, opCode, IntPtr.Zero, out uint size, out var dataPtr, out _);
        if (rc != 0 || dataPtr == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            if (size >= sizeof(int))
            {
                value = Marshal.ReadInt32(dataPtr) != 0;
                return true;
            }
            return false;
        }
        finally
        {
            WlanFreeMemory(dataPtr);
        }
    }
}
