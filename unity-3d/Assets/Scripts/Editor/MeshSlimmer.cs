using System.Collections.Generic;
using System.IO;
using FishShooter.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityMeshSimplifier;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Makes light copies of the very heavy Meshy models (up to 2.9 million triangles each) so the game runs
    /// smoothly and the web build is a sensible download. The original FBX files are never changed.
    ///   bosses: about 60,000 triangles, large characters about 30,000, everyone else about 15,000.
    /// The light meshes are saved in Assets/SimplifiedMeshes and swapped into the character prefabs.
    /// Menu: CashWorld > Slim character models.
    /// </summary>
    public static class MeshSlimmer
    {
        public const string Folder = "Assets/SimplifiedMeshes";
        const string CharacterPrefabs = "Assets/Prefabs/Characters";
        const string CannonSource = "Assets/Resources/Weapons/AzureThunderCannon";
        const string CannonNewHome = "Assets/Models/AzureThunderCannon";
        const string CannonPrefab = "Assets/Resources/Weapons/AzureThunderCannon/AzureThunderCannon.prefab";

        const int BossTris = 60000, LargeTris = 30000, OtherTris = 15000, CannonTris = 40000;

        [MenuItem("CashWorld/Slim character models")]
        public static void SlimFromMenu() => SlimAll(null);

        /// <summary>The light copy of a mesh, if one has been made (used by the prefab builder too).</summary>
        public static Mesh SlimFor(Mesh original)
        {
            if (original == null) return null;
            string p = SlimPath(original);
            var free = AssetDatabase.LoadAssetAtPath<Mesh>(p.Replace(".asset", "_seamfree.asset"));
            if (free != null) return free;
            var slim = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            return slim != null ? slim : original;
        }

        static string SlimPath(Mesh original)
        {
            string src = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(original));
            return $"{Folder}/{Sanitize(src)}__{Sanitize(original.name)}.asset";
        }

        static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        static void Log(string logPath, string line)
        {
            Debug.Log("[MeshSlimmer] " + line);
            if (!string.IsNullOrEmpty(logPath)) File.AppendAllText(logPath, line + "\n");
        }

        public static void SlimAll(string logPath)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "SimplifiedMeshes");

            // 1. Which meshes, and how light each one should be (a mesh shared by several characters gets the largest target)
            var targets = new Dictionary<Mesh, int>();
            var prefabPaths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { CharacterPrefabs }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (pf == null) continue;
                prefabPaths.Add(path);
                var def = GalaxyRaidPaytable.Get(pf.name);
                int target = def != null && def.IsBoss ? BossTris : def != null && def.Tier == CharacterTier.Large ? LargeTris : OtherTris;
                foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    if (m == null || AssetDatabase.GetAssetPath(m).StartsWith(Folder)) continue;
                    targets[m] = targets.TryGetValue(m, out int t) ? Mathf.Max(t, target) : target;
                }
            }

            // the cannon model (loaded at run time from Resources)
            var cannonFbx = FindFbx(CannonSource) ?? FindFbx(CannonNewHome);
            if (cannonFbx != null)
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(cannonFbx))
                    if (o is Mesh cm) targets[cm] = CannonTris;

            // 2. Make the light copies
            int made = 0;
            foreach (var kv in targets)
            {
                var original = kv.Key;
                int tris = original.triangles.Length / 3;
                string slimPath = SlimPath(original);
                if (AssetDatabase.LoadAssetAtPath<Mesh>(slimPath) != null) { Log(logPath, "kept existing " + slimPath); continue; }
                if (tris <= kv.Value * 1.2f) { Log(logPath, "small enough: " + original.name + " " + tris); continue; }
                float quality = Mathf.Clamp01(kv.Value / (float)tris);
                var t0 = System.DateTime.Now;
                var slim = Simplify(original, quality, true);
                AssetDatabase.CreateAsset(slim, slimPath);
                made++;
                Log(logPath, $"slimmed {AssetDatabase.GetAssetPath(original)} {tris:N0} -> {slim.triangles.Length / 3:N0} in {(System.DateTime.Now - t0).TotalSeconds:F0}s");
            }
            AssetDatabase.SaveAssets();

            // 3. Swap the light copies into the character prefabs
            int swapped = 0;
            foreach (var path in prefabPaths)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                bool changed = false;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var slim = SlimFor(mf.sharedMesh);
                    if (slim != null && slim != mf.sharedMesh) { mf.sharedMesh = slim; changed = true; }
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); swapped++; }
                PrefabUtility.UnloadPrefabContents(root);
            }
            Log(logPath, $"prefabs updated: {swapped}");

            // 4. Cannon: a light prefab inside Resources, and the heavy model moved out of Resources
            if (cannonFbx != null) BuildCannon(cannonFbx, logPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Log(logPath, $"DONE slim meshes made {made}");
        }

        /// <summary>Simplifies a mesh to the given share of its triangles. preserveSeams keeps texture seams intact
        /// (safer for the texture, but stops early on models whose texture is cut into many pieces).</summary>
        public static Mesh Simplify(Mesh original, float quality, bool preserveSeams)
        {
            var s = new MeshSimplifier();
            var opts = SimplificationOptions.Default;
            opts.PreserveUVSeamEdges = preserveSeams;
            opts.PreserveUVFoldoverEdges = true;
            opts.EnableSmartLink = true;
            s.SimplificationOptions = opts;
            s.Initialize(original);
            s.SimplifyMesh(Mathf.Clamp01(quality));
            var slim = s.ToMesh();
            slim.name = original.name + "_slim";
            slim.RecalculateBounds();
            MeshUtility.Optimize(slim);
            return slim;
        }

        /// <summary>Second pass for meshes still above maxTris: re-simplify from the original without seam protection,
        /// saved next to the first version as *_seamfree.asset (the prefabs are not changed). Returns a report.</summary>
        public static string SeamFreePass(int maxTris, int target)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("_seamfree.asset")) continue;
                var slim = AssetDatabase.LoadAssetAtPath<Mesh>(p);
                if (slim == null || slim.triangles.Length / 3 <= maxTris) continue;
                // find the original mesh by name
                string baseName = Path.GetFileNameWithoutExtension(p);
                string fbxName = baseName.Substring(0, baseName.IndexOf("__"));
                string meshName = baseName.Substring(baseName.IndexOf("__") + 2);   // CreateAsset renames the mesh after its file
                Mesh original = null;
                foreach (var fg in AssetDatabase.FindAssets(fbxName + " t:Model"))
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(fg)))
                        if (o is Mesh om && Sanitize(om.name) == meshName) original = om;
                if (original == null) { sb.AppendLine("no original for " + p); continue; }
                var free = Simplify(original, target / (float)(original.triangles.Length / 3), false);
                string outPath = p.Replace(".asset", "_seamfree.asset");
                AssetDatabase.DeleteAsset(outPath);
                AssetDatabase.CreateAsset(free, outPath);
                sb.AppendLine($"{fbxName}: {slim.triangles.Length / 3:N0} -> {free.triangles.Length / 3:N0}");
            }
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        /// <summary>Uses the *_seamfree meshes in the character prefabs (after they have been checked by eye).</summary>
        public static string UseSeamFree()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { CharacterPrefabs, "Assets/Resources/Weapons" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                bool changed = false;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    string mp = AssetDatabase.GetAssetPath(mf.sharedMesh);
                    if (!mp.StartsWith(Folder) || mp.EndsWith("_seamfree.asset")) continue;
                    var free = AssetDatabase.LoadAssetAtPath<Mesh>(mp.Replace(".asset", "_seamfree.asset"));
                    if (free != null) { mf.sharedMesh = free; changed = true; }
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); n++; }
                PrefabUtility.UnloadPrefabContents(root);
            }
            return "prefabs switched to seam-free meshes: " + n;
        }

        static string FindFbx(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        static void BuildCannon(string fbxPath, string logPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) return;
            var inst = (GameObject)Object.Instantiate(model);
            inst.name = "AzureThunderCannon";
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true)) mf.sharedMesh = SlimFor(mf.sharedMesh);
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Weapons/AzureThunderCannon"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources/Weapons")) AssetDatabase.CreateFolder("Assets/Resources", "Weapons");
                AssetDatabase.CreateFolder("Assets/Resources/Weapons", "AzureThunderCannon");
            }
            PrefabUtility.SaveAsPrefabAsset(inst, CannonPrefab);
            Object.DestroyImmediate(inst);
            Log(logPath, "cannon prefab saved: " + CannonPrefab);

            // move the heavy FBX and its textures out of Resources (Unity ships everything in Resources)
            if (fbxPath.StartsWith(CannonSource))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
                if (!AssetDatabase.IsValidFolder(CannonNewHome)) AssetDatabase.CreateFolder("Assets/Models", "AzureThunderCannon");
                foreach (var g in AssetDatabase.FindAssets("", new[] { CannonSource }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (p == CannonPrefab || AssetDatabase.IsValidFolder(p)) continue;
                    string err = AssetDatabase.MoveAsset(p, CannonNewHome + "/" + Path.GetFileName(p));
                    Log(logPath, "moved " + Path.GetFileName(p) + (string.IsNullOrEmpty(err) ? "" : " ERROR " + err));
                }
            }
        }
    }
}
