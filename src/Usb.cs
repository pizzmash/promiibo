using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal sealed class Usb : IDisposable
{
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_List_SizeW(out int size, string filter, uint flags);
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] list, int size, uint flags);
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid guid, string id, uint flags);
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string id, [Out] char[] list, int size, uint flags);
    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_Initialize(SafeFileHandle file, out IntPtr handle);
    [DllImport("winusb")]
    static extern bool WinUsb_Free(IntPtr handle);
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_QueryInterfaceSettings(IntPtr h, byte alt, [Out] byte[] descriptor);
    [StructLayout(LayoutKind.Sequential)]
    struct Pipe { public int Type; public byte Id; public ushort PacketSize; public byte Interval; }
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_QueryPipe(IntPtr h, byte alt, byte index, out Pipe pipe);
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_SetPipePolicy(IntPtr h, byte pipe, uint policy, uint size, ref uint value);
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_WritePipe(IntPtr h, byte pipe, byte[] data, int length, out int count, IntPtr overlap);
    [DllImport("winusb", SetLastError=true)]
    static extern bool WinUsb_ReadPipe(IntPtr h, byte pipe, [Out] byte[] data, int length, out int count, IntPtr overlap);

    const string Prefix = @"USB\VID_057E&PID_2069";
    const string RegistryRoot = @"SYSTEM\CurrentControlSet\Enum\";
    SafeFileHandle file;
    IntPtr handle;
    byte input, output;
    int packetSize;

    static void Config(int code)
    {
        if (code != 0) throw new IOException("Configuration Manager code " + code);
    }
    static void Check(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    public static string[] Devices()
    {
        int size;
        const uint presentUsb = 0x101;
        Config(CM_Get_Device_ID_List_SizeW(out size, "USB", presentUsb));
        char[] ids = new char[size];
        Config(CM_Get_Device_ID_ListW("USB", ids, size, presentUsb));
        return new string(ids).Split('\0').Where(id =>
            id.StartsWith(Prefix + "\\", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith(Prefix + "&", StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    public static string Hardware(string id) { return id.Split('\\')[1].ToUpperInvariant(); }
    public static string Service(string id)
    {
        using (var key = Registry.LocalMachine.OpenSubKey(RegistryRoot + id))
            return key == null ? "" : Convert.ToString(key.GetValue("Service"));
    }
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32", CharSet=CharSet.Unicode)]
    static extern int CM_Get_DevNode_Registry_PropertyW(uint node, uint property, out uint type,
        [Out] byte[] value, ref uint length, uint flags);

    static string DeviceObjectPath(string id)
    {
        uint node, type;
        Config(CM_Locate_DevNodeW(out node, id, 0));
        byte[] value = new byte[1024];
        uint length = (uint)value.Length;
        const uint physicalDeviceObjectName = 15;
        Config(CM_Get_DevNode_Registry_PropertyW(node, physicalDeviceObjectName, out type, value, ref length, 0));
        if (type != 1 || length < 4 || length > value.Length || length % 2 != 0)
            throw new IOException("Invalid device object property on MI_01.");
        string name = System.Text.Encoding.Unicode.GetString(value, 0, (int)length).TrimEnd('\0');
        if (!name.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Unexpected MI_01 device object namespace.");
        Program.Log("usb path_source=present_device_object");
        return @"\\?\GLOBALROOT" + name;
    }

    static string InterfacePath(string id)
    {
        using (var key = Registry.LocalMachine.OpenSubKey(RegistryRoot + id + @"\Device Parameters"))
        {
            var names = key == null ? null : key.GetValue("DeviceInterfaceGUIDs") as string[];
            foreach (string name in names ?? new string[0])
            {
                Guid guid;
                if (!Guid.TryParse(name, out guid)) continue;
                int size;
                Config(CM_Get_Device_Interface_List_SizeW(out size, ref guid, id, 0));
                char[] list = new char[size];
                Config(CM_Get_Device_Interface_ListW(ref guid, id, list, size, 0));
                string path = new string(list).Split('\0')[0];
                if (path.Length > 0) return path;
            }
        }
        return DeviceObjectPath(id);
    }
    public Usb(string id)
    {
        if (!string.Equals(Service(id), "WinUSB", StringComparison.OrdinalIgnoreCase))
            throw new IOException("MI_01 needs a WinUSB binding. Report the scan before changing drivers.");
        try
        {
            file = CreateFileW(InterfacePath(id), 0xc0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            Check(!file.IsInvalid);
            Check(WinUsb_Initialize(file, out handle));
            byte[] desc = new byte[9];
            Check(WinUsb_QueryInterfaceSettings(handle, 0, desc));
            if (desc[2] != 1 || desc[3] != 0) throw new IOException("Unexpected command interface.");
            for (byte index = 0; index < desc[4]; index++)
            {
                Pipe pipe;
                Check(WinUsb_QueryPipe(handle, 0, index, out pipe));
                if (pipe.Type != 2) continue;
                if ((pipe.Id & 128) != 0)
                {
                    if (input != 0) throw new IOException("Ambiguous bulk input.");
                    input = pipe.Id;
                    packetSize = pipe.PacketSize;
                }
                else
                {
                    if (output != 0) throw new IOException("Ambiguous bulk output.");
                    output = pipe.Id;
                }
            }
            if (input == 0 || output == 0 || packetSize == 0) throw new IOException("Missing bulk pipe.");
            uint timeoutMs = 1500;
            foreach (var pipe in new byte[] { input, output })
                Check(WinUsb_SetPipePolicy(handle, pipe, 3, 4, ref timeoutMs));
            Program.Log(string.Format("usb bulk_in={0:X2} bulk_out={1:X2} timeout_ms=1500", input, output));
        }
        catch { Dispose(); throw; }
    }
    public byte[] Exchange(byte[] request)
    {
        int count;
        int visible = request[0] == 1 && (request[3] == 6 || request[3] == 0x14) ? 8 : request.Length;
        Program.Log("tx " + BitConverter.ToString(request,0,visible) +
            (visible < request.Length ? " payload=redacted" : ""));
        Check(WinUsb_WritePipe(handle, output, request, request.Length, out count, IntPtr.Zero));
        if (count != request.Length) throw new IOException("Short bulk write.");
        byte[] response = new byte[Math.Max(512, packetSize)];
        Check(WinUsb_ReadPipe(handle, input, response, response.Length, out count, IntPtr.Zero));
        return response.Take(count).ToArray();
    }
    public void Dispose()
    {
        if (handle != IntPtr.Zero) { WinUsb_Free(handle); handle = IntPtr.Zero; }
        if (file != null) file.Dispose();
    }
}
