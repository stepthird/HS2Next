// The state the edit units work on: what CharaAssembler.Build kept in private fields
// before 4.0 (skeleton dictionaries, hips, part objects and rows, creators, draw materials, shape engines, accessory
// slots, the mask records, the log, the texture-guard scope) lives here and in CharaContext, so a unit can run after the
// build. One per built character (CharaContext.Edit); the units read the documents of Input (CharaEditInput).
using System;
using System.Collections.Generic;
using HS2Next.Content;
using HS2Next.Save;

namespace HS2Next.Chara.Edit
{
    public sealed partial class EditContext
    {
        /// <summary>The character's context (objects, bones, materials, plugin results; Runtime/Chara/CharaContext.cs).</summary>
        public CharaContext Ctx;
        /// <summary>What the units read: the documents, resources, part resolver, slot table and plugin data.</summary>
        public CharaEditInput Input;
        public ContentCatalog Catalog;
        /// <summary>The assembler's log (one line per step).</summary>
        public List<string> Log;
        /// <summary>Lines of <see cref="Log"/> written by the build (CharaAssembler.Build sets it on return; -1 before).
        /// Edits never trim them.</summary>
        public int BuildLogLines = -1;
        /// <summary>The most lines <see cref="Log"/> keeps after the build's lines: when an edit flush leaves more, the
        /// oldest of them are dropped down to half of this.</summary>
        public const int EditLogMax = 256;
        /// <summary>The editor of this character.</summary>
        public CharaEditor Editor;

        public CharaDocument Chara => Input?.Chara;
        public CoordDocument Coord => Input?.Coord;

        /// <summary>The report of the flush running now (null outside a flush).</summary>
        public FlushReport Report { get; private set; }
        /// <summary>True during the build's own flush (MarkAll + Flush inside CharaAssembler.Build).</summary>
        public bool InBuild { get; private set; }

        internal void Begin(FlushReport r, bool build)
        {
            Report = r;
            InBuild = build;
            BeginFlush();
        }

        internal void End()
        {
            try { EndFlush(); }
            finally { Report = null; InBuild = false; }
        }

        /// <summary>Caps the edit-time lines of <see cref="Log"/> (CharaEditor.Flush calls it after every non-build flush);
        /// nothing happens before the build has set <see cref="BuildLogLines"/>.</summary>
        public void TrimLog() => TrimEditLog(Log, BuildLogLines, EditLogMax);

        /// <summary>Keeps the first <paramref name="buildLines"/> lines of <paramref name="log"/>; when more than
        /// <paramref name="max"/> lines follow them, drops the oldest of those so that max / 2 remain. Nothing happens for a
        /// null log or a negative buildLines.</summary>
        public static void TrimEditLog(List<string> log, int buildLines, int max)
        {
            if (log == null || buildLines < 0 || max < 2) return;
            int head = Math.Min(buildLines, log.Count);
            int tail = log.Count - head;
            if (tail > max) log.RemoveRange(head, tail - max / 2);
        }

        partial void BeginFlush();
        partial void EndFlush();
        partial void ReleaseSessionData();

        /// <summary>Releases what an edit session kept (decoded skin layers).</summary>
        internal void ReleaseSession() => ReleaseSessionData();
    }
}
