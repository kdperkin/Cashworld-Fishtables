using UnityEngine;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — CurrencyManager.cs
//  Per-seat wallets with CashWorld's dual currency:
//    Gold Coins (GC)  — spent per shot, won from captures, no cash value
//    Sweep Cash (SC)  — won from bosses/jackpots, redeemable
//  Starting balances match the web game defaults (12,500 GC / 1,200 SC).
//  ReloadGold() is the hook for the Stripe/backend purchase flow.
// ============================================================

[System.Serializable]
public class PlayerWallet
{
    public int   playerIndex;
    public long  goldCoins;
    public long  sweepCash;
    public int   shotsFired;
    public int   fishCaught;
    public long  goldSpent;
    public long  goldWon;
}

public class CurrencyManager : MonoBehaviour
{
    public static CurrencyManager Instance { get; private set; }

    [Header("Starting Balances")]
    public long startingGold  = 12500;
    public long startingSweep = 1200;

    readonly Dictionary<int, PlayerWallet> wallets = new Dictionary<int, PlayerWallet>();

    public event System.Action<int, long> OnGoldChanged;
    public event System.Action<int, long> OnSweepChanged;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public PlayerWallet GetWallet(int i)
    {
        if (!wallets.TryGetValue(i, out var w))
        {
            w = new PlayerWallet { playerIndex = i, goldCoins = startingGold, sweepCash = startingSweep };
            wallets[i] = w;
        }
        return w;
    }

    public bool SpendGold(int i, int amount)
    {
        var w = GetWallet(i);
        if (w.goldCoins < amount)
        {
            // Bot seats quietly top themselves up so the table stays lively
            var p = PlayerController.GetPlayer(i);
            if (p != null && p.cannon != null && p.cannon.isBot) w.goldCoins += startingGold;
            else return false;
        }
        w.goldCoins -= amount;
        w.goldSpent += amount;
        w.shotsFired++;
        OnGoldChanged?.Invoke(i, w.goldCoins);
        return true;
    }

    public void AddGold(int i, long amount)
    {
        var w = GetWallet(i);
        w.goldCoins += amount;
        w.goldWon   += amount;
        w.fishCaught++;
        OnGoldChanged?.Invoke(i, w.goldCoins);
    }

    public void AddSweepCash(int i, long amount)
    {
        var w = GetWallet(i);
        w.sweepCash += amount;
        OnSweepChanged?.Invoke(i, w.sweepCash);
    }

    /// <summary>Credit purchased Gold Coins (wire to the backend /api/wallet after Stripe).</summary>
    public void ReloadGold(int i, long amount)
    {
        var w = GetWallet(i);
        w.goldCoins += amount;
        OnGoldChanged?.Invoke(i, w.goldCoins);
    }

    public long GetGold(int i)  => GetWallet(i).goldCoins;
    public long GetSweep(int i) => GetWallet(i).sweepCash;
}
