using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace VsDebugBridge;

internal sealed class DteConnector
{
    private const string ProgId = "VisualStudio.DTE.17.0";
    private const string RotMonikerPrefix = "!" + ProgId + ":";
    private object? _dte;

    public dynamic Dte => _dte ?? throw new BridgeCommandException("NOT_CONNECTED", "Call connect before using debugger commands.");

    public dynamic Connect()
    {
        if (_dte is not null)
        {
            return _dte;
        }

        int clsidResult = CLSIDFromProgID(ProgId, out Guid clsid);
        if (clsidResult < 0)
        {
            throw new BridgeCommandException(
                "VS_NOT_REGISTERED",
                "Visual Studio 2022 DTE ProgID is not registered on this machine.");
        }

        try
        {
            GetActiveObject(ref clsid, IntPtr.Zero, out object activeObject);
            _dte = activeObject;
            return _dte;
        }
        catch (COMException ex) when ((uint)ex.HResult == 0x800401E3)
        {
            _dte = FindVisualStudioInRunningObjectTable();
            if (_dte is not null)
            {
                return _dte;
            }

            throw new BridgeCommandException(
                "VS_NOT_RUNNING",
                "No running Visual Studio 2022 instance is visible to this bridge. Open Visual Studio first and run the bridge at the same privilege level and in the same Windows session.");
        }
    }

    private static object? FindVisualStudioInRunningObjectTable()
    {
        GetRunningObjectTable(0, out IRunningObjectTable? rot);
        if (rot is null)
        {
            return null;
        }

        rot.EnumRunning(out IEnumMoniker? enumMoniker);
        if (enumMoniker is null)
        {
            return null;
        }

        IMoniker[] monikers = new IMoniker[1];
        while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0)
        {
            CreateBindCtx(0, out IBindCtx? bindCtx);
            if (bindCtx is null)
            {
                continue;
            }

            string? displayName = null;
            try
            {
                monikers[0].GetDisplayName(bindCtx, null, out displayName);
            }
            catch (COMException)
            {
            }

            if (displayName is null || !displayName.StartsWith(RotMonikerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            rot.GetObject(monikers[0], out object dte);
            return dte;
        }

        return null;
    }

    [DllImport("ole32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int CLSIDFromProgID(string progId, out Guid clsid);

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(
        ref Guid rclsid,
        IntPtr pvReserved,
        [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

    [DllImport("ole32.dll")]
    private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable? prot);

    [DllImport("ole32.dll")]
    private static extern int CreateBindCtx(int reserved, out IBindCtx? ppbc);
}
