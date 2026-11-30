using System;
using System.Diagnostics;
using System.IO;

internal static class Files
{
    // Only full physical NTAG215 images are accepted for this workflow.
    public static bool Image(byte[] image)
    {
        return image.Length == 540 && ValidUid(image);
    }
    internal static bool ValidUid(byte[] image)
    {
        return image.Length >= 9 && image[0] == 4 &&
            image[3] == (0x88 ^ image[0] ^ image[1] ^ image[2]) &&
            image[8] == (image[4] ^ image[5] ^ image[6] ^ image[7]);
    }
    public static bool Keys(byte[] keys)
    {
        if (keys.Length != 160) return false;
        for (int record = 0; record < 160; record += 80)
        {
            if (keys[record + 16] == 0 || Array.IndexOf(keys, (byte)0, record + 16, 14) < 0 ||
                keys[record + 31] > 16) return false;
        }
        return true;
    }
    static bool Validate(FileStream stream, int size, Func<byte[],bool> check)
    {
        if (stream.Length != size) return false;
        using (var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, true))
        {
            byte[] data = reader.ReadBytes(size);
            try { return check(data); }
            finally { Array.Clear(data, 0, data.Length); }
        }
    }
    public static int Verify(string keyPath, string binPath, string toolPath)
    {
        try
        {
            keyPath = Path.GetFullPath(keyPath);
            binPath = Path.GetFullPath(binPath);
            toolPath = Path.GetFullPath(toolPath);
            if (!File.Exists(toolPath) || !toolPath.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            using (var keys = File.Open(keyPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var image = File.Open(binPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!Validate(keys,160,Keys)) { Program.Log("invalid_key_format"); return 4; }
                if (!Validate(image,540,Image)) { Program.Log("invalid_tag_image"); return 4; }
                var options = new ProcessStartInfo(toolPath,
                    "-d -k \"" + keyPath + "\" -i \"" + binPath + "\" -o NUL");
                options.UseShellExecute = false;
                options.CreateNoWindow = true;
                options.RedirectStandardOutput = true;
                options.RedirectStandardError = true;
                using (var process = Process.Start(options))
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    if (!process.WaitForExit(5000))
                    {
                        process.Kill();
                        Program.Log("verification_timeout");
                        return 4;
                    }
                    if (process.ExitCode != 0)
                    {
                        Program.Log(process.ExitCode == 6 ? "integrity_check_failed" : "verifier_error");
                        return 4;
                    }
                }
            }
            Program.Log("integrity_verified");
            return 0;
        }
        catch (Exception e) { Program.Log("file_verification_error type=" + e.GetType().Name); return 4; }
    }
}
