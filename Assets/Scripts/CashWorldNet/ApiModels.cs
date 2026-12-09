using System;

// ============================================================
//  CashWorld — ApiModels.cs
//  Plain data classes matching the backend's JSON. Unity's
//  JsonUtility fills them by field name, so names must match
//  the API exactly (see docs/FISH_TABLE_SYSTEM.md in the backend).
// ============================================================

namespace CashWorld.Net
{
    // ── Auth ─────────────────────────────────────────────────
    [Serializable] public class LoginRequest   { public string username; public string password; }
    [Serializable] public class RefreshRequest { public string refreshToken; }
    [Serializable] public class UserInfo       { public string id; public string username; public string role; }
    [Serializable] public class WalletInfo     { public long points; }
    [Serializable] public class LoginResponse  { public string accessToken; public string refreshToken; public UserInfo user; public WalletInfo wallet; }
    [Serializable] public class RefreshResponse { public string accessToken; public string refreshToken; }

    /// <summary>Every error from the API: a code your game can switch on, and a message you can show players.</summary>
    [Serializable] public class ApiError
    {
        public string error;        // e.g. INSUFFICIENT_POINTS, DAILY_WIN_LIMIT, TABLE_MAX_BET, RATE_LIMIT, NETWORK
        public string message;      // human-readable, safe to show
        public int tableMaxBet;     // set on TABLE_MAX_BET
        public int allowance;       // set on NEAR_DAILY_LIMIT
        public int status;          // HTTP status (0 = no connection)
        public override string ToString() => $"{error}: {message}";
    }

    // ── Tables ───────────────────────────────────────────────
    [Serializable] public class TableWeapon { public int index; public string label; public int cost; }
    [Serializable] public class BetOption   { public int weapon; public string weaponLabel; public int multiplier; public int bet; public bool available; }
    [Serializable] public class FishInfo    { public string id; public string name; public int pays; public bool boss; public float captureChanceAtUncappedBet; }

    [Serializable] public class TableInfo
    {
        public string id;
        public string name;
        public float rtp;               // payback, e.g. 0.92
        public int maxBet;              // largest bet the table ever allows
        public int maxWinPerShot;       // largest single capture payout
        public TableWeapon[] weapons;   // weapons allowed here
        public int[] multipliers;       // multipliers allowed here
        public int denomination;
        public int tableMaxBet;         // largest bet allowed RIGHT NOW (drops when the pool is low)
        public BetOption[] bets;        // every weapon × multiplier with its bet and availability
        public FishInfo[] fish;         // roster: id, name, pays (× bet)
        public bool paused;
    }
    [Serializable] public class TablesResponse { public TableInfo[] tables; }
    [Serializable] public class TableResponse  { public TableInfo table; }

    // ── Shots ────────────────────────────────────────────────
    [Serializable] public class HitRequest { public int weapon; public int multiplier; public string fishId; public string shotId; }

    [Serializable] public class HitResult
    {
        public string shotId;
        public string tableId;
        public string fishId;
        public int weapon;
        public int multiplier;
        public int bet;               // points taken for this hit
        public bool captured;         // true = play the capture animation
        public long payout;           // points won (0 on a miss)
        public long potentialPayout;  // what a capture of this fish paid / would have paid
        public string cappedBy;       // null, "TABLE_MAX_WIN" or "DAILY_LIMIT"
        public long balance;          // player's points after this hit — always trust this
        public long dailyNet;         // net points won today
        public long dailyAllowance;   // points still winnable today
        public bool duplicate;        // true if this shotId was already processed (safe retry)
    }

    // ── Player ───────────────────────────────────────────────
    [Serializable] public class TodayStats  { public long bet; public long won; public long net; public int hits; public int captures; }
    [Serializable] public class LimitsInfo
    {
        public int dailyWinLimit; public long winAllowanceLeft;
        public int dailyRedeemLimit; public long redeemLeftToday;
        public int weeklyRedeemLimit; public long redeemLeftThisWeek;
        public int minRedemption; public string timezone;
    }
    [Serializable] public class PlayerSummary { public long points; public TodayStats today; public LimitsInfo limits; }

    // ── Rewards ──────────────────────────────────────────────
    [Serializable] public class Reward { public string id; public string name; public string description; public int pointsCost; public int stock; public string imageUrl; public bool isActive; }
    [Serializable] public class RewardsResponse { public Reward[] rewards; }
    [Serializable] public class RedeemRequest { public string rewardId; public string note; }
    [Serializable] public class RedeemResult { public string id; public string rewardName; public long points; public string status; public long balance; public long remainingToday; public long remainingThisWeek; }
    [Serializable] public class Redemption { public string id; public string rewardName; public long points; public string status; public string playerNote; public string adminNote; public string requestedAt; }
    [Serializable] public class RedemptionsResponse { public Redemption[] redemptions; }
}
