using System;
using System.ComponentModel;
using System.IO;
using System.Linq;

internal static class Program
{
    internal static Action<string> DisplayLog { get; set; }
    public static void Log(string message)
    {
        string line=DateTime.UtcNow.ToString("O") + " " + message;
        Console.WriteLine(line);
        if (DisplayLog!=null) DisplayLog(line);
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
    internal static int Main(string[] args)
    {
        return Run(args,false);
    }
    internal static int Run(string[] args,bool ccConfirmed,Func<bool> confirmPersonalization=null)
    {
        if (args.Length == 3 && args[0] == "verify")
            return AmiiboPlan.VerifyFiles(args[1],args[2]);
        if (args.Length == 4 && args[0] == "verify") return Files.Verify(args[1],args[2],args[3]);
        bool prepare=args.Length==3 && (new[]{"prepare","trial-user-area","console-check","restore-user-area","cc-recover"}.Contains(args[0]) || (ccConfirmed && args[0]=="cc-trial"));
        if (args.Length==2 && args[0]=="credential-trial" && args[1]=="--program-85-86") prepare=true;
        if (args.Length==2 && args[0]=="static-trial" && (args[1]=="--program-02" || args[1]=="--readback")) prepare=true;
        if (args.Length==2 && args[0]=="dynamic-trial" && (args[1]=="--program-82" || args[1]=="--readback")) prepare=true;
        if (args.Length==3 && (args[0]=="credential-console" || args[0]=="credential-restore")) prepare=true;
        if (args.Length==1 && args[0]=="config-preflight") prepare=true;
        if (args.Length==3 && args[0]=="personalize" && confirmPersonalization!=null) prepare=true;
        if (args.Length==2 && args[0]=="config-trial" && new[]{"--enable-auth","--prove-write","--freeze-config"}.Contains(args[1])) prepare=true;
        if (!prepare && (args.Length != 1 || !new[] {"scan","probe","status","compare","discover","inspect","inspect-header","inspect-blank","check-blank","probe-prepare","probe-stage","test-page06","test-pages06-07","pause-page06","cc-read-modes","ble-scan"}.Contains(args[0])))
        {
            Console.WriteLine("Usage: ProMiibo.Cli.exe scan | probe | status | compare | discover | inspect | inspect-header | inspect-blank | check-blank | probe-prepare | probe-stage | test-page06 | test-pages06-07 | pause-page06 | cc-read-modes | ble-scan | trial-user-area <keys> <dump> | prepare <keys> <dump> | verify <keys> <dump> [trusted-amiitool.exe]");
            return args.Length == 1 && args[0] == "--help" ? 0 : 2;
        }
        try
        {
            if (args[0] == "ble-scan") return Ble.Scan();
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
                switch (args[0])
                {
                    case "personalize": return Personalization.Run(usb.Exchange,args[1],args[2],confirmPersonalization);
                    case "config-trial": return ConfigTrial.Run(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"),
                        Array.IndexOf(new[]{"--enable-auth","--prove-write","--freeze-config"},args[1]));
                    case "config-preflight": return StaticTrial.InspectConfiguration(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"));
                    case "dynamic-trial": return StaticTrial.Run(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"),args[1]=="--program-82",true);
                    case "static-trial": return StaticTrial.Run(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"),args[1]=="--program-02");
                    case "credential-console":
                    case "credential-restore": return CcTrial.CredentialConsole(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"),
                        args[1],args[2],args[0]=="credential-restore");
                    case "credential-trial": return CcTrial.SetCredentials(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"));
                    case "cc-read-modes": return CcTrial.CompareReadModes(usb.Exchange,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProMiibo"));
                    case "trial-user-area": return UserAreaTrial.Run(usb.Exchange,args[1],args[2]);
                    case "cc-trial": return CcTrial.Run(usb.Exchange,args[1],args[2],false);
                    case "cc-recover": return CcTrial.Run(usb.Exchange,args[1],args[2],true);
                    case "console-check": return UserAreaTrial.Run(usb.Exchange,args[1],args[2],checkpoint:true);
                    case "restore-user-area": return UserAreaTrial.Run(usb.Exchange,args[1],args[2],restoreOnly:true);
                    case "prepare": return AmiiboPlan.Prepare(usb.Exchange,args[1],args[2]);
                    case "discover": return Discovery.Run(usb.Exchange);
                    case "inspect": return Discovery.Run(usb.Exchange,ReadMode.Amiibo);
                    case "inspect-header": return Discovery.Run(usb.Exchange,ReadMode.AmiiboHeader);
                    case "probe-prepare": return BlankTrial.Check(usb.Exchange,TrialStep.Prepare);
                    case "pause-page06": return PageTrial.Run(usb.Exchange,pauseAfterMarker:true);
                    case "test-pages06-07": return PageTrial.Run(usb.Exchange,true);
                    case "test-page06": return PageTrial.Run(usb.Exchange);
                    case "probe-stage": return BlankTrial.Check(usb.Exchange,TrialStep.Stage);
                    case "check-blank": return BlankTrial.Check(usb.Exchange);
                    case "inspect-blank": return Discovery.Run(usb.Exchange,ReadMode.Plain);
                }
                if (args[0] == "compare") Compare(usb.Exchange);
            }
            return 0;
        }
        catch (Win32Exception e) { Log(UsbError(e.NativeErrorCode) + " win32=" + e.NativeErrorCode); }
        catch (IOException e) { Log("error " + e.Message); }
        catch (InvalidDataException e) { Log("protocol_error " + e.Message); }
        catch (Exception e) { Log("error type=" + e.GetType().Name); }
        return 4;
    }
    static void Compare(Func<byte[],byte[]> exchange)
    {
        string[] instructions = {
            "Remove all tags, then press Enter.",
            "Hold one blank NTAG215 at the NFC touchpoint, then press Enter.",
            "Remove the tag, then press Enter."
        };
        string[] phases = {"baseline","placed","removed"};
        byte[] baseline = null;
        for (int phase = 0; phase < phases.Length; phase++)
        {
            Console.WriteLine(instructions[phase]);
            if (Console.ReadLine() == null) throw new IOException("Operator input ended.");
            Log("operator_phase=" + phases[phase]);
            for (int sample = 0; sample < 3; sample++)
            {
                System.Threading.Thread.Sleep(400);
                byte[] reply = Query(exchange,true);
                if (baseline == null) baseline = reply;
                Log("status_payload_vs_first=" + (baseline.Skip(8).SequenceEqual(reply.Skip(8)) ? "same" : "different"));
            }
        }
    }
    internal static byte[] Query(Func<byte[],byte[]> exchange, bool status)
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
        return reply;
    }
}
