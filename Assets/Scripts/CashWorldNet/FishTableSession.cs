using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ============================================================
//  CashWorld — FishTableSession.cs
//  The player's seat at one table. Holds the chosen weapon and
//  multiplier, the player's points, and sends every hit to the
//  server. Put one in your table scene and set tableId.
//
//  Points are only taken when a bullet HITS a fish (the server
//  charges the bet and decides capture in one step). Bullets
//  that miss everything cost nothing. The balance shown to the
//  player always comes from the server's last answer.
// ============================================================

namespace CashWorld.Net
{
    public class FishTableSession : MonoBehaviour
    {
        public static FishTableSession Current { get; private set; }

        [Tooltip("Table id from the admin dashboard, e.g. standard-1")]
        public string tableId = "launch-1";
        [Tooltip("How often to refresh limits and table max bet (seconds)")]
        public float refreshEvery = 30f;

        public TableInfo Table { get; private set; }
        public long Points { get; private set; }
        public PlayerSummary Summary { get; private set; }
        public int WeaponIndex { get; private set; }
        public int Multiplier { get; private set; } = 1;
        public bool Locked { get; private set; }               // daily win limit reached
        public int Bet => BetFor(WeaponIndex, Multiplier);
        public bool CanFire => Table != null && !Table.paused && !Locked && Points - pendingBets >= Bet && IsBetAvailable(WeaponIndex, Multiplier);

        // Hook your HUD and effects to these
        public event Action<TableInfo> OnTableLoaded;
        public event Action<long> OnPointsChanged;
        public event Action<HitResult> OnHitResolved;
        public event Action<ApiError> OnError;                   // show error.message to the player
        public event Action<int, int> OnBetChanged;              // weapon, multiplier

        long pendingBets;                                        // bets of hits still waiting for the server
        readonly HashSet<string> inFlight = new HashSet<string>();

        void Awake() => Current = this;
        void OnDestroy() { if (Current == this) Current = null; }

        IEnumerator Start()
        {
            while (CashWorldApi.I == null || !CashWorldApi.I.IsLoggedIn) yield return null;  // wait for login
            Join();
            while (true) { yield return new WaitForSeconds(refreshEvery); RefreshStatus(); }
        }

        /// <summary>Load the table's rules and the player's points.</summary>
        public void Join()
        {
            CashWorldApi.I.GetTable(tableId, t =>
            {
                Table = t;
                if (!IsBetAvailable(WeaponIndex, Multiplier)) { WeaponIndex = t.weapons[0].index; Multiplier = t.multipliers[0]; }
                OnTableLoaded?.Invoke(t);
                OnBetChanged?.Invoke(WeaponIndex, Multiplier);
            }, Fail);
            RefreshStatus();
        }

        public void RefreshStatus()
        {
            CashWorldApi.I.GetMe(s =>
            {
                Summary = s; SetPoints(s.points);
                Locked = s.limits != null && s.limits.winAllowanceLeft <= 0;
            }, Fail);
            if (Table != null) CashWorldApi.I.GetTable(tableId, t => { Table = t; OnTableLoaded?.Invoke(t); }, Fail);
        }

        // ── Bet selection ────────────────────────────────────
        public int BetFor(int weapon, int multiplier)
        {
            if (Table?.bets == null) return 0;
            foreach (var b in Table.bets) if (b.weapon == weapon && b.multiplier == multiplier) return b.bet;
            return 0;
        }
        public bool IsBetAvailable(int weapon, int multiplier)
        {
            if (Table?.bets == null) return false;
            foreach (var b in Table.bets) if (b.weapon == weapon && b.multiplier == multiplier) return b.available;
            return false;
        }
        public void SetWeapon(int weapon) { if (BetFor(weapon, Multiplier) > 0) { WeaponIndex = weapon; OnBetChanged?.Invoke(WeaponIndex, Multiplier); } }
        public void SetMultiplier(int m) { if (BetFor(WeaponIndex, m) > 0) { Multiplier = m; OnBetChanged?.Invoke(WeaponIndex, Multiplier); } }

        /// <summary>Call when the player fires. Returns false (and fires OnError) if they can't afford the bet.</summary>
        public bool TryReserveShot()
        {
            if (CanFire) return true;
            if (Locked) Fail(new ApiError { error = "DAILY_WIN_LIMIT", message = "Daily win limit reached. Play reopens at midnight." });
            else if (Table == null) Fail(new ApiError { error = "NOT_READY", message = "Joining table…" });
            else if (!IsBetAvailable(WeaponIndex, Multiplier)) Fail(new ApiError { error = "TABLE_MAX_BET", message = $"Max bet here is {Table.tableMaxBet} right now." });
            else Fail(new ApiError { error = "INSUFFICIENT_POINTS", message = "Not enough points for this bet." });
            return false;
        }

        // ── Hits ─────────────────────────────────────────────
        /// <summary>
        /// Send one hit. weapon/multiplier are the values the bullet was FIRED with.
        /// onResult runs with the server's decision; on failure it is not called (OnError fires instead).
        /// </summary>
        public void ReportHit(string fishId, int weapon, int multiplier, Action<HitResult> onResult)
        {
            var req = new HitRequest { weapon = weapon, multiplier = multiplier, fishId = fishId, shotId = Guid.NewGuid().ToString("N") };
            int bet = BetFor(weapon, multiplier);
            pendingBets += bet;
            inFlight.Add(req.shotId);
            SendHit(req, bet, onResult, attempt: 0);
        }

        void SendHit(HitRequest req, int bet, Action<HitResult> onResult, int attempt)
        {
            CashWorldApi.I.Hit(tableId, req, r =>
            {
                Settle(req, bet);
                SetPoints(r.balance);
                Locked = r.dailyAllowance <= 0;
                OnHitResolved?.Invoke(r);
                onResult?.Invoke(r);
            }, e =>
            {
                // A network drop may have happened after the server processed the hit.
                // Re-sending the SAME shotId is safe: the server returns the original result.
                if (e.error == "NETWORK" && attempt < 2) { StartCoroutine(Retry(req, bet, onResult, attempt + 1)); return; }
                Settle(req, bet);
                if (e.error == "DAILY_WIN_LIMIT") Locked = true;
                if (e.error == "TABLE_MAX_BET" || e.error == "TABLE_PAUSED" || e.error == "INSUFFICIENT_POINTS") RefreshStatus();
                Fail(e);
            });
        }

        IEnumerator Retry(HitRequest req, int bet, Action<HitResult> onResult, int attempt)
        {
            yield return new WaitForSeconds(0.5f * attempt);
            SendHit(req, bet, onResult, attempt);
        }

        void Settle(HitRequest req, int bet) { if (inFlight.Remove(req.shotId)) pendingBets -= bet; }

        void SetPoints(long p) { if (p != Points) { Points = p; OnPointsChanged?.Invoke(p); } }
        void Fail(ApiError e) { Debug.LogWarning("[CashWorld] " + e); OnError?.Invoke(e); }
    }
}
