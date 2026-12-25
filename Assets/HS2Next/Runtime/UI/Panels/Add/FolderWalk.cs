// The folder walks of the card, pose, scene and image browsers follow junctions and symbolic links to folders,
// but never one that leads back into the walk's own path (the folder itself or one of its ancestors): following such
// a link would list the same files once per loop level until the path gets too long. A linked folder is compared by
// its resolved path (GetFinalPathNameByHandle). Unity-free; outside Windows a link cannot be resolved and is skipped.
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace HS2Next.UI.Panels
{
    internal static class FolderWalk
    {
        // A failure in one directory never hides readable siblings. Do not silently swallow access
        // errors at the root with Directory.Exists; absent optional folders are normal.
        public static void Collect(string root, string pattern, List<string> files, List<string> problems)
        {
            if (string.IsNullOrEmpty(root)) return;
            try
            {
                root = Path.GetFullPath(root);
                File.GetAttributes(root);
                Walk(root, pattern, files, new List<string> { Final(root) ?? root }, problems);
            }
            catch (DirectoryNotFoundException) { }
            catch (FileNotFoundException) { }
            catch (Exception e) { problems.Add(root + ": " + e.Message); }
        }

        /// <summary>Lists the files of <paramref name="dir"/> and its sub-folders; a linked sub-folder is followed unless it leads
        /// back into <paramref name="chain"/> (the resolved paths from the root down to <paramref name="dir"/>).</summary>
        static void Walk(string dir, string pattern, List<string> into, List<string> chain, List<string> problems)
        {
            try { into.AddRange(Directory.GetFiles(dir, pattern)); }
            catch (Exception e) { problems.Add(dir + ": " + e.Message); return; }
            string[] subs;
            try { subs = Directory.GetDirectories(dir); }
            catch (Exception e) { problems.Add(dir + ": " + e.Message); return; }
            foreach (var s in subs)
            {
                bool link;
                try { link = (File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0; }
                catch (Exception e) { problems.Add(s + ": " + e.Message); continue; }
                string fin = link ? FolderWalk.Final(s) : chain[chain.Count - 1] + Path.DirectorySeparatorChar + Path.GetFileName(s);
                if (link && FolderWalk.LeadsBack(fin, chain)) { problems.Add((fin == null ? "unresolved link: " : "skipped a linked folder that leads back into its own path: ") + s); continue; }
                chain.Add(fin);
                Walk(s, pattern, into, chain, problems);
                chain.RemoveAt(chain.Count - 1);
            }
        }

        const uint ShareAll = 7;                       // FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE
        const uint OpenExisting = 3;                   // OPEN_EXISTING
        const uint BackupSemantics = 0x02000000;       // FILE_FLAG_BACKUP_SEMANTICS (needed to open a directory)

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint capacity, uint flags);

        /// <summary>The resolved absolute path of a directory (links resolved, no "\\?\" prefix, no trailing separator); null
        /// when it cannot be opened or resolved.</summary>
        public static string Final(string dir)
        {
            try
            {
                using (var h = CreateFileW(dir, 0, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero))
                {
                    if (h == null || h.IsInvalid) return null;
                    var sb = new StringBuilder(1024);
                    uint n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                    if (n >= sb.Capacity)
                    {
                        sb = new StringBuilder(32768);
                        n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                        if (n >= sb.Capacity) return null;
                    }
                    if (n == 0) return null;
                    string p = sb.ToString(0, (int)n);
                    if (p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) p = @"\\" + p.Substring(8);
                    else if (p.StartsWith(@"\\?\", StringComparison.Ordinal)) p = p.Substring(4);
                    p = p.TrimEnd('\\', '/');
                    return p.Length == 0 ? null : p;
                }
            }
            catch (Exception) { return null; }   // DllNotFound / EntryPointNotFound outside Windows, or any failure
        }

        /// <summary>True when a linked folder resolved to <paramref name="target"/> leads back into the walk's own path: it is
        /// one of the folders of <paramref name="chain"/> (the resolved paths from the root down to the current folder) or an
        /// ancestor of one; also true when the target could not be resolved (null).</summary>
        public static bool LeadsBack(string target, List<string> chain)
        {
            if (target == null) return true;
            foreach (var c in chain)
                if (string.Equals(c, target, StringComparison.OrdinalIgnoreCase)
                    || c.Length > target.Length && c[target.Length] == '\\' && c.StartsWith(target, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
