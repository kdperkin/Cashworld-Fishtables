using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FishShooter.Environment;
using FishShooter.Gameplay;
using FishShooter.Audio;
using FishShooter.UI;

namespace FishShooter.Editor
{
    public static class SpaceUnderwaterSceneBuilder
    {
        [MenuItem("Tools/Build Space Underwater Scene")]
        public static void BuildScene()
        {
            SetupFolders();
            FixTextureImportSettings();
            var characterPrefabs = CreateCharacterMaterialsAndPrefabs();
            PopulateScene(characterPrefabs);
            Debug.Log("<color=cyan><b>[FishShooter]</b> Top-Down Arcade Fish Shooter Game Scene successfully constructed!</color>");
        }

        private static void SetupFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Characters")) AssetDatabase.CreateFolder("Assets/Materials", "Characters");
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Environment")) AssetDatabase.CreateFolder("Assets/Materials", "Environment");
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Cannon")) AssetDatabase.CreateFolder("Assets/Materials", "Cannon");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Characters")) AssetDatabase.CreateFolder("Assets/Prefabs", "Characters");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Environment")) AssetDatabase.CreateFolder("Assets/Prefabs", "Environment");
        }

        private static void FixTextureImportSettings()
        {
            if (!AssetDatabase.IsValidFolder("Assets/characters")) return;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/characters" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool modified = false;
                if (path.Contains("_normal"))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        modified = true;
                    }
                }
                else
                {
                    if (importer.textureType != TextureImporterType.Default)
                    {
                        importer.textureType = TextureImporterType.Default;
                        modified = true;
                    }
                }

                if (modified)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        public struct CharacterAssetInfo
        {
            public string Name;
            public string FolderPath;
            public string ModelFileName;
            public Vector3 BaseScale;
            public Color EmissionTint;
            public int Multiplier;
            public float Health;
            public float Speed;
            public bool IsBoss;
            public float SpawnWeight;
        }

        private static readonly List<CharacterAssetInfo> CharacterList = new List<CharacterAssetInfo>
        {
            // Bosses
            new CharacterAssetInfo { Name = "StarDragon", FolderPath = "Assets/characters/Meshy_AI_Star_Dragon_0906011043_texture_fbx", ModelFileName = "Meshy_AI_Star_Dragon_0906011043_texture.fbx", BaseScale = Vector3.one * 1.8f, EmissionTint = new Color(0.9f, 0.7f, 0.1f) * 2.8f, Multiplier = 50, Health = 350f, Speed = 2.4f, IsBoss = true, SpawnWeight = 0.08f },
            new CharacterAssetInfo { Name = "GalaxyWhale", FolderPath = "Assets/characters/Meshy_AI_Galaxy_Whale_0906011034_texture_fbx", ModelFileName = "Meshy_AI_Galaxy_Whale_0906011034_texture.fbx", BaseScale = Vector3.one * 2.6f, EmissionTint = new Color(0.4f, 0.2f, 1.0f) * 2.5f, Multiplier = 40, Health = 280f, Speed = 2.0f, IsBoss = true, SpawnWeight = 0.10f },
            new CharacterAssetInfo { Name = "StarShark", FolderPath = "Assets/characters/Meshy_AI_Star_Shark_0906011013_texture_fbx 2", ModelFileName = "Meshy_AI_Star_Shark_0906011013_texture.fbx", BaseScale = Vector3.one * 1.6f, EmissionTint = new Color(0.1f, 0.6f, 1.0f) * 2.4f, Multiplier = 30, Health = 220f, Speed = 3.0f, IsBoss = true, SpawnWeight = 0.12f },

            // High tier
            new CharacterAssetInfo { Name = "CosmicOrca", FolderPath = "Assets/characters/Meshy_AI_Cosmic_Orca_0906002423_texture_fbx", ModelFileName = "Meshy_AI_Cosmic_Orca_0906002423_texture.fbx", BaseScale = Vector3.one * 1.4f, EmissionTint = new Color(0.2f, 0.9f, 1.0f) * 2.0f, Multiplier = 25, Health = 170f, Speed = 3.2f, IsBoss = false, SpawnWeight = 0.15f },
            new CharacterAssetInfo { Name = "LunarRay", FolderPath = "Assets/characters/Meshy_AI_Lunar_Ray_0906010936_texture_fbx", ModelFileName = "Meshy_AI_Lunar_Ray_0906010936_texture.fbx", BaseScale = Vector3.one * 1.5f, EmissionTint = new Color(0.6f, 0.3f, 1.0f) * 2.2f, Multiplier = 20, Health = 140f, Speed = 3.0f, IsBoss = false, SpawnWeight = 0.20f },
            new CharacterAssetInfo { Name = "NebulaTurtle", FolderPath = "Assets/characters/Meshy_AI_Nebula_Turtle_0906011022_texture_fbx", ModelFileName = "Meshy_AI_Nebula_Turtle_0906011022_texture.fbx", BaseScale = Vector3.one * 1.2f, EmissionTint = new Color(0.1f, 1.0f, 0.7f) * 2.0f, Multiplier = 15, Health = 110f, Speed = 2.5f, IsBoss = false, SpawnWeight = 0.25f },
            new CharacterAssetInfo { Name = "ConstellationFish", FolderPath = "Assets/characters/Meshy_AI_Constellation_Fish_0906002945_texture_fbx", ModelFileName = "Meshy_AI_Constellation_Fish_0906002945_texture.fbx", BaseScale = Vector3.one * 1.1f, EmissionTint = new Color(0.3f, 0.8f, 1.0f) * 2.5f, Multiplier = 12, Health = 80f, Speed = 3.4f, IsBoss = false, SpawnWeight = 0.30f },
            new CharacterAssetInfo { Name = "PurpleStarfish", FolderPath = "Assets/characters/Meshy_AI_Purple_Starfish_0906010443_texture_fbx", ModelFileName = "Meshy_AI_Purple_Starfish_0906010443_texture.fbx", BaseScale = Vector3.one * 1.0f, EmissionTint = new Color(0.8f, 0.2f, 0.9f) * 2.2f, Multiplier = 10, Health = 65f, Speed = 2.8f, IsBoss = false, SpawnWeight = 0.35f },

            // Small & Fast
            new CharacterAssetInfo { Name = "MoonPuffer", FolderPath = "Assets/characters/Meshy_AI_Moon_Puffer_0906010135_texture_fbx", ModelFileName = "Meshy_AI_Moon_Puffer_0906010135_texture.fbx", BaseScale = Vector3.one * 1.0f, EmissionTint = new Color(1.0f, 0.8f, 0.2f) * 2.2f, Multiplier = 8, Health = 50f, Speed = 3.6f, IsBoss = false, SpawnWeight = 0.40f },
            new CharacterAssetInfo { Name = "CosmicSeahorse", FolderPath = "Assets/characters/Meshy_AI_Cosmic_Seahorse_0906010411_texture_fbx", ModelFileName = "Meshy_AI_Cosmic_Seahorse_0906010411_texture.fbx", BaseScale = Vector3.one * 0.95f, EmissionTint = new Color(0.2f, 1.0f, 0.9f) * 2.0f, Multiplier = 6, Health = 40f, Speed = 3.8f, IsBoss = false, SpawnWeight = 0.45f },
            new CharacterAssetInfo { Name = "MeteorFish", FolderPath = "Assets/characters/Meshy_AI_Meteor_Fish_0906002442_texture_fbx", ModelFileName = "Meshy_AI_Meteor_Fish_0906002442_texture.fbx", BaseScale = Vector3.one * 0.9f, EmissionTint = new Color(1.0f, 0.4f, 0.1f) * 2.4f, Multiplier = 5, Health = 30f, Speed = 4.2f, IsBoss = false, SpawnWeight = 0.50f },
            new CharacterAssetInfo { Name = "StarJelly", FolderPath = "Assets/characters/Meshy_AI_Star_Jelly_0906010511_texture_fbx", ModelFileName = "Meshy_AI_Star_Jelly_0906010511_texture.fbx", BaseScale = Vector3.one * 0.95f, EmissionTint = new Color(0.9f, 0.2f, 1.0f) * 2.8f, Multiplier = 4, Health = 25f, Speed = 3.8f, IsBoss = false, SpawnWeight = 0.55f },
            new CharacterAssetInfo { Name = "RocketFish", FolderPath = "Assets/characters/Meshy_AI_Rocket_Fish_0906010223_texture_fbx", ModelFileName = "Meshy_AI_Rocket_Fish_0906010223_texture.fbx", BaseScale = Vector3.one * 0.85f, EmissionTint = new Color(1.0f, 0.3f, 0.2f) * 2.5f, Multiplier = 2, Health = 15f, Speed = 4.8f, IsBoss = false, SpawnWeight = 0.70f }
        };

        public static Dictionary<string, GameObject> CreateCharacterMaterialsAndPrefabs()
        {
            var dict = new Dictionary<string, GameObject>();
            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            foreach (var info in CharacterList)
            {
                string modelPath = Path.Combine(info.FolderPath, info.ModelFileName);
                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (modelAsset == null)
                {
                    Debug.LogWarning($"Could not find model asset at {modelPath}");
                    continue;
                }

                // Create Material
                string matPath = $"Assets/Materials/Characters/M_{info.Name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLitShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }

                // Load Textures
                if (Directory.Exists(info.FolderPath))
                {
                    string[] files = Directory.GetFiles(info.FolderPath, "*.png");
                    Texture2D albedo = null, normal = null, metallic = null, emission = null;

                    foreach (string f in files)
                    {
                        string unityPath = f.Replace("\\", "/");
                        if (unityPath.Contains("_normal")) normal = AssetDatabase.LoadAssetAtPath<Texture2D>(unityPath);
                        else if (unityPath.Contains("_metallic")) metallic = AssetDatabase.LoadAssetAtPath<Texture2D>(unityPath);
                        else if (unityPath.Contains("_emission")) emission = AssetDatabase.LoadAssetAtPath<Texture2D>(unityPath);
                        else if (unityPath.EndsWith("_texture.png") || (!unityPath.Contains("_normal") && !unityPath.Contains("_metallic") && !unityPath.Contains("_roughness") && !unityPath.Contains("_emission")))
                        {
                            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(unityPath);
                        }
                    }

                    if (albedo != null) mat.SetTexture("_BaseMap", albedo);
                    if (normal != null)
                    {
                        mat.SetTexture("_BumpMap", normal);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (metallic != null) mat.SetTexture("_MetallicGlossMap", metallic);
                    if (emission != null)
                    {
                        mat.SetTexture("_EmissionMap", emission);
                        mat.SetColor("_EmissionColor", info.EmissionTint);
                        mat.EnableKeyword("_EMISSION");
                    }
                    else
                    {
                        mat.SetColor("_EmissionColor", info.EmissionTint * 0.4f);
                        mat.EnableKeyword("_EMISSION");
                    }
                }

                mat.SetFloat("_Smoothness", 0.65f);
                EditorUtility.SetDirty(mat);

                // Create Prefab Instance
                GameObject instance = Object.Instantiate(modelAsset);
                instance.name = info.Name;
                instance.transform.localScale = info.BaseScale;

                // Apply material to all child renderers
                var renderers = instance.GetComponentsInChildren<Renderer>();
                foreach (var rend in renderers)
                {
                    rend.sharedMaterial = mat;
                }

                // Add Collider if not present
                if (instance.GetComponentInChildren<Collider>() == null)
                {
                    var col = instance.AddComponent<SphereCollider>();
                    col.radius = 1.0f;
                }

                var creature = instance.AddComponent<FishCreature>();
                creature.Setup(info.Name, info.Multiplier, info.Health, info.IsBoss, info.EmissionTint);

                var pulse = instance.AddComponent<BioluminescentPulse>();

                string prefabPath = $"Assets/Prefabs/Characters/{info.Name}.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);

                dict[info.Name] = prefab;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return dict;
        }

        private static void PopulateScene(Dictionary<string, GameObject> prefabs)
        {
            var scene = EditorSceneManager.GetActiveScene();
            
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                Object.DestroyImmediate(root);
            }

            // 1. Angled Arcade Camera Setup (3D perspective looking into the playfield)
            var cameraObj = new GameObject("Main Camera");
            cameraObj.tag = "MainCamera";
            var cam = cameraObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            cam.orthographic = false;
            cameraObj.AddComponent<AudioListener>();

            var cameraData = cameraObj.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraObj.transform.position = new Vector3(0f, 3.5f, -17f);
            cameraObj.transform.rotation = Quaternion.Euler(4f, 0f, 0f);

            // Assign Skybox
            var skyboxMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/GalaxyBox2/Resources/Skybox2_5/Skybox2_5.mat");
            if (skyboxMat != null)
            {
                RenderSettings.skybox = skyboxMat;
                DynamicGI.UpdateEnvironment();
            }

            // 2. Cosmic Directional & Accent Lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.12f, 0.28f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.10f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.05f, 0.08f);

            var dirLightObj = new GameObject("Cosmic Top Sunlight");
            var dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.4f, 0.85f, 1.0f);
            dirLight.intensity = 1.3f;
            dirLight.shadows = LightShadows.Soft;
            dirLightObj.transform.rotation = Quaternion.Euler(45f, -25f, 0f);

            var rimLightObj = new GameObject("Abyss Nebula Rim Light");
            var rimLight = rimLightObj.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.85f, 0.3f, 0.95f);
            rimLight.intensity = 0.75f;
            rimLightObj.transform.rotation = Quaternion.Euler(-35f, 145f, 0f);

            // 3. Post Processing Volume
            var volumeObj = new GameObject("Post Process Volume");
            var volume = volumeObj.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/Settings/SpaceUnderwaterProfile.asset");

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 1.8f;
            bloom.threshold.value = 0.8f;
            bloom.scatter.value = 0.7f;
            bloom.tint.value = new Color(0.75f, 0.95f, 1.0f);

            var colorAdjust = profile.Add<ColorAdjustments>(true);
            colorAdjust.postExposure.value = 0.25f;
            colorAdjust.contrast.value = 20f;
            colorAdjust.saturation.value = 24f;
            colorAdjust.colorFilter.value = new Color(0.9f, 0.98f, 1.0f);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.value = TonemappingMode.ACES;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.35f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = new Color(0.01f, 0.02f, 0.06f);

            var chromatic = profile.Add<ChromaticAberration>(true);
            chromatic.intensity.value = 0.15f;
            volume.profile = profile;

            // 4. Environment: Seabed, Crystal Reefs & Stardust
            var envRoot = new GameObject("Environment_SpaceUnderwater");

            // Cosmic Seabed plane behind gameplay plane
            var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            seabed.name = "Cosmic Seabed";
            seabed.transform.parent = envRoot.transform;
            seabed.transform.position = new Vector3(0f, -6f, 40f);
            seabed.transform.localScale = new Vector3(30f, 1f, 30f);

            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material seabedMat = new Material(urpLitShader);
            seabedMat.name = "M_CosmicSeabed";
            seabedMat.SetColor("_BaseColor", new Color(0.02f, 0.05f, 0.12f));
            seabedMat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(seabedMat, "Assets/Materials/Environment/M_CosmicSeabed.mat");
            seabed.GetComponent<Renderer>().sharedMaterial = seabedMat;

            // Crystals around corners/edges
            Material crystalMat = new Material(urpLitShader);
            crystalMat.name = "M_CosmicCrystalReef";
            crystalMat.SetColor("_BaseColor", new Color(0.1f, 0.4f, 0.8f));
            crystalMat.SetColor("_EmissionColor", new Color(0.2f, 0.85f, 1.0f) * 2.5f);
            crystalMat.EnableKeyword("_EMISSION");
            crystalMat.SetFloat("_Smoothness", 0.9f);
            AssetDatabase.CreateAsset(crystalMat, "Assets/Materials/Environment/M_CosmicCrystalReef.mat");

            Material magentaCrystalMat = new Material(urpLitShader);
            magentaCrystalMat.name = "M_CosmicMagentaCrystal";
            magentaCrystalMat.SetColor("_BaseColor", new Color(0.6f, 0.1f, 0.7f));
            magentaCrystalMat.SetColor("_EmissionColor", new Color(0.9f, 0.2f, 1.0f) * 2.2f);
            magentaCrystalMat.EnableKeyword("_EMISSION");
            magentaCrystalMat.SetFloat("_Smoothness", 0.9f);
            AssetDatabase.CreateAsset(magentaCrystalMat, "Assets/Materials/Environment/M_CosmicMagentaCrystal.mat");

            var crystalParent = new GameObject("Crystal_Reefs");
            crystalParent.transform.parent = envRoot.transform;

            Vector3[] reefPositions = new Vector3[]
            {
                new Vector3(-14f, -5.5f, 14f),
                new Vector3(-11f, -5.8f, 22f),
                new Vector3(-16f, -5.2f, 30f),
                new Vector3(12f, -5.6f, 16f),
                new Vector3(15f, -5.3f, 24f),
                new Vector3(10f, -5.7f, 32f)
            };

            for (int i = 0; i < reefPositions.Length; i++)
            {
                var crystal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                crystal.name = $"Crystal_Pillar_{i + 1}";
                crystal.transform.parent = crystalParent.transform;
                crystal.transform.position = reefPositions[i];
                float ch = Random.Range(2.5f, 5.5f);
                float cw = Random.Range(0.6f, 1.4f);
                crystal.transform.localScale = new Vector3(cw, ch, cw);
                crystal.transform.rotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
                crystal.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? crystalMat : magentaCrystalMat;

                var pLight = crystal.AddComponent<Light>();
                pLight.type = LightType.Point;
                pLight.color = (i % 2 == 0) ? new Color(0.2f, 0.8f, 1f) : new Color(0.9f, 0.2f, 1f);
                pLight.range = 10f;
                pLight.intensity = 1.8f;
            }

            CreateCosmicParticles(envRoot.transform);

            // 5. Core Game Managers
            var gmObj = new GameObject("GameManager");
            gmObj.AddComponent<GameManager>();

            var smObj = new GameObject("SoundManager");
            smObj.AddComponent<SoundManager>();

            // 6. Fish Spawner
            var spawnerObj = new GameObject("FishSpawner");
            var spawner = spawnerObj.AddComponent<FishSpawner>();
            var spawnConfigs = new List<FishSpawner.FishSpawnConfig>();

            foreach (var info in CharacterList)
            {
                if (prefabs.TryGetValue(info.Name, out var p) && p != null)
                {
                    spawnConfigs.Add(new FishSpawner.FishSpawnConfig
                    {
                        speciesName = info.Name,
                        prefab = p,
                        multiplier = info.Multiplier,
                        health = info.Health,
                        speed = info.Speed,
                        isBoss = info.IsBoss,
                        popupColor = info.EmissionTint,
                        spawnWeight = info.SpawnWeight
                    });
                }
            }
            spawner.SetConfigs(spawnConfigs);

            // 7. Player Turret Cannon (Positioned at bottom center pointing up)
            CreatePlayerCannon();

            // 8. Full Arcade Game HUD
            CreateGameHUD();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void CreatePlayerCannon()
        {
            var cannonRoot = new GameObject("PlayerTurretCannon");
            cannonRoot.transform.position = new Vector3(0f, -9.5f, 0f);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            
            Material cannonBaseMat = new Material(urpLit);
            cannonBaseMat.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.22f));
            cannonBaseMat.SetFloat("_Metallic", 0.9f);
            cannonBaseMat.SetFloat("_Smoothness", 0.8f);
            cannonBaseMat.SetColor("_EmissionColor", new Color(0.1f, 0.4f, 0.8f) * 1.5f);
            cannonBaseMat.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(cannonBaseMat, "Assets/Materials/Cannon/M_CannonBase.mat");

            Material cannonGlowMat = new Material(urpLit);
            cannonGlowMat.SetColor("_BaseColor", new Color(0.1f, 0.8f, 1.0f));
            cannonGlowMat.SetColor("_EmissionColor", new Color(0.2f, 1.0f, 1.8f) * 3.5f);
            cannonGlowMat.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(cannonGlowMat, "Assets/Materials/Cannon/M_CannonGlow.mat");

            Material goldRimMat = new Material(urpLit);
            goldRimMat.SetColor("_BaseColor", new Color(1.0f, 0.8f, 0.2f));
            goldRimMat.SetFloat("_Metallic", 0.95f);
            goldRimMat.SetFloat("_Smoothness", 0.85f);
            goldRimMat.SetColor("_EmissionColor", new Color(1.0f, 0.7f, 0.1f) * 2.0f);
            goldRimMat.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(goldRimMat, "Assets/Materials/Cannon/M_GoldRim.mat");

            // Base platform
            var baseCylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCylinder.name = "TurretBase";
            baseCylinder.transform.parent = cannonRoot.transform;
            baseCylinder.transform.localPosition = Vector3.zero;
            baseCylinder.transform.localScale = new Vector3(2.8f, 0.4f, 2.8f);
            baseCylinder.GetComponent<Renderer>().sharedMaterial = goldRimMat;

            // Turret Pivot & Barrel (faces forward into the playfield)
            var pivot = new GameObject("TurretPivot");
            pivot.transform.parent = cannonRoot.transform;
            pivot.transform.localPosition = new Vector3(0f, 0.6f, 0f);

            var turretHousing = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            turretHousing.name = "Housing";
            turretHousing.transform.parent = pivot.transform;
            turretHousing.transform.localPosition = Vector3.zero;
            turretHousing.transform.localScale = new Vector3(1.7f, 1.3f, 1.7f);
            turretHousing.GetComponent<Renderer>().sharedMaterial = cannonBaseMat;

            var barrelObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrelObj.name = "Barrel";
            barrelObj.transform.parent = pivot.transform;
            barrelObj.transform.localPosition = new Vector3(0f, 0.1f, 1.3f);
            barrelObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrelObj.transform.localScale = new Vector3(0.55f, 1.1f, 0.55f);
            barrelObj.GetComponent<Renderer>().sharedMaterial = cannonBaseMat;

            var muzzleRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            muzzleRing.name = "MuzzleGlowRing";
            muzzleRing.transform.parent = barrelObj.transform;
            muzzleRing.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            muzzleRing.transform.localScale = new Vector3(1.25f, 0.18f, 1.25f);
            muzzleRing.GetComponent<Renderer>().sharedMaterial = cannonGlowMat;

            var firePoint = new GameObject("FirePoint");
            firePoint.transform.parent = pivot.transform;
            firePoint.transform.localPosition = new Vector3(0f, 0.1f, 2.6f);

            var cannonComp = cannonRoot.AddComponent<PlayerCannon>();
            
            var so = new SerializedObject(cannonComp);
            so.FindProperty("turretPivot").objectReferenceValue = pivot.transform;
            so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
            so.FindProperty("barrelTransform").objectReferenceValue = barrelObj.transform;
            so.ApplyModifiedProperties();
        }

        private static void CreateGameHUD()
        {
            var canvasObj = new GameObject("GameHUD_Canvas");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();

            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem");
                eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            var hudComp = canvasObj.AddComponent<GameHUD>();

            // Top Bar: Coins / Balance
            var topBar = CreateUIPanel(canvasObj.transform, "TopBar", new Vector2(0f, 1.0f), new Vector2(0f, 1.0f), new Vector2(0f, 1.0f), new Vector2(30f, -30f), new Vector2(380f, 75f), new Color(0.04f, 0.08f, 0.16f, 0.9f));
            var coinsText = CreateUIText(topBar.transform, "CoinsText", "$ 5,000", 34, TextAlignmentOptions.Center, new Color(1.0f, 0.85f, 0.2f));

            // Combo Text Banner
            var comboObj = CreateUIText(canvasObj.transform, "ComboText", "COMBO x2!", 44, TextAlignmentOptions.Center, new Color(0.2f, 1.0f, 0.8f));
            comboObj.rectTransform.anchorMin = new Vector2(0.5f, 0.82f);
            comboObj.rectTransform.anchorMax = new Vector2(0.5f, 0.82f);
            comboObj.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            comboObj.rectTransform.anchoredPosition = Vector2.zero;
            comboObj.rectTransform.sizeDelta = new Vector2(400f, 80f);

            // Bottom Bar Left: Bet Controls
            var betPanel = CreateUIPanel(canvasObj.transform, "BetPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 25f), new Vector2(340f, 70f), new Color(0.04f, 0.08f, 0.16f, 0.9f));
            var betDownBtn = CreateUIButton(betPanel.transform, "BetDownBtn", "−", new Vector2(-110f, 0f), new Vector2(55f, 55f), new Color(0.15f, 0.35f, 0.6f));
            var betText = CreateUIText(betPanel.transform, "BetText", "BET: 20", 26, TextAlignmentOptions.Center, Color.white);
            betText.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            betText.rectTransform.sizeDelta = new Vector2(140f, 55f);
            var betUpBtn = CreateUIButton(betPanel.transform, "BetUpBtn", "+", new Vector2(110f, 0f), new Vector2(55f, 55f), new Color(0.15f, 0.35f, 0.6f));

            // Bottom Bar Right: Max Bet & Auto Fire
            var rightPanel = CreateUIPanel(canvasObj.transform, "RightPanel", new Vector2(1.0f, 0f), new Vector2(1.0f, 0f), new Vector2(1.0f, 0f), new Vector2(-30f, 25f), new Vector2(320f, 70f), new Color(0.04f, 0.08f, 0.16f, 0.9f));
            var maxBetBtn = CreateUIButton(rightPanel.transform, "MaxBetBtn", "MAX BET", new Vector2(-75f, 0f), new Vector2(130f, 55f), new Color(0.85f, 0.45f, 0.1f));
            var autoFireBtn = CreateUIButton(rightPanel.transform, "AutoFireBtn", "AUTO: OFF", new Vector2(75f, 0f), new Vector2(130f, 55f), new Color(0.2f, 0.6f, 0.5f));
            var autoFireText = autoFireBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Controls Hint Text
            var hintText = CreateUIText(canvasObj.transform, "ControlsHint", "Move Mouse to Aim Cannon | Click or AUTO to Shoot Plasma Nets", 18, TextAlignmentOptions.Center, new Color(0.7f, 0.9f, 1.0f, 0.75f));
            hintText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            hintText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            hintText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            hintText.rectTransform.sizeDelta = new Vector2(800f, 30f);

            // Wire Serialized Properties of GameHUD
            var so = new SerializedObject(hudComp);
            so.FindProperty("coinsText").objectReferenceValue = coinsText;
            so.FindProperty("betText").objectReferenceValue = betText;
            so.FindProperty("comboText").objectReferenceValue = comboObj;
            so.FindProperty("autoFireText").objectReferenceValue = autoFireText;
            so.FindProperty("betDownButton").objectReferenceValue = betDownBtn.GetComponent<Button>();
            so.FindProperty("betUpButton").objectReferenceValue = betUpBtn.GetComponent<Button>();
            so.FindProperty("maxBetButton").objectReferenceValue = maxBetBtn.GetComponent<Button>();
            so.FindProperty("autoFireButton").objectReferenceValue = autoFireBtn.GetComponent<Button>();
            so.ApplyModifiedProperties();
        }

        private static GameObject CreateUIPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateUIText(Transform parent, string name, string text, float fontSize, TextAlignmentOptions alignment, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(300f, 60f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            return tmp;
        }

        private static GameObject CreateUIButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = bgColor * 1.3f;
            colors.pressedColor = bgColor * 0.7f;
            btn.colors = colors;

            var textObj = new GameObject("Text");
            textObj.transform.SetParent(go.transform, false);
            var textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            var tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 20;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            return go;
        }

        private static void CreateCosmicParticles(Transform parent)
        {
            var particleObj = new GameObject("Cosmic_Plankton_Stardust");
            particleObj.transform.parent = parent;
            particleObj.transform.position = new Vector3(0f, 0f, 8f);

            var ps = particleObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 700;
            main.startLifetime = 8.0f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            
            var grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.2f, 0.8f, 1f), 0.0f),
                    new GradientColorKey(new Color(0.8f, 0.3f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.2f, 1.0f, 0.8f), 1.0f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.3f),
                    new GradientAlphaKey(0.85f, 0.7f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 50f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 24f, 15f);

            var velocityOverLifetime = ps.velocityOverLifetime;
            velocityOverLifetime.enabled = true;
            velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.2f;

            var renderer = particleObj.GetComponent<ParticleSystemRenderer>();
            Shader urpParticlesShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (urpParticlesShader != null)
            {
                Material pMat = new Material(urpParticlesShader);
                pMat.name = "M_CosmicPlankton";
                pMat.SetFloat("_Surface", 1.0f);
                AssetDatabase.CreateAsset(pMat, "Assets/Materials/Environment/M_CosmicPlankton.mat");
                renderer.sharedMaterial = pMat;
            }
        }
    }
}

