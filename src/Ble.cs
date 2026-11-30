using System;
using System.Threading;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;

internal static class Ble
{
    internal static bool Pro2(ushort company, byte[] prefix)
    {
        return company == 0x0553 && prefix.Length >= 7 &&
            prefix[0] == 1 && prefix[1] == 0 && prefix[2] == 3 &&
            prefix[3] == 0x7e && prefix[4] == 5 && prefix[5] == 0x69 && prefix[6] == 0x20;
    }

    public static int Scan()
    {
        var watcher = new BluetoothLEAdvertisementWatcher();
        watcher.ScanningMode = BluetoothLEScanningMode.Passive;
        int matched = 0;
        watcher.Received += (sender, args) =>
        {
            foreach (var field in args.Advertisement.ManufacturerData)
            {
                if (field.CompanyId != 0x0553 || field.Data.Length < 7) continue;
                byte[] prefix = new byte[7];
                using (var reader = DataReader.FromBuffer(field.Data)) reader.ReadBytes(prefix);
                if (Pro2(field.CompanyId, prefix)) Interlocked.Exchange(ref matched, 1);
            }
        };
        watcher.Start();
        try
        {
            Program.Log("ble_scan_started duration_seconds=30");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < 30000 && watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
            {
                if (Volatile.Read(ref matched) != 0)
                {
                    Program.Log("ble_pro2_advertisement_detected vid=057E pid=2069");
                    return 0;
                }
                Thread.Sleep(100);
            }
            if (watcher.Status != BluetoothLEAdvertisementWatcherStatus.Started)
            {
                Program.Log("ble_scan_interrupted state=" + watcher.Status);
                return 4;
            }
            Program.Log("no_matching_advertisement");
            return 3;
        }
        finally { if (watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started) watcher.Stop(); }
    }
}
