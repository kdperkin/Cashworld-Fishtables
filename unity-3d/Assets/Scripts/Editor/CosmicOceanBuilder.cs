#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Builds the "cosmic ocean" background: the animated CosmicOceanSky skybox and rising bubbles behind the characters.
    /// Menu: CashWorld > Build Cosmic Ocean Background.  To go back to the old galaxy, set the skybox to Skybox2_5.
    /// </summary>
    public static class CosmicOceanBuilder
    {
        const string Folder = "Assets/Art/Background";
        const string MatPath = Folder + "/CosmicOceanSky.mat";
        const string BubbleTexPath = Folder + "/Bubble.png";
        const string BubbleMatPath = Folder + "/Bubble.mat";

        [MenuItem("CashWorld/Build Cosmic Ocean Background")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Background");

            // Sky
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null) { mat = new Material(Shader.Find("CashWorld/CosmicOceanSky")); AssetDatabase.CreateAsset(mat, MatPath); }
            RenderSettings.skybox = mat;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.30f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.24f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.05f, 0.14f);
            RenderSettings.fogColor = new Color(0.04f, 0.10f, 0.26f);

            // Bubbles
            var tex = BubbleTexture();
            var bmat = AssetDatabase.LoadAssetAtPath<Material>(BubbleMatPath);
            if (bmat == null)
            {
                bmat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(bmat, BubbleMatPath);
            }
            bmat.SetTexture("_BaseMap", tex);
            bmat.SetFloat("_Surface", 1f);          // transparent
            bmat.SetFloat("_Blend", 2f);            // additive
            bmat.SetOverrideTag("RenderType", "Transparent");
            bmat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            bmat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            bmat.SetInt("_ZWrite", 0);
            bmat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            bmat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            bmat.SetColor("_BaseColor", new Color(0.75f, 0.9f, 1f, 0.55f));
            EditorUtility.SetDirty(bmat);

            var existing = GameObject.Find("CosmicOcean_Bubbles");
            if (existing != null) Object.DestroyImmediate(existing);
            var go = new GameObject("CosmicOcean_Bubbles");
            go.transform.position = new Vector3(0f, -14f, 14f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10f; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.9f, 1f, 0.6f), new Color(0.9f, 0.7f, 1f, 0.45f));
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 16f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(62f, 0.5f, 16f);
            shape.rotation = new Vector3(-90f, 0f, 0f);   // emit upward
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.25f; noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = bmat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = -10;
            ps.Play();

            EditorSceneManager.MarkSceneDirty(go.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CashWorld] Cosmic ocean background built (sky + bubbles).");
        }

        static Texture2D BubbleTexture()
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(BubbleTexPath);
            if (t != null) return t;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.09f, 2f));                // bright ring
                    float fill = Mathf.Clamp01(1f - r) * 0.18f;                                 // faint body
                    float shine = Mathf.Exp(-(Mathf.Pow(dx + 0.35f, 2f) + Mathf.Pow(dy - 0.38f, 2f)) / 0.02f); // highlight
                    float a = Mathf.Clamp01(rim + fill + shine) * (r < 1f ? 1f : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            System.IO.File.WriteAllBytes(BubbleTexPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(BubbleTexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(BubbleTexPath);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BubbleTexPath);
        }
    }
}
#endif
