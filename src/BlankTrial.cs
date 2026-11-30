using System;
using System.IO;
using System.Linq;

internal static class BlankTrial
{
    // A conservative profile for the first experiment. Unrecognized contents
    // need review even on a tag sold as blank.
    internal static string CheckProfile(byte[] image)
    {
        if (!Files.Image(image)) return "image_structure";
        if (image[12] != 0xe1 || image[13] != 0x10 || image[14] != 0x3e || image[15] != 0)
            return "capability_container";
        if ((image[10] | image[11] | image[520] | image[521] | image[522]) != 0)
            return "lock_fields";
        if (image[527] != 0xff || image[528] != 0 || (image[524] & 0xc0) != 0)
            return "protection_or_mirror";
        bool emptyNdef = image[16] == 3 && image[17] == 0 && image[18] == 0xfe && image[19] == 0;
        int start = emptyNdef ? 20 : 16;
        for (int i = start; i < 520; i++)
            if (image[i] != 0) return "user_data_needs_review";
        return "pass";
    }

    internal static int Check(Func<byte[],byte[]> exchange)
    {
        byte[] first = null;
        try
        {
            for (int pass = 1; pass <= 2; pass++)
            {
                Program.Log("blank_check_read=" + pass);
                int result = Discovery.Run(exchange, ReadMode.Plain, delegate(byte[] image) {
                    string profile = CheckProfile(image);
                    Program.Log("blank_profile=" + profile);
                    if (profile != "pass") throw new InvalidDataException("Blank trial profile not confirmed.");
                    if (first == null) first = (byte[])image.Clone();
                    else if (!first.SequenceEqual(image)) throw new InvalidDataException("Tag or contents changed between scans.");
                });
                if (result != 0) return result;
            }
            Program.Log("blank_profile=pass matching_reads=2 candidate_page=06 changes=none");
            return 0;
        }
        finally { if (first != null) Array.Clear(first,0,first.Length); }
    }
}
