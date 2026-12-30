using System;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Payout limits for CashWorld: Galaxy Raid.
    ///   PLAYER  : winnings capped at $500 per day. Reaching it locks the player out until the next day.
    ///             Any balance left over rolls into the next day.
    ///   HOUSE   : payouts capped at $1,000 per day and $3,000 per week. As the house nears a limit,
    ///             the catch odds drop so the house pays less for the rest of the period.
    /// Days reset at midnight America/New_York. Weeks start Monday.
    ///
    /// This is the local version for testing in Unity. The live game must enforce these totals on the server,
    /// because only the server sees every player's totals.
    /// </summary>
    public static class PayoutLimits
    {
        // Per-player daily winnings cap depends on the house cap mode
        public const long PlayerDailyCapFixedCents = 50000;       // $500 per player per day (Fixed)
        public const long PlayerDailyCapScaledCents = 100000;     // $1,000 per player per day (ScaleWithPlay)
        public const long PlayerDailyCapUnlimitedCents = 500000;  // $5,000 per player per day (Unlimited)

        /// <summary>The per-player daily winnings cap in effect for the current house cap mode.</summary>
        public static long PlayerDailyCapCents
        {
            get
            {
                if (Mode == HouseCapMode.ScaleWithPlay) return PlayerDailyCapScaledCents;
                if (Mode == HouseCapMode.Unlimited) return PlayerDailyCapUnlimitedCents;
                return PlayerDailyCapFixedCents;
            }
        }
        public const long HouseDailyCapCents = 100000;    // $1,000 per day, all players
        public const long HouseWeeklyCapCents = 300000;   // $3,000 per week, all players

        // Weekly reserve: Monday through Friday the house pays at most this share of the weekly cap.
        // The rest is held for Saturday and Sunday.
        public const float WeeklyReserveShare = 0.80f;

        // Disclosure shown to players. The redeem page and the front-of-game policy use these lines.
        public static string RedeemNotice
        {
            get
            {
                string house = Mode == HouseCapMode.Fixed
                    ? "House payout limits: $1,000 per day and $3,000 per week, shared by all players. "
                    : Mode == HouseCapMode.ScaleWithPlay
                        ? "House payout limits: $5,000 per day and $15,000 per week, shared by all players. "
                        : "";
                return $"You can win up to {GalaxyRaidRules.Money(PlayerDailyCapCents)} per player per day. " +
                       "Once you reach it, you can redeem your balance, and play resumes the next day with your remaining balance. " +
                       house +
                       "Days reset at midnight Eastern time (America/New_York).";
            }
        }

        public static string FrontPolicy =>
            $"Winnings limit: {GalaxyRaidRules.Money(PlayerDailyCapCents)} per player per day. Redeem anytime. Play resumes the next day.";

        /// <summary>
        /// How the house caps work. Fixed: the $1,000/day and $3,000/week caps are flat.
        /// ScaleWithPlay: the house budget grows with what players wager (budget = wagers x RTP),
        /// and the $1,000/$3,000 numbers become maximums.
        /// Set by the admin section on the server. Local test value is stored in PlayerPrefs.
        /// </summary>
        public enum HouseCapMode { Fixed, ScaleWithPlay, Unlimited }

        /// <summary>Floor for a scaled budget, so the first bets of a day can still pay out.</summary>
        public const long MinScaledBudgetCents = 5000;   // $50
        /// <summary>Maximums used in ScaleWithPlay mode.</summary>
        public const long ScaledDailyMaxCents = 500000;    // $5,000 per day
        public const long ScaledWeeklyMaxCents = 1500000;  // $15,000 per week (assumed 3x the daily max)
        /// <summary>Stand-in for "no limit" in Unlimited mode.</summary>
        public const long UnlimitedCents = long.MaxValue / 4;

        private static HouseCapMode _mode = HouseCapMode.Fixed;
        private static bool _modeLoaded;

        public static HouseCapMode Mode
        {
            get
            {
                if (!_modeLoaded)
                {
                    _modeLoaded = true;
                    try
                    {
                        string saved = PlayerPrefs.GetString("HS_mode", "Fixed");
                        _mode = saved == "ScaleWithPlay" ? HouseCapMode.ScaleWithPlay
                              : saved == "Unlimited" ? HouseCapMode.Unlimited
                              : HouseCapMode.Fixed;
                    }
                    catch { _mode = HouseCapMode.Fixed; }
                }
                return _mode;
            }
            set
            {
                _mode = value;
                _modeLoaded = true;
                PlayerPrefs.SetString("HS_mode", value.ToString());
                PlayerPrefs.Save();
            }
        }

        /// <summary>Fired once, when a player reaches their daily cap.</summary>
        public static event Action OnPlayerLockedOut;

        /// <summary>
        /// Test only. When true, time-of-day pacing is ignored so settings tests give the same result at any hour.
        /// Never set this in a shipped build.
        /// </summary>
        public static bool TestIgnorePacing = false;

        /// <summary>
        /// Live pace switch, read from the server at start (see PacingSettings). Default on, so the game
        /// paces payouts if the server can't be reached.
        /// </summary>
        public static bool ServerPacingEnabled = true;

        private static bool _loaded;
        private static string _playerDay = "", _houseDay = "", _houseWeek = "";
        private static long _playerDayWon, _houseDayPaid, _houseWeekPaid;
        private static long _playerDayBet, _houseDayTaken, _houseWeekTaken;   // bets taken (wagers)

        // ---------- Time (Eastern) ----------

        private static TimeZoneInfo Eastern()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }
            catch
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); }
                catch { return TimeZoneInfo.Utc; }
            }
        }

        private static DateTime NowEastern => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Eastern());

        private static string DayKey(DateTime eastern) => eastern.ToString("yyyy-MM-dd");

        private static string WeekKey(DateTime eastern)
        {
            int sinceMonday = ((int)eastern.DayOfWeek + 6) % 7;   // Monday = 0 ... Sunday = 6
            return eastern.Date.AddDays(-sinceMonday).ToString("yyyy-MM-dd");
        }

        // ---------- Storage (local test; replace with server calls) ----------

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _playerDay = PlayerPrefs.GetString("PL_day", "");
            _playerDayWon = long.TryParse(PlayerPrefs.GetString("PL_won", "0"), out var pw) ? pw : 0;
            _houseDay = PlayerPrefs.GetString("HS_day", "");
            _houseDayPaid = long.TryParse(PlayerPrefs.GetString("HS_dayPaid", "0"), out var hd) ? hd : 0;
            _houseWeek = PlayerPrefs.GetString("HS_week", "");
            _houseWeekPaid = long.TryParse(PlayerPrefs.GetString("HS_weekPaid", "0"), out var hw) ? hw : 0;
            _playerDayBet = long.TryParse(PlayerPrefs.GetString("PL_bet", "0"), out var pb) ? pb : 0;
            _houseDayTaken = long.TryParse(PlayerPrefs.GetString("HS_dayTaken", "0"), out var ht) ? ht : 0;
            _houseWeekTaken = long.TryParse(PlayerPrefs.GetString("HS_weekTaken", "0"), out var hwt) ? hwt : 0;
            RollPeriods();
        }

        /// <summary>Starts fresh counters when the Eastern day or week has changed.</summary>
        private static void RollPeriods()
        {
            var now = NowEastern;
            string day = DayKey(now), week = WeekKey(now);
            if (_playerDay != day) { _playerDay = day; _playerDayWon = 0; _playerDayBet = 0; }
            if (_houseDay != day) { _houseDay = day; _houseDayPaid = 0; _houseDayTaken = 0; }
            if (_houseWeek != week) { _houseWeek = week; _houseWeekPaid = 0; _houseWeekTaken = 0; }
        }

        private static void Save()
        {
            PlayerPrefs.SetString("PL_day", _playerDay);
            PlayerPrefs.SetString("PL_won", _playerDayWon.ToString());
            PlayerPrefs.SetString("HS_day", _houseDay);
            PlayerPrefs.SetString("HS_dayPaid", _houseDayPaid.ToString());
            PlayerPrefs.SetString("HS_week", _houseWeek);
            PlayerPrefs.SetString("HS_weekPaid", _houseWeekPaid.ToString());
            PlayerPrefs.SetString("PL_bet", _playerDayBet.ToString());
            PlayerPrefs.SetString("HS_dayTaken", _houseDayTaken.ToString());
            PlayerPrefs.SetString("HS_weekTaken", _houseWeekTaken.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>Clears all saved and in-memory totals. For local testing only. Not used in the live game.</summary>
        public static void ResetLocalTestState()
        {
            foreach (var k in new[] { "PL_day", "PL_won", "PL_bet", "HS_day", "HS_dayPaid", "HS_dayTaken", "HS_week", "HS_weekPaid", "HS_weekTaken" }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            _loaded = false;
            _playerDay = _houseDay = _houseWeek = "";
            _playerDayWon = _houseDayPaid = _houseWeekPaid = 0;
            _playerDayBet = _houseDayTaken = _houseWeekTaken = 0;
        }

        // ---------- Public state ----------

        /// <summary>Winnings the player has today (cents).</summary>
        public static long PlayerWonToday { get { Load(); RollPeriods(); return _playerDayWon; } }

        /// <summary>Editor sample-scene testing only (never in server play or a built game): limits and pacing off, odds raised.</summary>
        public static bool SampleHighPace => Application.isEditor && GalaxyRaidFeatures.SampleHighPace && !CashWorldServer.Online;

        public static bool PlayerLockedOut => !SampleHighPace && PlayerWonToday >= PlayerDailyCapCents;

        /// <summary>Bets the player has placed today (cents).</summary>
        public static long PlayerWageredToday { get { Load(); RollPeriods(); return _playerDayBet; } }

        /// <summary>Player's net loss today = wagered minus won (cents). Negative means the player is ahead.</summary>
        public static long PlayerNetLossToday { get { Load(); RollPeriods(); return _playerDayBet - _playerDayWon; } }

        /// <summary>House net today = bets taken minus paid out (cents). This is the house's gross take.</summary>
        public static long HouseNetToday { get { Load(); RollPeriods(); return _houseDayTaken - _houseDayPaid; } }
        public static long HouseNetThisWeek { get { Load(); RollPeriods(); return _houseWeekTaken - _houseWeekPaid; } }

        /// <summary>Records a bet that was taken from the player. Call with the bet amount in cents.</summary>
        public static void RecordBet(long bet)
        {
            if (bet <= 0) return;
            Load(); RollPeriods();
            _playerDayBet += bet;
            _houseDayTaken += bet;
            _houseWeekTaken += bet;
            Save();
        }

        /// <summary>How much the house has paid today and this week (cents).</summary>
        public static long HousePaidToday { get { Load(); RollPeriods(); return _houseDayPaid; } }
        public static long HousePaidThisWeek { get { Load(); RollPeriods(); return _houseWeekPaid; } }

        /// <summary>
        /// The weekly house cap in effect right now. Monday through Friday it is the reserve share
        /// of the weekly cap; Saturday and Sunday it is the full cap.
        /// </summary>
        private static long EffectiveWeeklyCapCents(DateTime eastern)
        {
            if (Mode == HouseCapMode.Unlimited) return UnlimitedCents;
            long baseCap = Mode == HouseCapMode.ScaleWithPlay ? ScaledWeeklyMaxCents : HouseWeeklyCapCents;
            bool weekend = eastern.DayOfWeek == DayOfWeek.Saturday || eastern.DayOfWeek == DayOfWeek.Sunday;
            return weekend ? baseCap : (long)(baseCap * WeeklyReserveShare);
        }

        /// <summary>
        /// The house's target payout for today: the daily cap, or an even share of the weekly
        /// budget on weekdays (whichever is smaller).
        /// </summary>
        /// <summary>Today's house payout budget (cents). Fixed: the daily cap. Scaled: wagers today x RTP, up to the cap.</summary>
        private static long DailyBudgetCents()
        {
            if (Mode == HouseCapMode.Fixed) return HouseDailyCapCents;
            if (Mode == HouseCapMode.Unlimited) return UnlimitedCents;
            long scaled = (long)(_houseDayTaken * GalaxyRaidRules.Rtp);
            return Math.Max(MinScaledBudgetCents, Math.Min(ScaledDailyMaxCents, scaled));
        }

        /// <summary>This week's house payout budget (cents). Same rule as the daily budget, using the weekly reserve cap.</summary>
        private static long WeeklyBudgetCents(DateTime eastern)
        {
            long cap = EffectiveWeeklyCapCents(eastern);
            if (Mode == HouseCapMode.Fixed || Mode == HouseCapMode.Unlimited) return cap;
            long scaled = (long)(_houseWeekTaken * GalaxyRaidRules.Rtp);
            return Math.Max(MinScaledBudgetCents, Math.Min(cap, scaled));
        }

        private static long DailyTargetCents(DateTime eastern)
        {
            bool weekend = eastern.DayOfWeek == DayOfWeek.Saturday || eastern.DayOfWeek == DayOfWeek.Sunday;
            // Scale with play uses its own daily ceiling; Fixed uses the house daily cap.
            long ceiling = Mode == HouseCapMode.ScaleWithPlay ? ScaledDailyMaxCents : HouseDailyCapCents;
            return weekend ? ceiling : Math.Min(ceiling, EffectiveWeeklyCapCents(eastern) / 5);
        }

        /// <summary>
        /// Even pacing across the day. Compares what has been paid so far with a straight line to the
        /// daily target, allowing 10% above the line plus a $25 grace. Ahead of pace, odds ease off.
        /// </summary>
        private static float PaceMultiplier(DateTime eastern)
        {
            if (TestIgnorePacing || !ServerPacingEnabled) return 1f;
            double dayFraction = eastern.TimeOfDay.TotalSeconds / 86400.0;
            double allowedByNow = DailyTargetCents(eastern) * dayFraction * 1.10 + 2500;
            if (Mode == HouseCapMode.Unlimited || _houseDayPaid <= allowedByNow) return 1f;
            return Mathf.Clamp((float)(allowedByNow / _houseDayPaid), 0.25f, 1f);
        }

        /// <summary>1 = normal odds. Eases off as the house nears its limits, and when it runs ahead of an even pace.</summary>
        public static float OddsMultiplier
        {
            get
            {
                if (SampleHighPace) return GalaxyRaidFeatures.SamplePaceBoost;
                Load(); RollPeriods();
                var now = NowEastern;
                float dayUse = (float)_houseDayPaid / DailyBudgetCents();
                float weekUse = (float)_houseWeekPaid / WeeklyBudgetCents(now);
                float used = Mathf.Max(dayUse, weekUse);
                // Fixed mode: full odds until half the limit is used, then ramp down to zero at the limit.
                // Scaled mode: the budget already follows wagers, so the limit is enforced by Allow() instead.
                float limitFactor = Mode == HouseCapMode.Fixed
                    ? Mathf.Clamp01((1f - used) / 0.5f)
                    : 1f;
                return limitFactor * PaceMultiplier(now);
            }
        }

        // ---------- Applying limits ----------

        /// <summary>The most that can be paid right now for a win of this size (cents).</summary>
        public static long Allow(long amount)
        {
            Load(); RollPeriods();
            if (amount <= 0) return 0;
            if (SampleHighPace) return amount;
            long playerRoom = PlayerLockedOut ? 0 : Math.Max(0, PlayerDailyCapCents - _playerDayWon);
            long dayRoom = Math.Max(0, DailyBudgetCents() - _houseDayPaid);
            long weekRoom = Math.Max(0, WeeklyBudgetCents(NowEastern) - _houseWeekPaid);
            return Math.Min(amount, Math.Min(playerRoom, Math.Min(dayRoom, weekRoom)));
        }

        /// <summary>House payout room left today and this week, in cents. Player caps are not included.</summary>
        public static long HouseRoomCents()
        {
            Load(); RollPeriods();
            var now = NowEastern;
            return Math.Max(0, Math.Min(DailyBudgetCents() - _houseDayPaid, WeeklyBudgetCents(now) - _houseWeekPaid));
        }

        /// <summary>Records a payout that was made. Call with the amount actually paid.</summary>
        public static void Record(long paid)
        {
            if (paid <= 0) return;
            Load(); RollPeriods();
            bool wasLocked = PlayerLockedOut;
            _playerDayWon += paid;
            _houseDayPaid += paid;
            _houseWeekPaid += paid;
            Save();
            if (!wasLocked && PlayerLockedOut) OnPlayerLockedOut?.Invoke();
        }
    }
}
