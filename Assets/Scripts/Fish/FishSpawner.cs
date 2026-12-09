using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — FishSpawner.cs
//  Spawns roster characters using the same weighted rarity as
//  the web game. Bosses come from GameManager's boss rounds
//  (plus their natural tiny rarity during normal play).
// ============================================================

public class FishSpawner : MonoBehaviour
{
    [Header("Spawn Settings (web: every 80 frames, 1–2 fish, max 20)")]
    public float spawnInterval   = 1.35f;
    public int   maxFishOnScreen = 20;
    public int   openingSchool   = 8;

    readonly List<Fish> active = new List<Fish>();
    Coroutine loop;
    float rateMultiplier = 1f;
    string[] themePool;   // optional restriction during themed events

    public int ActiveCount { get { active.RemoveAll(f => f == null); return active.Count; } }

    // ── Public API (used by GameManager / EventManager) ───────
    public void StartNormalWaves()
    {
        themePool = null;
        rateMultiplier = 1f;
        Restart();
        if (ActiveCount == 0) StartCoroutine(OpeningSchool());
    }

    public void StopWaves()
    {
        if (loop != null) StopCoroutine(loop);
        loop = null;
    }

    public void SpawnBoss()
    {
        var boss = FishRoster.PickBoss();
        Track(Fish.Spawn(boss, transform));
        UIManager.Instance?.ShowBossAlert(boss.displayName);
    }

    public void StartThemedEvent(string theme)
    {
        switch (theme)
        {
            case "SharkAttack":  themePool = new[] { "shark", "small_fish", "clownfish" }; rateMultiplier = 1.8f; break;
            case "TreasureHunt": themePool = new[] { "whale", "octopus", "turtle" };       rateMultiplier = 1.4f; break;
            case "NightOcean":   themePool = new[] { "squid", "octopus", "shark", "whale" };rateMultiplier = 1.0f; break;
            case "StormSurge":   themePool = null;                                          rateMultiplier = 2.0f; break;
            default:             themePool = null;                                          rateMultiplier = 1.0f; break;
        }
        Restart();
    }

    public void ClearAllFish()
    {
        foreach (var f in active) if (f != null) Destroy(f.gameObject);
        active.Clear();
    }

    // ── Loops ─────────────────────────────────────────────────
    void Restart()
    {
        StopWaves();
        loop = StartCoroutine(SpawnLoop());
    }

    IEnumerator OpeningSchool()
    {
        for (int i = 0; i < openingSchool; i++)
        {
            SpawnOne();
            yield return new WaitForSeconds(0.4f);
        }
    }

    IEnumerator SpawnLoop()
    {
        while (true)
        {
            int count = 1 + Random.Range(0, 2);
            for (int i = 0; i < count; i++) SpawnOne();
            yield return new WaitForSeconds(spawnInterval / rateMultiplier + Random.Range(-0.2f, 0.2f));
        }
    }

    void SpawnOne()
    {
        if (ActiveCount >= maxFishOnScreen) return;
        FishCharacter ch = themePool != null
            ? FishRoster.Get(themePool[Random.Range(0, themePool.Length)])
            : FishRoster.PickRandom();
        var f = Fish.Spawn(ch, transform);
        Track(f);
        if (ch.isBoss) UIManager.Instance?.ShowBossAlert(ch.displayName);
    }

    void Track(Fish f) { if (f != null) active.Add(f); }
}
