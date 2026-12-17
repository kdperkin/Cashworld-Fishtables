#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Turns the CashWorld Casino Alphabet (cut from the Meshy alphabet panel) into a TextMeshPro sprite set,
    /// so any game text can be drawn in the CashWorld letters. Menu: CashWorld > Build Alphabet Letters.
    /// Input:  Assets/Art/Text/Alphabet/CashWorldAlphabet.png and .json (atlas + glyph metrics)
    /// Output: Assets/Resources/CashWorldAlphabet.asset (loaded at runtime by CashWorldLetters)
    /// </summary>
    public static class AlphabetSpriteBuilder
    {
        const string Folder = "Assets/Art/Text/Alphabet";
        const string AtlasPath = Folder + "/CashWorldAlphabet.png";
        const string JsonPath = Folder + "/CashWorldAlphabet.json";
        const string AssetPath = "Assets/Resources/CashWorldAlphabet.asset";

        [System.Serializable] class Glyph { public string @char; public string name; public int x, y, w, h; public float bearingX; public float bearingY; public float advance; }
        [System.Serializable] class Atlas { public int width, height; public float cap; public List<Glyph> glyphs; }

        [MenuItem("CashWorld/Build Alphabet Letters")]
        public static void Build()
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;                 // smooth when the letters are drawn smaller than the art
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            var data = JsonUtility.FromJson<Atlas>(AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath).text);

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var old = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            if (old != null) AssetDatabase.DeleteAsset(AssetPath);

            var sa = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            sa.name = "CashWorldAlphabet";
            sa.spriteSheet = tex;
            sa.spriteInfoList = new List<TMP_Sprite>();
            AssetDatabase.CreateAsset(sa, AssetPath);

            // Stamp the current format version first, or TextMeshPro tries to upgrade it as an old-style sprite asset.
            // Size: a letter's body (without its crown) comes out about as tall as normal capital letters at the same font size.
            var so = new SerializedObject(sa);
            so.FindProperty("m_Version").stringValue = "1.1.0";
            var fi = so.FindProperty("m_FaceInfo");
            fi.FindPropertyRelative("m_PointSize").floatValue = data.cap / 0.72f;
            fi.FindPropertyRelative("m_Scale").floatValue = 1f;
            fi.FindPropertyRelative("m_AscentLine").floatValue = data.cap * 1.35f;
            fi.FindPropertyRelative("m_Baseline").floatValue = 0f;
            fi.FindPropertyRelative("m_DescentLine").floatValue = -data.cap * 0.1f;
            fi.FindPropertyRelative("m_LineHeight").floatValue = data.cap * 1.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var mat = new Material(Shader.Find("TextMeshPro/Sprite"));
            mat.name = "CashWorldAlphabet Material";
            mat.SetTexture(ShaderUtilities.ID_MainTex, tex);
            AssetDatabase.AddObjectToAsset(mat, sa);
            sa.material = mat;

            var glyphs = sa.spriteGlyphTable;
            var chars = new List<TMP_SpriteCharacter>();
            uint index = 0;
            foreach (var g in data.glyphs)
            {
                var metrics = new GlyphMetrics(g.w, g.h, g.bearingX, g.bearingY, g.advance);   // bearingX < 0: room for the 3D edge
                var glyph = new TMP_SpriteGlyph(index, metrics, new GlyphRect(g.x, g.y, g.w, g.h), 1f, 0);
                glyphs.Add(glyph);
                chars.Add(new TMP_SpriteCharacter(UnicodeFor(g), glyph) { name = g.name });
                index++;
            }
            var so2 = new SerializedObject(sa);
            so2.Update();
            sa.spriteCharacterTable.AddRange(chars);

            sa.UpdateLookupTables();
            EditorUtility.SetDirty(sa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CashWorld] Alphabet letters built: {sa.spriteCharacterTable.Count} characters -> {AssetPath}");
        }

        static uint UnicodeFor(Glyph g)
        {
            switch (g.name)
            {
                case "dollar": return '$';
                case "percent": return '%';
                case "amp": return '&';
                case "at": return '@';
                case "exclaim": return '!';
                case "question": return '?';
                case "hash": return '#';
                case "plus": return '+';
                case "minus": return '-';
                case "times": return 0x00D7;   // ×
                case "divide": return 0x00F7;  // ÷
                case "equals": return '=';
                default: return g.name[0];
            }
        }
    }
}
#endif
