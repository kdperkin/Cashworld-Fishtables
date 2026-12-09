using UnityEngine;
using System.Collections;

// ============================================================
//  CashWorld Fish Table — FxManager.cs
//  Lightweight code-only effects: particle bursts on hits and
//  captures, and camera shake for boss kills. Swap for a real
//  ParticleSystem later without touching gameplay code.
// ============================================================

public class FxManager : MonoBehaviour
{
    static FxManager inst;
    static FxManager I
    {
        get
        {
            if (inst == null) inst = new GameObject("FxManager").AddComponent<FxManager>();
            return inst;
        }
    }

    public static void Burst(Vector3 pos, Color color, int count, float size) =>
        I.StartCoroutine(I.BurstRoutine(pos, color, count, size));

    public static void Shake(float duration, float strength)
    {
        if (Camera.main != null) I.StartCoroutine(I.ShakeRoutine(duration, strength));
    }

    IEnumerator BurstRoutine(Vector3 pos, Color color, int count, float size)
    {
        var parts = new Transform[count];
        var vel = new Vector2[count];
        var srs = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("fx");
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.2f);
            srs[i] = go.AddComponent<SpriteRenderer>();
            srs[i].sprite = Fish.WhiteSprite;
            srs[i].color = Color.Lerp(color, Color.white, Random.value * 0.4f);
            srs[i].sortingOrder = 9;
            float a = (i / (float)count) * Mathf.PI * 2f + Random.value * 0.4f;
            vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2f, 5f);
            parts[i] = go.transform;
        }

        float t = 0, dur = 0.5f;
        while (t < dur)
        {
            t += Time.deltaTime;
            for (int i = 0; i < count; i++)
            {
                parts[i].position += (Vector3)(vel[i] * Time.deltaTime);
                vel[i] *= 0.92f;
                var c = srs[i].color; c.a = 1 - t / dur; srs[i].color = c;
            }
            yield return null;
        }
        foreach (var p in parts) if (p != null) Destroy(p.gameObject);
    }

    IEnumerator ShakeRoutine(float duration, float strength)
    {
        var cam = Camera.main.transform;
        Vector3 origin = new Vector3(0, 0, cam.position.z);
        float t = 0;
        while (t < duration)
        {
            t += Time.deltaTime;
            cam.position = origin + (Vector3)(Random.insideUnitCircle * strength * (1 - t / duration));
            yield return null;
        }
        cam.position = origin;
    }
}
