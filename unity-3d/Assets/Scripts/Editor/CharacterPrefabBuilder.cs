#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FishShooter.Environment;
using FishShooter.Gameplay;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Builds a prefab for every character in the Galaxy Raid pay table and loads them into the FishSpawner.
    /// Menu: CashWorld > Rebuild Character Prefabs.
    ///
    /// Characters whose Meshy model is not made yet borrow a stand-in model with a colour tint.
    /// When you add the real model, put its path in GalaxyRaidPaytable.cs (Model = ...) and run the menu again.
    ///
    /// Prefab layout:  Root (FishCreature, collider, glow)  >  Pivot (faces the swim direction)  >  Model (the FBX)
    /// </summary>
    public static class CharacterPrefabBuilder
    {
        [MenuItem("CashWorld/Rebuild Character Prefabs")]
        public static void RebuildAll()
        {
            var prefabs = BuildPrefabs(out var missing);
            LoadIntoSpawner(prefabs);
            var sb = new StringBuilder($"[Galaxy Raid] Built {prefabs.Count} characters and loaded them into the FishSpawner.");
            if (missing.Count > 0) sb.Append($" Using stand-in models for: {string.Join(", ", missing)}.");
            Debug.Log(sb.ToString());
        }

        public static Dictionary<string, GameObject> BuildPrefabs(out List<string> standIns)
        {
            EnsureFolder("Assets/Prefabs", "Characters");
            EnsureFolder("Assets/Materials", "Characters");
            standIns = new List<string>();

            var result = new Dictionary<string, GameObject>();
            foreach (var c in GalaxyRaidPaytable.All)
            {
                var src = GalaxyRaidPaytable.ModelSource(c);
                if (src == null || string.IsNullOrEmpty(src.Model))
                {
                    Debug.LogWarning($"[Galaxy Raid] No model or stand-in for {c.Id}");
                    continue;
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(src.Model);
                if (model == null)
                {
                    Debug.LogWarning($"[Galaxy Raid] Model not found for {c.Id}: {src.Model}");
                    continue;
                }
                if (!c.HasOwnModel) standIns.Add(c.Name);

                Material mat = BuildMaterial(c, src);

                var root = new GameObject(c.Id);
                var pivot = new GameObject("Pivot");
                pivot.transform.SetParent(root.transform, false);

                var body = Object.Instantiate(model);
                body.name = "Model";
                body.transform.SetParent(pivot.transform, false);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = model.transform.localRotation;
                body.transform.localScale = model.transform.localScale;

                foreach (var r in body.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                foreach (var col in body.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);

                Bounds b = RendererBounds(body);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (longest > 0.0001f) body.transform.localScale *= c.Size / longest;
                b = RendererBounds(body);
                body.transform.localPosition -= pivot.transform.InverseTransformVector(b.center - root.transform.position);

                pivot.transform.localRotation = Quaternion.Euler(0f, src.Yaw, 0f);

                var sphere = root.AddComponent<SphereCollider>();
                sphere.radius = c.Size * 0.42f;

                var creature = root.AddComponent<FishCreature>();
                creature.SetCharacter(c.Id);

                var pulse = root.AddComponent<BioluminescentPulse>();
                var so = new SerializedObject(pulse);
                var glow = so.FindProperty("emissionColor");
                if (glow != null) { glow.colorValue = c.Glow * (c.IsBoss ? 0.9f : 0.5f); so.ApplyModifiedPropertiesWithoutUndo(); }

                string path = $"Assets/Prefabs/Characters/{c.Id}.prefab";
                result[c.Id] = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            return result;
        }

        public static void LoadIntoSpawner(Dictionary<string, GameObject> prefabs)
        {
            var spawner = Object.FindAnyObjectByType<FishSpawner>();
            if (spawner == null)
            {
                Debug.LogWarning("[Galaxy Raid] No FishSpawner in the open scene; prefabs were built but not assigned.");
                return;
            }

            var entries = new List<FishSpawner.SpawnEntry>();
            foreach (var c in GalaxyRaidPaytable.All)
                if (prefabs.TryGetValue(c.Id, out var p))
                    entries.Add(new FishSpawner.SpawnEntry { characterId = c.Id, prefab = p });

            Undo.RecordObject(spawner, "Load Galaxy Raid characters");
            spawner.SetRoster(entries);
            EditorUtility.SetDirty(spawner);
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
        }

        private static Material BuildMaterial(CharacterDef c, CharacterDef src)
        {
            string matPath = $"Assets/Materials/Characters/M_{c.Id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            string folder = Path.GetDirectoryName(src.Model).Replace("\\", "/");
            foreach (string f in Directory.GetFiles(folder, "*.png"))
            {
                string p = f.Replace("\\", "/");
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (tex == null) continue;
                if (p.Contains("_normal")) { FixNormalMap(p); mat.SetTexture("_BumpMap", tex); mat.EnableKeyword("_NORMALMAP"); }
                else if (p.Contains("_metallic")) mat.SetTexture("_MetallicGlossMap", tex);
                else if (p.Contains("_emission")) mat.SetTexture("_EmissionMap", tex);
                else if (!p.Contains("_roughness")) mat.SetTexture("_BaseMap", tex);
            }

            mat.SetColor("_BaseColor", c.HasOwnModel ? Color.white : c.StandInTint);
            mat.SetColor("_EmissionColor", c.Glow * (c.HasOwnModel ? 0.35f : 0.6f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void FixNormalMap(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
