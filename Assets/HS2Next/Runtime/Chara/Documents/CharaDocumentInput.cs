// Building a character from documents: a stored character subtree (+ the resources of
// the container that holds it) becomes a CharaBuildInput for the assembler: decoder-shaped plugin objects (
// ExtSections), the accessory build slots and a part resolver that hands the assembler the row of each already
// resolved reference. No HS2 node trees are built: the edit units read the documents themselves and
// register every part key with the resolver during the build. hs2.kkex and unknown members are never read.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using HS2Next.Content;
using HS2Next.Save;

namespace HS2Next.Chara.Documents
{
    public static class CharaDocumentInput
    {
        /// <summary>Time of the last From call in milliseconds.</summary>
        public static double LastMilliseconds { get; private set; }

        /// <summary>The build input of a stored character subtree whose images live in <paramref name="res"/>.</summary>
        public static CharaBuildInput From(CharaSubtree subtree, ResStore res, ContentCatalog catalog, FindingList findings)
        {
            if (subtree == null) throw new ArgumentNullException(nameof(subtree));
            var sw = Stopwatch.StartNew();
            var f = findings ?? new FindingList();
            var chara = subtree.Chara ?? new CharaDocument();
            var coord = subtree.Coord ?? new CoordDocument();
            var parts = new DocumentPartResolver(catalog, f);
            var slots = AccessorySlotTable.Assign(coord.Accessories, f);
            DuplicateBundles(chara, f);
            var ext = ExtSections.Build(chara, coord, slots, res, f);
            var input = new CharaBuildInput
            {
                Ext = ext, Parts = parts, AccessoryIds = slots.IdBySlot,
                Chara = chara, Coord = coord, Res = res, Slots = slots,
            };
            LastMilliseconds = sw.Elapsed.TotalMilliseconds;
            return input;
        }

        /// <summary>build.duplicateBundle: two bundles of a hair part with the same index; the later one is
        /// used.</summary>
        static void DuplicateBundles(CharaDocument chara, FindingList f)
        {
            for (int k = 0; k < 4; k++)
            {
                var bundles = chara.Hair?.Parts?[k]?.Bundles;
                if (bundles == null) continue;
                var seen = new HashSet<long>();
                foreach (var b in bundles)
                {
                    if (b == null) continue;
                    long idx = b.Index;
                    if (!seen.Add(idx)) f.Info("build.duplicateBundle", "hair." + PartKeys.HairNames[k] + ".bundles", "two bundles with index " + idx + "; the later one is used");
                }
            }
        }

        /// <summary>The build input of a character file.</summary>
        public static CharaBuildInput From(CharaContainer file, ContentCatalog catalog, FindingList findings)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            return From(file.Subtree, file.Res, catalog, findings);
        }

        /// <summary>
        /// After CharaAssembler.Build(input): the keyword items run again on the mapped materials, and the missing content the
        /// document resolver met (part.missingMod, part.missing, part.unresolved) joins Context.Missing. Nothing is added when
        /// the input's resolver is not a DocumentPartResolver.
        /// </summary>
        public static void AfterBuild(CharaContext ctx)
        {
            ctx?.Edit?.AfterUrpMapping();
            if (ctx?.Input?.Parts is DocumentPartResolver r)
                foreach (var m in r.Missing)
                    if (!ctx.Missing.Exists(x => x.Kind == m.Kind && x.Detail == m.Detail)) ctx.Missing.Add(m);
        }

        /// <summary>The slot table the input was built with (recomputed from the coordinate; tests and diagnostics).</summary>
        public static AccessorySlotTable Slots(CharaSubtree subtree, FindingList findings = null) =>
            AccessorySlotTable.Assign(subtree?.Coord?.Accessories ?? new List<AccessoryEntry>(), findings);
    }
}
