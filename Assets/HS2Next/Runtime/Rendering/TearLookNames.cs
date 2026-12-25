// The tear look's own material state (Phase 7.3a): the local dynamic-branch keyword _HS2_TEAR of the 21
// garment replacement shaders and HS2Next/Hidden/WetFilm, set and cleared by the cloth runtime alone, and their hidden properties
// _HS2TearFray, _HS2TearRag, _HS2TearMisc and _HS2TearHoleTex (form 2). The look is the cloth block's state, not the
// material's: listings, digests, snapshots and material edits leave these names out, so a material without tear state reads as it
// did before the phase.
using System;

namespace HS2Next
{
    public static class TearLookNames
    {
        /// <summary>The mark: a local dynamic-branch keyword.</summary>
        public const string Keyword = "_HS2_TEAR";

        /// <summary>The prefix of the look's hidden properties.</summary>
        public const string PropertyPrefix = "_HS2Tear";

        /// <summary>True for a property of the look (a name starting with <see cref="PropertyPrefix"/>).</summary>
        public static bool IsProperty(string name) => name != null && name.StartsWith(PropertyPrefix, StringComparison.Ordinal);

        /// <summary>True for the mark's keyword.</summary>
        public static bool IsKeyword(string name) => name == Keyword;
    }
}
