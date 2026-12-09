using UnityEngine;
using System;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — FishSpriteFactory.cs
//  Draws every roster character procedurally (no art files).
//  Each sprite faces RIGHT; Fish.cs flips it for left-swimmers.
//  When real art arrives, assign it in FishVisualOverrides and
//  this factory is skipped for that character.
// ============================================================

public static class FishSpriteFactory
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(FishCharacter c)
    {
        if (cache.TryGetValue(c.id, out var s)) return s;
        s = Build(c);
        cache[c.id] = s;
        return s;
    }

    // ── Canvas helpers ────────────────────────────────────────
    class Canvas
    {
        public readonly int N;
        public readonly Color[] px;
        public Canvas(int n) { N = n; px = new Color[n * n]; }

        public void Fill(Func<Vector2, bool> inside, Color col, bool shade = true)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / N, (y + 0.5f) / N);
                if (!inside(p)) continue;
                Color c = col;
                if (shade) // lighter on top, darker belly
                {
                    float k = 0.75f + 0.45f * p.y;
                    c = new Color(Mathf.Clamp01(col.r * k), Mathf.Clamp01(col.g * k), Mathf.Clamp01(col.b * k), col.a);
                }
                px[y * N + x] = c;
            }
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c, bool shade = true) =>
            Fill(p => Sq((p.x - cx) / rx) + Sq((p.y - cy) / ry) <= 1f, c, shade);

        public void Circle(float cx, float cy, float r, Color c, bool shade = true) => Ellipse(cx, cy, r, r, c, shade);

        public void Tri(Vector2 a, Vector2 b, Vector2 d, Color c, bool shade = true) =>
            Fill(p => InTri(p, a, b, d), c, shade);

        public void Rect(float x0, float y0, float x1, float y1, Color c, bool shade = true) =>
            Fill(p => p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1, c, shade);

        public void Eye(float cx, float cy, float r)
        {
            Circle(cx, cy, r, Color.white, false);
            Circle(cx + r * 0.25f, cy, r * 0.55f, Color.black, false);
            Circle(cx + r * 0.4f, cy + r * 0.3f, r * 0.2f, Color.white, false);
        }

        // Dark outline around every opaque shape — reads well on the ocean background
        public void Outline(Color c)
        {
            var copy = (Color[])px.Clone();
            for (int y = 1; y < N - 1; y++)
            for (int x = 1; x < N - 1; x++)
            {
                if (copy[y * N + x].a > 0) continue;
                if (copy[y * N + x + 1].a > 0 || copy[y * N + x - 1].a > 0 ||
                    copy[(y + 1) * N + x].a > 0 || copy[(y - 1) * N + x].a > 0)
                    px[y * N + x] = c;
            }
        }

        static float Sq(float v) => v * v;

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
        static float Sign(Vector2 p1, Vector2 p2, Vector2 p3) =>
            (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
    }

    static Vector2 V(float x, float y) => new Vector2(x, y);
    static Color Dark(Color c, float k = 0.6f) => new Color(c.r * k, c.g * k, c.b * k, 1);
    static Color Light(Color c, float k = 0.5f) => Color.Lerp(c, Color.white, k);

    // ── Build one character ───────────────────────────────────
    static Sprite Build(FishCharacter ch)
    {
        int n = ch.isBoss ? 192 : 128;
        var cv = new Canvas(n);
        Color c = ch.color;

        switch (ch.shape)
        {
            case FishShape.Fish:    DrawFish(cv, c, ch.id == "clownfish"); break;
            case FishShape.Puffer:  DrawPuffer(cv, c);  break;
            case FishShape.Squid:   DrawSquid(cv, c);   break;
            case FishShape.Turtle:  DrawTurtle(cv, c);  break;
            case FishShape.Shark:   DrawShark(cv, c);   break;
            case FishShape.Octopus: DrawOctopus(cv, c); break;
            case FishShape.Whale:   DrawWhale(cv, c);   break;
            case FishShape.Crab:    DrawCrab(cv, c);    break;
            case FishShape.Dragon:  DrawDragon(cv, c);  break;
        }
        cv.Outline(new Color(0.02f, 0.04f, 0.1f, 1f));

        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = ch.id };
        tex.SetPixels(cv.px);
        tex.Apply();
        // pixelsPerUnit = n → sprite is exactly 1 world unit; Fish scales it by WorldSize
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    static void DrawFish(Canvas cv, Color c, bool stripes)
    {
        cv.Tri(V(0.06f, 0.24f), V(0.06f, 0.76f), V(0.34f, 0.5f), Dark(c, 0.8f));      // tail
        cv.Tri(V(0.42f, 0.66f), V(0.66f, 0.66f), V(0.5f, 0.84f), Dark(c, 0.85f));     // dorsal
        cv.Ellipse(0.56f, 0.5f, 0.36f, 0.22f, c);                                      // body
        if (stripes)
        {
            cv.Ellipse(0.46f, 0.5f, 0.035f, 0.2f, Color.white, false);
            cv.Ellipse(0.7f, 0.5f, 0.03f, 0.15f, Color.white, false);
        }
        cv.Ellipse(0.56f, 0.4f, 0.12f, 0.05f, Dark(c, 0.8f));                          // pectoral fin
        cv.Eye(0.78f, 0.55f, 0.045f);
    }

    static void DrawPuffer(Canvas cv, Color c)
    {
        for (int i = 0; i < 12; i++) // spikes
        {
            float a = i / 12f * Mathf.PI * 2f;
            Vector2 tip = V(0.5f + Mathf.Cos(a) * 0.44f, 0.5f + Mathf.Sin(a) * 0.44f);
            Vector2 b1 = V(0.5f + Mathf.Cos(a - 0.18f) * 0.3f, 0.5f + Mathf.Sin(a - 0.18f) * 0.3f);
            Vector2 b2 = V(0.5f + Mathf.Cos(a + 0.18f) * 0.3f, 0.5f + Mathf.Sin(a + 0.18f) * 0.3f);
            cv.Tri(tip, b1, b2, Dark(c, 0.75f));
        }
        cv.Tri(V(0.04f, 0.38f), V(0.04f, 0.62f), V(0.2f, 0.5f), Dark(c, 0.8f));
        cv.Circle(0.5f, 0.5f, 0.32f, c);
        cv.Ellipse(0.5f, 0.38f, 0.22f, 0.12f, Light(c, 0.55f), false);                 // belly
        cv.Eye(0.68f, 0.6f, 0.06f);
        cv.Ellipse(0.8f, 0.45f, 0.03f, 0.02f, Dark(c, 0.4f), false);                   // mouth
    }

    static void DrawSquid(Canvas cv, Color c)
    {
        for (int i = 0; i < 5; i++) // tentacles trailing left
        {
            float y = 0.36f + i * 0.07f;
            cv.Fill(p => p.x > 0.06f && p.x < 0.42f &&
                         Mathf.Abs(p.y - (y + Mathf.Sin(p.x * 22f + i) * 0.025f)) < 0.018f, Dark(c, 0.85f));
        }
        cv.Ellipse(0.62f, 0.5f, 0.28f, 0.15f, c);                                      // mantle
        cv.Tri(V(0.8f, 0.5f), V(0.97f, 0.66f), V(0.97f, 0.34f), Dark(c, 0.8f));        // fin
        for (int i = 0; i < 4; i++) cv.Circle(0.5f + i * 0.08f, 0.53f, 0.018f, Light(c, 0.6f), false);
        cv.Eye(0.42f, 0.53f, 0.04f);
    }

    static void DrawTurtle(Canvas cv, Color c)
    {
        Color skin = new Color(0.55f, 0.75f, 0.45f);
        cv.Ellipse(0.32f, 0.26f, 0.12f, 0.06f, skin); cv.Ellipse(0.68f, 0.26f, 0.14f, 0.06f, skin); // flippers
        cv.Ellipse(0.32f, 0.74f, 0.12f, 0.06f, skin); cv.Ellipse(0.7f, 0.74f, 0.14f, 0.06f, skin);
        cv.Tri(V(0.08f, 0.5f), V(0.2f, 0.56f), V(0.2f, 0.44f), skin);                   // tail
        cv.Circle(0.85f, 0.52f, 0.1f, skin);                                            // head
        cv.Ellipse(0.5f, 0.5f, 0.32f, 0.25f, Dark(c, 0.7f));                            // shell rim
        cv.Ellipse(0.5f, 0.5f, 0.27f, 0.2f, c);                                         // shell
        cv.Circle(0.5f, 0.5f, 0.07f, Dark(c, 0.75f));                                   // shell plates
        cv.Circle(0.36f, 0.55f, 0.05f, Dark(c, 0.75f)); cv.Circle(0.64f, 0.55f, 0.05f, Dark(c, 0.75f));
        cv.Circle(0.38f, 0.42f, 0.045f, Dark(c, 0.75f)); cv.Circle(0.62f, 0.42f, 0.045f, Dark(c, 0.75f));
        cv.Eye(0.89f, 0.56f, 0.03f);
    }

    static void DrawShark(Canvas cv, Color c)
    {
        cv.Tri(V(0.03f, 0.75f), V(0.2f, 0.5f), V(0.12f, 0.5f), Dark(c, 0.8f));          // fork tail
        cv.Tri(V(0.03f, 0.28f), V(0.2f, 0.5f), V(0.12f, 0.5f), Dark(c, 0.8f));
        cv.Tri(V(0.4f, 0.6f), V(0.58f, 0.6f), V(0.44f, 0.86f), Dark(c, 0.85f));        // dorsal fin
        cv.Ellipse(0.53f, 0.5f, 0.42f, 0.15f, c);                                       // body
        cv.Ellipse(0.58f, 0.42f, 0.32f, 0.07f, new Color(0.9f, 0.92f, 0.95f), false);   // white belly
        cv.Tri(V(0.5f, 0.42f), V(0.62f, 0.42f), V(0.48f, 0.24f), Dark(c, 0.8f));       // pectoral
        for (int i = 0; i < 3; i++) cv.Rect(0.66f + i * 0.03f, 0.47f, 0.672f + i * 0.03f, 0.55f, Dark(c, 0.55f), false); // gills
        cv.Eye(0.82f, 0.54f, 0.03f);
        cv.Tri(V(0.83f, 0.44f), V(0.93f, 0.46f), V(0.86f, 0.42f), Color.white, false);  // teeth
    }

    static void DrawOctopus(Canvas cv, Color c)
    {
        for (int i = 0; i < 6; i++)
        {
            float y = 0.28f + i * 0.08f;
            cv.Fill(p => p.x > 0.06f && p.x < 0.55f &&
                         Mathf.Abs(p.y - (y + Mathf.Sin(p.x * 16f + i * 1.3f) * 0.04f)) < 0.028f - p.x * 0.02f, Dark(c, 0.85f));
        }
        cv.Ellipse(0.66f, 0.54f, 0.26f, 0.3f, c);                                       // head
        for (int i = 0; i < 5; i++) cv.Circle(0.12f + i * 0.08f, 0.28f + (i % 2) * 0.03f, 0.014f, Light(c, 0.6f), false); // suckers
        cv.Circle(0.6f, 0.66f, 0.05f, Light(c, 0.35f), false);
        cv.Eye(0.76f, 0.5f, 0.05f);
    }

    static void DrawWhale(Canvas cv, Color c)
    {
        cv.Tri(V(0.03f, 0.74f), V(0.2f, 0.5f), V(0.06f, 0.5f), Dark(c, 0.8f));          // fluke
        cv.Tri(V(0.03f, 0.3f), V(0.2f, 0.5f), V(0.06f, 0.5f), Dark(c, 0.8f));
        cv.Ellipse(0.55f, 0.5f, 0.42f, 0.27f, c);                                        // body
        cv.Ellipse(0.6f, 0.36f, 0.34f, 0.12f, Light(c, 0.6f), false);                    // belly
        for (int i = 0; i < 4; i++) cv.Rect(0.5f + i * 0.08f, 0.3f, 0.51f + i * 0.08f, 0.4f, Light(c, 0.3f), false); // grooves
        cv.Ellipse(0.48f, 0.34f, 0.1f, 0.04f, Dark(c, 0.8f));                            // flipper
        cv.Circle(0.6f, 0.82f, 0.025f, Light(c, 0.7f), false);                           // spout
        cv.Circle(0.66f, 0.88f, 0.02f, Light(c, 0.7f), false);
        cv.Eye(0.82f, 0.48f, 0.035f);
    }

    static void DrawCrab(Canvas cv, Color c)
    {
        Color gold = new Color(1f, 0.84f, 0f);
        for (int i = 0; i < 3; i++) // legs
        {
            float y = 0.32f - i * 0.04f;
            cv.Fill(p => Mathf.Abs(p.y - (y - Mathf.Abs(p.x - 0.5f) * 0.4f)) < 0.018f &&
                         Mathf.Abs(p.x - 0.5f) > 0.18f && Mathf.Abs(p.x - 0.5f) < 0.38f, Dark(c, 0.75f));
        }
        cv.Ellipse(0.17f, 0.5f, 0.05f, 0.09f, Dark(c, 0.8f)); cv.Ellipse(0.83f, 0.5f, 0.05f, 0.09f, Dark(c, 0.8f)); // arms
        cv.Circle(0.13f, 0.66f, 0.1f, c); cv.Circle(0.87f, 0.66f, 0.1f, c);              // claws
        cv.Tri(V(0.08f, 0.74f), V(0.18f, 0.7f), V(0.12f, 0.6f), new Color(0, 0, 0, 0), false);
        cv.Tri(V(0.92f, 0.74f), V(0.82f, 0.7f), V(0.88f, 0.6f), new Color(0, 0, 0, 0), false);
        cv.Ellipse(0.5f, 0.45f, 0.3f, 0.2f, c);                                          // body
        cv.Ellipse(0.5f, 0.5f, 0.18f, 0.08f, Light(c, 0.35f), false);
        cv.Rect(0.42f, 0.6f, 0.44f, 0.7f, Dark(c, 0.6f)); cv.Rect(0.56f, 0.6f, 0.58f, 0.7f, Dark(c, 0.6f)); // eye stalks
        cv.Eye(0.43f, 0.71f, 0.035f); cv.Eye(0.57f, 0.71f, 0.035f);
        // crown
        cv.Rect(0.4f, 0.8f, 0.6f, 0.85f, gold, false);
        cv.Tri(V(0.4f, 0.85f), V(0.46f, 0.85f), V(0.42f, 0.95f), gold, false);
        cv.Tri(V(0.47f, 0.85f), V(0.53f, 0.85f), V(0.5f, 0.97f), gold, false);
        cv.Tri(V(0.54f, 0.85f), V(0.6f, 0.85f), V(0.58f, 0.95f), gold, false);
        cv.Circle(0.5f, 0.825f, 0.015f, new Color(0.9f, 0.1f, 0.2f), false);
    }

    static void DrawDragon(Canvas cv, Color c)
    {
        Color spike = new Color(0.85f, 0.15f, 0.05f);
        // serpentine body: chain of circles shrinking toward the tail
        for (int i = 0; i < 14; i++)
        {
            float t = i / 13f;
            float x = 0.08f + t * 0.62f;
            float y = 0.5f + Mathf.Sin(t * Mathf.PI * 2f) * 0.12f;
            float r = 0.04f + t * 0.07f;
            cv.Tri(V(x - 0.02f, y + r * 0.7f), V(x + 0.03f, y + r * 0.7f), V(x, y + r + 0.06f), spike); // back spikes
            cv.Circle(x, y, r, c);
            cv.Circle(x, y - r * 0.35f, r * 0.5f, Light(c, 0.5f), false); // belly scales
        }
        // head
        cv.Tri(V(0.78f, 0.66f), V(0.84f, 0.64f), V(0.74f, 0.86f), spike);               // horns
        cv.Tri(V(0.84f, 0.64f), V(0.9f, 0.62f), V(0.88f, 0.84f), spike);
        cv.Ellipse(0.82f, 0.54f, 0.13f, 0.1f, c);
        cv.Ellipse(0.93f, 0.5f, 0.06f, 0.05f, c);                                        // snout
        cv.Fill(p => Mathf.Abs(p.y - (0.42f + Mathf.Sin(p.x * 30f) * 0.03f)) < 0.012f && p.x > 0.78f && p.x < 0.98f, spike); // whisker
        cv.Eye(0.85f, 0.58f, 0.035f);
        cv.Circle(0.97f, 0.52f, 0.01f, Color.black, false);                               // nostril
    }
}
