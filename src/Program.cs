using System;
using System.ComponentModel;
using System.IO;
using System.Linq;

internal static class Program
{
    public static void Log(string message)
    {
        Console.WriteLine(DateTime.UtcNow.ToString("O") + " " + message);
    }
    public static string UsbError(int code)
    {
        switch (code)
        {
            case 121: case 1460: return "timeout";
            case 1167: case 433: return "device_disconnected";
            case 5: return "access_denied";
            default: return "usb_error";
        }
    }
    static int Main(string[] args)
    {
        if (args.Length == 4 && args[0] == "verify") return Files.Verify(args[1],args[2],args[3]);
        if (args.Length != 1 || !new[] {"scan","probe","status"}.Contains(args[0]))
        {
            Console.WriteLine("Usage: ProMiibo.Cli.exe scan | probe | status | verify <keys> <dump> <trusted-amiitool.exe>");
            return args.Length == 1 && args[0] == "--help" ? 0 : 2;
        }
        try
        {
            string[] devices = Usb.Devices();
            Log("matching_usb_nodes=" + devices.Length);
            foreach (string id in devices)
            {
                var service = Usb.Service(id);
                Log("hardware=" + Usb.Hardware(id) + " driver=" + (service.Length == 0 ? "none" : service));
            }
            if (devices.Length == 0) { Log("controller_absent"); return 3; }
            if (args[0] == "scan") return 0;
            var interfaces = devices.Where(id => Usb.Hardware(id) == "VID_057E&PID_2069&MI_01").ToArray();
            if (interfaces.Length != 1) throw new IOException("Expected exactly one command interface MI_01.");
            using (var usb = new Usb(interfaces[0]))
            {
                Query(usb.Exchange, false);
                if (args[0] == "status") Query(usb.Exchange, true);
            }
            return 0;
        }
        catch (Win32Exception e) { Log(UsbError(e.NativeErrorCode) + " win32=" + e.NativeErrorCode); }
        catch (IOException e) { Log("error " + e.Message); }
        catch (InvalidDataException e) { Log("protocol_error " + e.Message); }
        catch (Exception e) { Log("error type=" + e.GetType().Name); }
        return 4;
    }
    internal static void Query(Func<byte[],byte[]> exchange, bool status)
    {
        Log("command=" + (status ? "nfc_status" : "firmware_info"));
        byte[] request = Protocol.Request(status);
        byte[] reply = exchange(request);
        if (reply.Length < 8 || reply[0] != request[0] || reply[1] != 1 || reply[2] != 0 || reply[3] != request[3])
        {
            Log("rx unrelated_or_short bytes=" + reply.Length);
            throw new InvalidDataException("No matching command reply.");
        }
        Log("rx bytes=" + reply.Length + " header=" + BitConverter.ToString(reply, 0, Math.Min(8,reply.Length)) +
            (reply.Length >= 8 ? " ack=" + reply[5].ToString("X2") : "") + " payload=redacted");
        Log(Protocol.Parse(status,reply));
    }
}
