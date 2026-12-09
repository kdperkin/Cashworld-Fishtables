using UnityEngine;
using System.Collections;

// ============================================================
//  CashWorld Fish Table — JackpotManager.cs
//  Progressive pool fed by every shot, tiered jackpots, fish
//  jackpots (Crab King 50K / Dragon 100K), and the ×2 bonus
//  round that follows any boss kill.
// ============================================================

public class JackpotManager : MonoBehaviour
{
    public static JackpotManager Instance { get; private set; }

    [Header("Progressive Pool")]
    [Tooltip("Share of every shot's Gold cost that feeds the pool")]
    public float contributionRate = 0.05f;
    public long  seedAmount       = 124580;

    [Header("Tiers (Sweep Cash)")]
    public int mini = 500, minor = 2500, major = 10000, grand = 50000;

    [Header("Boss Bonus Round")]
    public float bonusMultiplier = 2f;
    public float bonusDuration   = 15f;

    public double Pool { get; private set; }
    public bool   BonusActive { get; private set; }
    public float  BonusTimeLeft { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Pool = seedAmount;
    }

    void Update()
    {
        if (BonusActive && (BonusTimeLeft -= Time.deltaTime) <= 0) BonusActive = false;
    }

    public void ContributeToPool(int goldSpent) => Pool += goldSpent * contributionRate;

    /// <summary>Tiered jackpot — tier scales with how big the pool has grown.</summary>
    public void TriggerJackpot(int playerIndex)
    {
        string tier; int amount;
        float r = Random.value;
        if      (Pool > seedAmount * 1.5 && r < 0.05f) { tier = "GRAND"; amount = grand; }
        else if (r < 0.15f)                            { tier = "MAJOR"; amount = major; }
        else if (r < 0.45f)                            { tier = "MINOR"; amount = minor; }
        else                                           { tier = "MINI";  amount = mini;  }
        Award(playerIndex, tier, amount);
    }

    /// <summary>Crab King / Dragon capture jackpot.</summary>
    public void AwardFishJackpot(int playerIndex, int amount) => Award(playerIndex, "BOSS", amount);

    void Award(int playerIndex, string tier, int amount)
    {
        CurrencyManager.Instance?.AddSweepCash(playerIndex, amount);
        Pool = System.Math.Max(seedAmount, Pool - amount);
        UIManager.Instance?.ShowJackpotWin(tier, amount, playerIndex);
        FxManager.Shake(0.6f, 0.3f);
    }

    public void OnBossDefeated()
    {
        BonusActive = true;
        BonusTimeLeft = bonusDuration;
        UIManager.Instance?.ShowBanner($"×{bonusMultiplier} BONUS — {bonusDuration:0}s", 3f);
    }

    public float GetBonusMult() => BonusActive ? bonusMultiplier : 1f;
}
