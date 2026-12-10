#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FishShooter.Environment;
using FishShooter.Gameplay;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Builds a clean prefab for every Meshy character in Assets/characters and loads them into the FishSpawner.
    /// Menu: CashWorld > Rebuild Character Prefabs.
    ///
    /// Each prefab is:  Root (FishCreature, collider, glow)  >  Pivot (faces the swim direction)  >  Model (the FBX)
    /// so the movement script can turn the root freely without breaking the model's import rotation or scale.
    ///
    /// To change a character's points, size or speed, edit the table below and run the menu item again.
    /// </summary>
    public static class CharacterPrefabBuilder
    {
        public struct Character
        {
            public string Name;
            public string Model;      // path to the .fbx
            public float Size;        // longest side in world units on screen
            public float Yaw;         // turns the model so it faces the swim direction
            public int Points;        // payout multiplier: points won = bet x Points
            public float Health;
            public float Speed;
            public bool Boss;
            public float Weight;      // spawn chance (higher = more common)
            public Color Glow;
        }

        private const string C = "Assets/characters/";

        public static readonly Character[] Roster =
        {
            // ---- Bosses ----
            new Character { Name = "CosmicSpaceship",  Model = C + "Meshy_AI_Cosmic_Spaceship_Card_0906010451_texture_fbx/Meshy_AI_Cosmic_Spaceship_Card_0906010451_texture.fbx", Size = 4.6f, Yaw = -90f,  Points = 75, Health = 450f, Speed = 2.6f, Boss = true,  Weight = 0.05f, Glow = new Color(1.0f, 0.85f, 0.3f) * 2.6f },
            new Character { Name = "StarDragon",       Model = C + "Meshy_AI_Star_Dragon_0906011043_texture_fbx/Meshy_AI_Star_Dragon_0906011043_texture.fbx",                 Size = 5.6f, Yaw = 0f,   Points = 50, Health = 350f, Speed = 2.4f, Boss = true,  Weight = 0.08f, Glow = new Color(0.9f, 0.7f, 0.1f) * 2.8f },
            new Character { Name = "GalaxyWhale",      Model = C + "Meshy_AI_Galaxy_Whale_0906011034_texture_fbx/Meshy_AI_Galaxy_Whale_0906011034_texture.fbx",               Size = 6.0f, Yaw = 0f,   Points = 40, Health = 280f, Speed = 2.0f, Boss = true,  Weight = 0.10f, Glow = new Color(0.4f, 0.2f, 1.0f) * 2.5f },
            new Character { Name = "Astronaut",        Model = C + "Meshy_AI_Astronaut_0906010908_texture_fbx/Meshy_AI_Astronaut_0906010908_texture.fbx",                     Size = 3.4f, Yaw = 90f,  Points = 35, Health = 240f, Speed = 2.2f, Boss = true,  Weight = 0.11f, Glow = new Color(0.8f, 0.9f, 1.0f) * 2.2f },
            new Character { Name = "StarShark",        Model = C + "Meshy_AI_Star_Shark_0906011013_texture_fbx 2/Meshy_AI_Star_Shark_0906011013_texture.fbx",                 Size = 4.8f, Yaw = 0f,   Points = 30, Health = 220f, Speed = 3.0f, Boss = true,  Weight = 0.12f, Glow = new Color(0.1f, 0.6f, 1.0f) * 2.4f },
            // ---- Mid value ----
            new Character { Name = "CosmicOrca",       Model = C + "Meshy_AI_Cosmic_Orca_0906002423_texture_fbx/Meshy_AI_Cosmic_Orca_0906002423_texture.fbx",                 Size = 4.0f, Yaw = 0f,   Points = 25, Health = 170f, Speed = 3.2f, Boss = false, Weight = 0.15f, Glow = new Color(0.2f, 0.9f, 1.0f) * 2.0f },
            new Character { Name = "LunarRay",         Model = C + "Meshy_AI_Lunar_Ray_0906010936_texture_fbx/Meshy_AI_Lunar_Ray_0906010936_texture.fbx",                     Size = 3.8f, Yaw = 0f,   Points = 20, Health = 140f, Speed = 3.0f, Boss = false, Weight = 0.20f, Glow = new Color(0.6f, 0.3f, 1.0f) * 2.2f },
            new Character { Name = "SpaceFlamingo",    Model = C + "starfish/Meshy_AI_Space_Flamingo_0906010925_texture_fbx/Meshy_AI_Space_Flamingo_0906010925_texture.fbx", Size = 3.2f, Yaw = 0f,  Points = 18, Health = 120f, Speed = 3.0f, Boss = false, Weight = 0.22f, Glow = new Color(1.0f, 0.4f, 0.8f) * 2.2f },
            new Character { Name = "NebulaTurtle",     Model = C + "Meshy_AI_Nebula_Turtle_0906011022_texture_fbx/Meshy_AI_Nebula_Turtle_0906011022_texture.fbx",             Size = 3.4f, Yaw = 0f,   Points = 15, Health = 110f, Speed = 2.5f, Boss = false, Weight = 0.25f, Glow = new Color(0.1f, 1.0f, 0.7f) * 2.0f },
            new Character { Name = "ConstellationFish",Model = C + "Meshy_AI_Constellation_Fish_0906002945_texture_fbx/Meshy_AI_Constellation_Fish_0906002945_texture.fbx",   Size = 3.0f, Yaw = 0f,   Points = 12, Health = 80f,  Speed = 3.4f, Boss = false, Weight = 0.30f, Glow = new Color(0.3f, 0.8f, 1.0f) * 2.5f },
            // ---- Small fry ----
            new Character { Name = "PurpleStarfish",   Model = C + "Meshy_AI_Purple_Starfish_0906010443_texture_fbx/Meshy_AI_Purple_Starfish_0906010443_texture.fbx",         Size = 2.6f, Yaw = 90f,  Points = 10, Health = 65f,  Speed = 2.8f, Boss = false, Weight = 0.35f, Glow = new Color(0.8f, 0.2f, 0.9f) * 2.2f },
            new Character { Name = "MoonPuffer",       Model = C + "Meshy_AI_Moon_Puffer_0906010135_texture_fbx/Meshy_AI_Moon_Puffer_0906010135_texture.fbx",                 Size = 2.6f, Yaw = 90f,  Points = 8,  Health = 50f,  Speed = 3.6f, Boss = false, Weight = 0.40f, Glow = new Color(1.0f, 0.8f, 0.2f) * 2.2f },
            new Character { Name = "CosmicSeahorse",   Model = C + "Meshy_AI_Cosmic_Seahorse_0906010411_texture_fbx/Meshy_AI_Cosmic_Seahorse_0906010411_texture.fbx",         Size = 3.0f, Yaw = 0f,  Points = 6,  Health = 40f,  Speed = 3.8f, Boss = false, Weight = 0.45f, Glow = new Color(0.2f, 1.0f, 0.9f) * 2.0f },
            new Character { Name = "MeteorFish",       Model = C + "Meshy_AI_Meteor_Fish_0906002442_texture_fbx/Meshy_AI_Meteor_Fish_0906002442_texture.fbx",                 Size = 2.4f, Yaw = 0f,   Points = 5,  Health = 30f,  Speed = 4.2f, Boss = false, Weight = 0.50f, Glow = new Color(1.0f, 0.4f, 0.1f) * 2.4f },
            new Character { Name = "StarJelly",        Model = C + "Meshy_AI_Star_Jelly_0906010511_texture_fbx/Meshy_AI_Star_Jelly_0906010511_texture.fbx",                   Size = 2.4f, Yaw = 90f,  Points = 4,  Health = 25f,  Speed = 3.8f, Boss = false, Weight = 0.55f, Glow = new Color(0.9f, 0.2f, 1.0f) * 2.8f },
            new Character { Name = "RocketFish",       Model = C + "Meshy_AI_Rocket_Fish_0906010223_texture_fbx/Meshy_AI_Rocket_Fish_0906010223_texture.fbx",                 Size = 2.2f, Yaw = -90f,   Points = 2,  Health = 15f,  Speed = 4.8f, Boss = false, Weight = 0.70f, Glow = new Color(1.0f, 0.3f, 0.2f) * 2.5f },
        };

        [MenuItem("CashWorld/Rebuild Character Prefabs")]
        public static void RebuildAll()
        {
            var prefabs = BuildPrefabs();
            LoadIntoSpawner(prefabs);
            Debug.Log($"[CashWorld] Rebuilt {prefabs.Count} character prefabs and loaded them into the FishSpawner.");
        }

        public static Dictionary<string, GameObject> BuildPrefabs()
        {
            EnsureFolder("Assets/Prefabs", "Characters");
            EnsureFolder("Assets/Materials", "Characters");

            var result = new Dictionary<string, GameObject>();
            foreach (var c in Roster)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(c.Model);
                if (model == null)
                {
                    Debug.LogWarning($"[CashWorld] Model not found for {c.Name}: {c.Model}");
                    continue;
                }

                Material mat = BuildMaterial(c);

                var root = new GameObject(c.Name);
                var pivot = new GameObject("Pivot");
                pivot.transform.SetParent(root.transform, false);

                var body = Object.Instantiate(model);
                body.name = "Model";
                body.transform.SetParent(pivot.transform, false);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = model.transform.localRotation; // keep the FBX's own up-axis fix
                body.transform.localScale = model.transform.localScale;       // keep the FBX's own unit scale

                foreach (var r in body.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                foreach (var col in body.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);

                // Scale so the longest side matches the target size, then centre on the root.
                Bounds b = RendererBounds(body);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (longest > 0.0001f) body.transform.localScale *= c.Size / longest;
                b = RendererBounds(body);
                body.transform.localPosition -= pivot.transform.InverseTransformVector(b.center - root.transform.position);

                pivot.transform.localRotation = Quaternion.Euler(0f, c.Yaw, 0f);

                var sphere = root.AddComponent<SphereCollider>();
                sphere.radius = c.Size * 0.42f;

                var creature = root.AddComponent<FishCreature>();
                creature.Setup(c.Name, c.Points, c.Health, c.Boss, c.Glow);

                var pulse = root.AddComponent<BioluminescentPulse>();
                var so = new SerializedObject(pulse);
                var glow = so.FindProperty("emissionColor");
                if (glow != null) { glow.colorValue = c.Glow * 0.5f; so.ApplyModifiedPropertiesWithoutUndo(); }

                string path = $"Assets/Prefabs/Characters/{c.Name}.prefab";
                result[c.Name] = PrefabUtility.SaveAsPrefabAsset(root, path);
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
                Debug.LogWarning("[CashWorld] No FishSpawner in the open scene; prefabs were built but not assigned.");
                return;
            }

            var configs = new List<FishSpawner.FishSpawnConfig>();
            foreach (var c in Roster)
            {
                if (!prefabs.TryGetValue(c.Name, out var prefab)) continue;
                configs.Add(new FishSpawner.FishSpawnConfig
                {
                    speciesName = c.Name,
                    prefab = prefab,
                    multiplier = c.Points,
                    health = c.Health,
                    speed = c.Speed,
                    isBoss = c.Boss,
                    popupColor = c.Glow / Mathf.Max(1f, c.Glow.maxColorComponent),
                    spawnWeight = c.Weight,
                });
            }

            Undo.RecordObject(spawner, "Load CashWorld characters");
            spawner.SetConfigs(configs);

            // Start and finish paths fully off-screen so big characters swim in and out smoothly.
            var so = new SerializedObject(spawner);
            so.FindProperty("xMin").floatValue = -22f;
            so.FindProperty("xMax").floatValue = 22f;
            so.FindProperty("yMin").floatValue = -5f;
            so.FindProperty("yMax").floatValue = 10f;
            so.FindProperty("zMin").floatValue = -1.5f;
            so.FindProperty("zMax").floatValue = 1.5f;
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(spawner);
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
        }

        private static Material BuildMaterial(Character c)
        {
            string matPath = $"Assets/Materials/Characters/M_{c.Name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            string folder = Path.GetDirectoryName(c.Model).Replace("\\", "/");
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

            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_EmissionColor", c.Glow * 0.35f);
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
