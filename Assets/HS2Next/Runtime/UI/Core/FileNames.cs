// File names made from text a user typed or a card carried (the character, coordinate and
// pose save flows; InspectorFlows.Safe). Unity-free, so the ui mono suite tests it. Since 7.4a a Windows device name (CON,
// PRN, AUX, NUL, COM1-9, LPT1-9, COM¹-³, LPT¹-³; any case, with or without an extension: Windows 10 opens the device for
// "CON.hs2nchara") gets a '_' after it, and a name longer than MaxLength is cut, so the save writes a file instead of failing.
// Every name that was valid before keeps its result.
using System;
using System.IO;

namespace HS2Next.UI.Core
{
    public static class FileNames
    {
        /// <summary>The longest name kept, UTF-16 units: with an extension of up to 15 characters the file name stays within
        /// the 255 a folder entry holds.</summary>
        public const int MaxLength = 240;

        static readonly string[] Devices =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
        };

        /// <summary>A file-safe name: every character a file name cannot hold becomes '_', a device name gets a '_' after it,
        /// a name longer than <see cref="MaxLength"/> is cut (never inside a surrogate pair); <paramref name="fallback"/> when
        /// nothing is left.</summary>
        public static string Safe(string name, string fallback)
        {
            if (name == null) name = "";
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim();
            if (name.Length == 0) return fallback;
            if (IsDeviceName(name)) name = name.Insert(DeviceEnd(name), "_");
            if (name.Length > MaxLength)
            {
                int n = char.IsHighSurrogate(name[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
                name = name.Substring(0, n).TrimEnd();
            }
            return name.Length == 0 ? fallback : name;
        }

        /// <summary>True when the part of <paramref name="name"/> before its first '.' (trailing spaces ignored) is a Windows
        /// device name, in any case.</summary>
        public static bool IsDeviceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            int end = DeviceEnd(name);
            foreach (var d in Devices)
                if (end == d.Length && string.Compare(name, 0, d, 0, d.Length, StringComparison.OrdinalIgnoreCase) == 0) return true;
            return false;
        }

        /// <summary>The length of the part before the first '.' without its trailing spaces.</summary>
        static int DeviceEnd(string name)
        {
            int dot = name.IndexOf('.');
            int end = dot < 0 ? name.Length : dot;
            while (end > 0 && name[end - 1] == ' ') end--;
            return end;
        }
    }
}
