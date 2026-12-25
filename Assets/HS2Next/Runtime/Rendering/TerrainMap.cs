// Terrain material templates of map terrains (package B of Phase 3.2): a Unity Terrain draws
// with Terrain.materialTemplate; HS2's mod maps carry Built-in templates (Nature/Terrain/Standard, Nature/Terrain/Diffuse,
// Nature/Terrain/Specular, custom ones on Standard) or none (Built-in's default terrain material). URP draws terrains only
// with its own terrain shader, so every terrain gets a tracked copy of its template on "Universal Render Pipeline/Terrain/Lit"
// (splat layers, heightmap, holes are terrain data and need no conversion [D]); a template with a fitted ShaderMap entry
// that is not a terrain shader keeps that entry instead (a custom template on a plain surface shader draws the whole terrain
// with one material, as in Built-in). The terrain's tree prototypes and detail-mesh prototypes are bundle prefabs the terrain
// draws with their own materials (no renderer slot of the scene): their materials get tracked copies mapped through ShaderMap
// (MapMaterials.Apply on the prefabs, in memory only; the originals are put back when the load's materials are released),
// then the terrains refresh their prototypes. Grass-texture details draw with URP's own detail shaders.
// Called through MapHooks.Terrains after the materials step (4) of the map post-load pipeline.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public static class TerrainMap
    {
        public const string TerrainLit = "Universal Render Pipeline/Terrain/Lit";

        /// <summary>Terrains converted by the last call (reports).</summary>
        public static int LastConverted { get; private set; }

        public static void Apply(MapRealization map)
        {
            LastConverted = 0; LastPrototypes = 0;
            var s = map?.Structure;
            if (s == null) return;
            var lit = Shader.Find(TerrainLit);
            foreach (var t in s.Terrains)
            {
                if (!t) continue;
                var tmpl = t.materialTemplate;
                if (tmpl && tmpl.shader && IsUrp(tmpl.shader.name)) continue;
                Material c;
                if (tmpl && tmpl.shader && !IsTerrainShader(tmpl.shader.name) && ShaderMap.TryResolve(tmpl.shader, out _))
                {
                    c = map.Materials.Copy(tmpl);
                    MapShaderHooks.MapOne(c);
                }
                else
                {
                    if (!lit) continue;
                    c = map.Materials.Track(new Material(lit) { name = (tmpl ? tmpl.name : "terrain") + " (URP Terrain Lit)" });
                    if (tmpl)
                    {
                        // the Built-in Standard terrain's metallic / smoothness defaults have no URP counterpart: layers carry them
                        if (tmpl.HasProperty("_Color") && c.HasProperty("_BaseColor")) c.SetColor("_BaseColor", tmpl.GetColor("_Color"));
                    }
                    // per-pixel normals from the layers' normal maps when any layer has one (as the Built-in Standard terrain)
                    bool normals = false;
                    var data = t.terrainData;
                    if (data)
                        foreach (var l in data.terrainLayers)
                            if (l && l.normalMapTexture) { normals = true; break; }
                    if (normals) c.EnableKeyword("_NORMALMAP");
                }
                t.materialTemplate = c;
                LastConverted++;
            }
            // tree and detail-mesh prototypes: prefabs of the bundle drawn by the terrain with their own materials (not renderer
            // slots of the scene): their materials get tracked copies mapped like the scene's (MapMaterials.Apply on the
            // prototype prefabs, in memory only). A prefab can outlive the map (a dependency bundle, or the same bundle requested
            // again before its unload completed), so each renderer's bundle materials are recorded first and put back when this
            // load's materials are released, unless a later load wrote the renderer since; a later load starts again from the
            // recorded bundle materials, never from another load's copies.
            var protos = new List<GameObject>();
            foreach (var t in s.Terrains)
            {
                var data = t ? t.terrainData : null;
                if (!data) continue;
                foreach (var tp in data.treePrototypes) if (tp != null && tp.prefab && !protos.Contains(tp.prefab)) protos.Add(tp.prefab);
                foreach (var dp in data.detailPrototypes) if (dp != null && dp.usePrototypeMesh && dp.prototype && !protos.Contains(dp.prototype)) protos.Add(dp.prototype);
            }
            if (protos.Count > 0)
            {
                LastPrototypes = protos.Count;
                var mats = map.Materials;
                foreach (var dead in pristine.Keys.Where(r => !r).ToList()) pristine.Remove(dead);
                var touched = new List<Renderer>();
                foreach (var p in protos)
                    foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r) continue;
                        if (pristine.TryGetValue(r, out var was)) r.sharedMaterials = was.Originals;   // another load's copies are on it
                        else was = new Pristine { Originals = r.sharedMaterials };
                        was.Owner = mats;
                        pristine[r] = was;
                        touched.Add(r);
                    }
                mats.Apply(protos);
                mats.Releasing += () => Restore(mats, touched);
                foreach (var t in s.Terrains)
                    if (t && t.terrainData) { t.terrainData.RefreshPrototypes(); t.Flush(); }
            }
        }

        /// <summary>Tree / detail-mesh prototypes mapped by the last call.</summary>
        public static int LastPrototypes { get; private set; }

        /// <summary>A prototype renderer's bundle materials and the load whose copies were written on it last.</summary>
        sealed class Pristine
        {
            public Material[] Originals;
            public MapMaterials Owner;
        }

        /// <summary>The prototype renderers some load's copies are on (removed when that load's materials are released, so no
        /// bundle asset is held once no load uses it).</summary>
        static readonly Dictionary<Renderer, Pristine> pristine = new Dictionary<Renderer, Pristine>();

        /// <summary>Puts the bundle materials back on the renderers <paramref name="mats"/> wrote last (before its copies are
        /// destroyed); a renderer a later load wrote since is left to that load.</summary>
        static void Restore(MapMaterials mats, List<Renderer> touched)
        {
            foreach (var r in touched)
            {
                if (!pristine.TryGetValue(r, out var p)) continue;
                if (!r) { pristine.Remove(r); continue; }
                if (p.Owner != mats) continue;
                r.sharedMaterials = p.Originals;
                pristine.Remove(r);
            }
        }

        static bool IsUrp(string n) => n.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) || n.StartsWith("HS2Next/", StringComparison.Ordinal);

        static bool IsTerrainShader(string n) => n.StartsWith("Nature/Terrain/", StringComparison.Ordinal) || n.StartsWith("Hidden/TerrainEngine/", StringComparison.Ordinal);
    }
}
