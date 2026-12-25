// Deleting user files from the browsers: after the UI's confirmation, to the OS
// recycle bin: Windows SHFileOperation with FOF_ALLOWUNDO (silent, no confirmation: the UI asked already).
// All browsers use Recycle: refuse unsupported drives and report failures, including cancellation.
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace HS2Next.UI.Panels
{
    public static class RecycleBin
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public int fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400, FOF_WANTNUKEWARNING = 0x4000;

        /// <summary>True when the last <see cref="Delete"/> or <see cref="Recycle"/> went to the recycle bin.</summary>
        public static bool LastRecycled { get; private set; }

        /// <summary>Tests: when set, <see cref="Recycle"/> returns this problem without calling the shell (the recycle bin
        /// "is not available"). Restore null after use.</summary>
        public static string TestUnavailable;

        /// <summary>Compatibility entry point: deletion never falls back to File.Delete.</summary>
        public static string Delete(string path) => Recycle(path);

        /// <summary>The problem that keeps <paramref name="path"/> from the recycle bin before anything is tried (null = none):
        /// not Windows, a network path (tested before the file, so no network wait), not found, not on a fixed local drive.</summary>
        public static string Unavailable(string path)
        {
            if (TestUnavailable != null) return TestUnavailable;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return "no recycle bin on this system";
            if (string.IsNullOrEmpty(path)) return "file not found";
            string full;
            try { full = Path.GetFullPath(path); }
            catch (Exception) { return "file not found"; }
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return "no recycle bin for a network folder";
            if (!File.Exists(path)) return "file not found";
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(full));
                if (drive.DriveType != DriveType.Fixed) return "no recycle bin on this drive (" + drive.DriveType + ")";
            }
            catch (Exception e) { return "the drive could not be checked: " + e.Message; }
            return null;
        }

        /// <summary>
        /// Moves the file to the recycle bin and never deletes it otherwise. Returns null when the file went to the recycle bin,
        /// else the problem (the file is left where it was).
        /// </summary>
        public static string Recycle(string path)
        {
            LastRecycled = false;
            string why = Unavailable(path);
            if (why != null) return why;
            try
            {
                var op = new SHFILEOPSTRUCT
                {
                    wFunc = FO_DELETE,
                    pFrom = Path.GetFullPath(path) + "\0\0",
                    fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
                };
                int rc = SHFileOperation(ref op);
                if (rc == 0 && op.fAnyOperationsAborted == 0 && !File.Exists(path)) { LastRecycled = true; return null; }
                return op.fAnyOperationsAborted != 0 ? "cancelled" : "the recycle bin refused the file (code " + rc + ")";
            }
            catch (Exception e) { return "the recycle bin is not available: " + e.Message; }
        }
    }
}
