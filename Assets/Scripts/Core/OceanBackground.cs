using UnityEngine;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — OceanBackground.cs
//  Code-drawn underwater table: depth gradient, swaying light
//  rays, sand + coral seabed and rising bubbles. Matches the
//  look of the web Crab King table. Replace with a painted
//  background sprite later by disabling this component.
// ============================================================

public class OceanBackground : MonoBehaviour
{
    public int bubbleCount = 40;

    readonly List<Transform> bubbles = new List<Transform>();
    readonly List<float> bubbleSpeed = new List<float>();
    readonly List<SpriteRenderer> rays = new List<SpriteRenderer>();
    float w, h;

    void Start()
    {
        var cam = Camera.main;
        h = cam.orthographicSize * 2f;
        w = h * cam.aspect;

        // Depth gradient
        var grad = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++)
            grad.SetPixel(0, y, Color.Lerp(new Color(0.01f, 0.03f, 0.1f), new Color(0.03f, 0.22f, 0.42f), y / 63f));
        grad.Apply();
        var water = Quad("Water", Sprite.Create(grad, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 1), -20);
        water.localScale = new Vector3(w + 2, (h + 2) / 64f, 1);

        // Light rays
        for (int i = 0; i < 6; i++)
        {
            var r = Quad("Ray", Fish.WhiteSprite, -18);
            r.position = new Vector3(-w / 2 + (i + 0.5f) * w / 6f, h * 0.15f, 0);
            r.localScale = new Vector3(0.9f, h * 1.3f, 1);
            r.rotation = Quaternion.Euler(0, 0, -12f);
            var sr = r.GetComponent<SpriteRenderer>();
            sr.color = new Color(0.5f, 0.75f, 1f, 0.05f);
            rays.Add(sr);
        }

        // Seabed sand + coral silhouettes
        var sand = Quad("Sand", Fish.WhiteSprite, -15);
        sand.position = new Vector3(0, -h / 2 + 0.35f, 0);
        sand.localScale = new Vector3(w + 2, 0.9f, 1);
        sand.GetComponent<SpriteRenderer>().color = new Color(0.16f, 0.13f, 0.08f);

        Color[] coral = { new Color(0.9f, 0.3f, 0.4f, 0.55f), new Color(1f, 0.55f, 0.2f, 0.5f), new Color(0.6f, 0.3f, 0.9f, 0.5f) };
        for (int i = 0; i < 14; i++)
        {
            float x = Random.Range(-w / 2, w / 2);
            if (Mathf.Abs(x) < 1.6f) continue; // keep the cannon area clear
            for (int s = 0; s < 4; s++)
            {
                var c = Quad("Coral", Fish.WhiteSprite, -16);
                c.position = new Vector3(x + Mathf.Sin(s * 1.3f) * 0.15f, -h / 2 + 0.7f + s * 0.28f, 0);
                c.localScale = new Vector3(0.18f - s * 0.025f, 0.35f, 1);
                c.rotation = Quaternion.Euler(0, 0, Random.Range(-20f, 20f));
                c.GetComponent<SpriteRenderer>().color = coral[i % coral.Length];
            }
        }

        // Bubbles
        for (int i = 0; i < bubbleCount; i++)
        {
            var b = Quad("Bubble", BubbleSprite, -14);
            b.position = new Vector3(Random.Range(-w / 2, w / 2), Random.Range(-h / 2, h / 2), 0);
            b.localScale = Vector3.one * Random.Range(0.05f, 0.18f);
            b.GetComponent<SpriteRenderer>().color = new Color(0.7f, 0.9f, 1f, 0.35f);
            bubbles.Add(b);
            bubbleSpeed.Add(Random.Range(0.3f, 1.1f));
        }
    }

    void Update()
    {
        for (int i = 0; i < bubbles.Count; i++)
        {
            var p = bubbles[i].position;
            p.y += bubbleSpeed[i] * Time.deltaTime;
            p.x += Mathf.Sin(Time.time * 2f + i) * 0.003f;
            if (p.y > h / 2 + 0.3f) { p.y = -h / 2 - 0.3f; p.x = Random.Range(-w / 2, w / 2); }
            bubbles[i].position = p;
        }
        for (int i = 0; i < rays.Count; i++)
        {
            var c = rays[i].color;
            c.a = 0.035f + Mathf.Sin(Time.time * 0.8f + i * 0.9f) * 0.02f;
            rays[i].color = c;
        }
    }

    Transform Quad(string n, Sprite s, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return go.transform;
    }

    static Sprite bubble;
    static Sprite BubbleSprite
    {
        get
        {
            if (bubble != null) return bubble;
            const int n = 32;
            var t = new Texture2D(n, n) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float ring = d < 1f ? Mathf.Clamp01((d - 0.7f) * 4f) : 0f;
                float shine = Vector2.Distance(new Vector2(x, y), new Vector2(n * 0.65f, n * 0.68f)) < n * 0.1f ? 1f : 0f;
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(ring, shine)));
            }
            t.Apply();
            bubble = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return bubble;
        }
    }
}
