using UnityEngine;

// ============================================================
//  CashWorld Fish Table — Bullet.cs
//  Created at runtime by Cannon (no prefab needed). Ricochets
//  off the table walls, damages the first fish it touches and
//  pays the player who fired it.
//    Gold payout  = fish value × bet multiplier   (web: reward)
//    Boss bonus   = payout / 10 as Sweep Cash      (web: sweepReward)
//    Jackpot roll = Crab King 5% / Dragon 30%
// ============================================================

public class Bullet : MonoBehaviour
{
    Vector2 dir;
    float speed, born;
    int damage, betMult, owner, bounces;
    bool spent;

    const float Lifetime = 4f;
    const int   MaxBounces = 3;

    public static Bullet Fire(Vector3 pos, Vector2 direction, WeaponLevel w, int betMult, int owner, Color tint)
    {
        var go = new GameObject("Bullet");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GlowSprite;
        sr.color = tint;
        sr.sortingOrder = 8;
        go.transform.localScale = Vector3.one * w.bulletSize;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.35f;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        var b = go.AddComponent<Bullet>();
        b.dir = direction.normalized;
        b.speed = w.bulletSpeed;
        b.damage = w.damage;
        b.betMult = betMult;
        b.owner = owner;
        b.born = Time.time;
        b.Face();
        return b;
    }

    void Update()
    {
        Vector3 p = transform.position + (Vector3)(dir * speed * Time.deltaTime);

        // Ricochet off the table edges
        if ((p.x < Fish.XMin && dir.x < 0) || (p.x > Fish.XMax && dir.x > 0)) { dir.x = -dir.x; bounces++; Face(); }
        if ((p.y > Fish.YMax + 0.8f && dir.y > 0) || (p.y < Fish.YMin - 1.2f && dir.y < 0)) { dir.y = -dir.y; bounces++; Face(); }
        transform.position = p;

        if (bounces > MaxBounces || Time.time - born > Lifetime) Destroy(gameObject);
    }

    void Face() => transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

    void OnTriggerEnter2D(Collider2D other)
    {
        if (spent) return;
        var fish = other.GetComponent<Fish>();
        if (fish == null) return;
        spent = true;

        FxManager.Burst(transform.position, GetComponent<SpriteRenderer>().color, fish.IsBoss ? 10 : 6, 0.12f);

        if (fish.TakeHit(damage)) Payout(fish);
        Destroy(gameObject);
    }

    void Payout(Fish fish)
    {
        var ch = fish.Character;
        float eventMult = EventManager.Instance != null ? EventManager.Instance.GetPointMultiplier() : 1f;
        float bonusMult = JackpotManager.Instance != null ? JackpotManager.Instance.GetBonusMult() : 1f;
        int gold = Mathf.RoundToInt(ch.value * betMult * eventMult * bonusMult);

        var cm = CurrencyManager.Instance;
        cm?.AddGold(owner, gold);
        UIManager.Instance?.Popup(fish.transform.position, "+" + gold.ToString("N0"), new Color(1f, 0.84f, 0f));
        FxManager.Burst(fish.transform.position, ch.color, ch.isBoss ? 40 : 14, ch.isBoss ? 0.3f : 0.18f);

        if (ch.isBoss)
        {
            int sc = gold / 10;
            cm?.AddSweepCash(owner, sc);
            UIManager.Instance?.Popup(fish.transform.position + Vector3.up * 0.8f, "+" + sc.ToString("N0") + " SC", new Color(1f, 0.3f, 0.3f));
            UIManager.Instance?.ShowBossDefeatedScreen(ch.displayName, gold, sc);
            JackpotManager.Instance?.OnBossDefeated();
            FxManager.Shake(0.5f, 0.25f);

            if (Random.value < ch.jackpotChance)
                JackpotManager.Instance?.AwardFishJackpot(owner, ch.jackpotAmount);
        }

        PlayerController.GetPlayer(owner)?.AddScore(gold);
        GameManager.Instance?.RegisterFishCapture(gold, owner);
    }

    // Soft glowing orb, generated once
    static Sprite glow;
    static Sprite GlowSprite
    {
        get
        {
            if (glow != null) return glow;
            const int n = 32;
            var t = new Texture2D(n, n) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                float core = d < 0.35f ? 1f : 0f;
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(a * a, core)));
            }
            t.Apply();
            glow = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return glow;
        }
    }
}
