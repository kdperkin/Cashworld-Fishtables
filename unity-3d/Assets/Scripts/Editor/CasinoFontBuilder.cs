#if UNITY_EDITOR
using FishShooter.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Builds the casino fonts (Lilita One, Bungee - both SIL Open Font License, files in Assets/Art/Fonts)
    /// and one glow/outline material per text style into Assets/Resources/CasinoFonts.
    /// Menu: CashWorld > Build Casino Fonts.
    /// </summary>
    public static class CasinoFontBuilder
    {
        const string Out = "Assets/Resources/CasinoFonts";
        const string Chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~×•·";

        [MenuItem("CashWorld/Build Casino Fonts")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder("Assets/Resources", "CasinoFonts");

            var lilita = MakeFont("Assets/Art/Fonts/LilitaOne-Regular.ttf", "LilitaOne");
            var bungee = MakeFont("Assets/Art/Fonts/Bungee-Regular.ttf", "Bungee");

            //                         style                font    outline  outline colour          glow colour                     glow  shadow
            MakeStyle(CasinoText.Style.Title,   bungee, 0.30f, C(40, 0, 60),    new Color(1f, 0.55f, 0.05f, 0.75f), 0.55f, true);
            MakeStyle(CasinoText.Style.Win,     lilita, 0.28f, C(90, 30, 0),    new Color(1f, 0.6f, 0.0f, 0.7f),    0.5f,  true);
            MakeStyle(CasinoText.Style.Warning, bungee, 0.30f, C(60, 0, 10),    new Color(1f, 0.1f, 0.15f, 0.8f),   0.6f,  true);
            MakeStyle(CasinoText.Style.Timer,   bungee, 0.26f, C(0, 50, 20),    new Color(0.2f, 1f, 0.4f, 0.6f),    0.45f, true);
            MakeStyle(CasinoText.Style.Combo,   lilita, 0.28f, C(60, 0, 50),    new Color(1f, 0.2f, 0.85f, 0.7f),   0.5f,  true);
            MakeStyle(CasinoText.Style.Info,    lilita, 0.30f, C(5, 20, 50),    new Color(0.3f, 0.85f, 1f, 0.35f),  0.3f,  true);
            MakeStyle(CasinoText.Style.Tag,     lilita, 0.32f, C(0, 0, 0),      new Color(0f, 0f, 0f, 0f),           0f,    true);
            MakeStyle(CasinoText.Style.Balance, lilita, 0.26f, C(70, 30, 0),    new Color(1f, 0.7f, 0.1f, 0.45f),   0.35f, true);
            MakeStyle(CasinoText.Style.Bet,     lilita, 0.26f, C(0, 50, 10),    new Color(0.4f, 1f, 0.2f, 0.45f),   0.35f, true);
            MakeStyle(CasinoText.Style.Button,  lilita, 0.24f, C(10, 10, 30),   new Color(0f, 0f, 0f, 0f),           0f,    true);
            AssetDatabase.SaveAssets();
            Debug.Log("[CashWorld] Casino fonts and text styles built.");
        }

        static Color C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        static TMP_FontAsset MakeFont(string ttfPath, string name)
        {
            string path = Out + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 12, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = name;
            fa.TryAddCharacters(Chars, out _);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;   // baked: works the same in WebGL builds
            AssetDatabase.CreateAsset(fa, path);
            fa.material.name = name + " Material";
            fa.material.shader = Shader.Find("TextMeshPro/Distance Field");
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }

        static void MakeStyle(CasinoText.Style s, TMP_FontAsset fa, float outline, Color outlineColor, Color glow, float glowOuter, bool shadow)
        {
            string path = Out + "/Style_" + s + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(fa.material); AssetDatabase.CreateAsset(m, path); }
            else { m.shader = fa.material.shader; m.CopyPropertiesFromMaterial(fa.material); }
            m.name = "Style_" + s;
            m.SetTexture("_MainTex", fa.atlasTextures[0]);
            m.SetFloat("_TextureWidth", fa.atlasWidth); m.SetFloat("_TextureHeight", fa.atlasHeight);
            m.SetFloat("_GradientScale", fa.atlasPadding + 1);
            m.SetFloat("_FaceDilate", 0.1f);
            m.SetFloat("_OutlineWidth", outline);
            m.SetColor("_OutlineColor", outlineColor);
            m.SetFloat("_OutlineSoftness", 0f);
            if (shadow)
            {
                m.EnableKeyword("UNDERLAY_ON");
                m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.75f));
                m.SetFloat("_UnderlayOffsetX", 0.45f);
                m.SetFloat("_UnderlayOffsetY", -0.55f);
                m.SetFloat("_UnderlayDilate", 0.45f);
                m.SetFloat("_UnderlaySoftness", 0.35f);
            }
            else m.DisableKeyword("UNDERLAY_ON");
            if (glow.a > 0f && glowOuter > 0f)
            {
                m.EnableKeyword("GLOW_ON");
                m.SetColor("_GlowColor", glow);
                m.SetFloat("_GlowOffset", 0.1f);
                m.SetFloat("_GlowInner", 0.05f);
                m.SetFloat("_GlowOuter", glowOuter);
                m.SetFloat("_GlowPower", 0.85f);
            }
            else m.DisableKeyword("GLOW_ON");
            EditorUtility.SetDirty(m);
        }
    }
}
#endif
