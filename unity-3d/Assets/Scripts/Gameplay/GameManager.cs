using System;
using UnityEngine;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Points balance, bets and wins for CashWorld: Galaxy Raid.
    /// Bets follow the operator settings in GalaxyRaidRules (min / max bet, bet ladder).
    /// This is the local balance used in the editor; the live game will take it from the CashWorld server.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>True while a full-screen feature (like the roulette) needs the player's tap.</summary>
        public static bool InputBlocked { get; set; }

        // No test money: the balance is $0 until the player signs in and the server balance loads.
        [Header("Balance in cents ($0 until the player signs in)")]
        [SerializeField] private long coins = 0;
        [SerializeField] private int currentBetIndex = 4;   // $2.00 on the ladder

        [Header("Operator settings (cents)")]
        [SerializeField] private OddsLevel oddsLevel = OddsLevel.Low;
        [Range(1, 26)] [SerializeField] private int chanceLevel = 4;
        [SerializeField] private int minBet = 10;     // $0.10
        [SerializeField] private int maxBet = 10000;  // $100.00

        [Header("Stats")]
        [SerializeField] private long totalFishCaught;
        [SerializeField] private long totalCoinsWon;
        [SerializeField] private long totalBet;

        private int[] _bets;

        // ---------- Server play ----------
        // Signed in: the server holds the balance and decides every shot. Bets are whole dollars.
        public static readonly int[] ServerBetLadder = { 100, 200, 300, 500, 1000, 1500, 2000, 3000, 5000, 10000 };
        public static bool ServerMode => CashWorldServer.Online;
        private long _serverBalanceCents;   // last balance the server reported
        private long _unshownWinCents;      // wins the server paid that the net has not shown yet
        private int _shotsInFlight;         // shots sent to the server with no answer yet
        private bool _capBannerShown;

        public event Action<long> OnCoinsChanged;
        public event Action<int> OnBetChanged;
        public event Action<int, float> OnComboChanged; // kept for the HUD; Galaxy Raid has no combo bonus
        public event Action<FishCreature, long> OnFishCaught;

        /// <summary>Balance in cents. $1.00 = 100.</summary>
        public long BalanceCents => coins;
        public long Coins => coins; // same value; kept for older callers
        public string BalanceText => GalaxyRaidRules.Money(coins);
        public int CurrentBet => _bets[Mathf.Clamp(currentBetIndex, 0, _bets.Length - 1)];

        /// <summary>Multiplier blaster (x1/x2/x3): a shot costs and pays this many times the bet, so the odds stay fair.</summary>
        public static int ShotMultiplier = 1;
        /// <summary>The bet actually spent and paid on a shot, after the multiplier blaster.</summary>
        public int EffectiveBet => CurrentBet * Mathf.Clamp(ShotMultiplier, 1, 3);
        public int Combo => 0;

        /// <summary>Skill cooldowns and armed state (Freeze, Laser, Bomb). Used only when GalaxyRaidFeatures.FishingGrounds is on.</summary>
        public GalaxyRaidSkills Skills { get; } = new GalaxyRaidSkills();

        /// <summary>The fishing ground in play. Fixed to the first ground while the flag is off.</summary>
        public FishingGround Ground { get; private set; } = GalaxyRaidGrounds.All[0];

        /// <summary>Switches the ground. Ignored while GalaxyRaidFeatures.FishingGrounds is off.</summary>
        public bool TrySetGround(string id)
        {
            if (!GalaxyRaidFeatures.FishingGrounds) return false;
            var g = GalaxyRaidGrounds.Get(id);
            if (g == null) return false;
            Ground = g;
            return true;
        }

        public long TotalWon => totalCoinsWon;
        public long TotalBet => totalBet;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InputBlocked = false;
            coins = 0;   // always start at $0: the real balance loads after sign-in (an old $50 test value is still saved in the scene)
            ApplySettings();
        }

        private void OnValidate()
        {
            if (Application.isPlaying) ApplySettings();
        }

        private void ApplySettings()
        {
            GalaxyRaidRules.Odds = oddsLevel;
            GalaxyRaidRules.ChanceLevel = chanceLevel;
            GalaxyRaidRules.MinBet = minBet;
            GalaxyRaidRules.MaxBet = maxBet;

            var list = new System.Collections.Generic.List<int>();
            if (ServerMode) list.AddRange(ServerBetLadder);
            else foreach (var b in GalaxyRaidRules.BetLadder)
                if (b >= minBet && b <= maxBet) list.Add(b);
            if (list.Count == 0) list.Add(Mathf.Max(1, minBet));
            _bets = list.ToArray();
            currentBetIndex = Mathf.Clamp(currentBetIndex, 0, _bets.Length - 1);
        }

        private void OnEnable() { CashWorldServer.BalanceUpdated += OnServerBalance; }
        private void OnDisable() { CashWorldServer.BalanceUpdated -= OnServerBalance; }

        /// <summary>Server balance from the poll (in dollars). Applied only between shots, so a bet in flight is never overwritten.</summary>
        private void OnServerBalance(long dollars)
        {
            if (!ServerMode) return;
            long cents = dollars * 100;
            if (_shotsInFlight == 0 && _unshownWinCents == 0 && _queuedCents == 0)
            {
                coins = cents; _serverBalanceCents = cents;
                OnCoinsChanged?.Invoke(coins);
            }
        }

        private void Start()
        {
            OnCoinsChanged?.Invoke(coins);
            OnBetChanged?.Invoke(CurrentBet);
            OnComboChanged?.Invoke(0, 0f);
            PayoutLimits.OnPlayerLockedOut += ShowCongratulations;
        }

        private void OnDestroy()
        {
            PayoutLimits.OnPlayerLockedOut -= ShowCongratulations;
        }

        private void ShowCongratulations()
        {
            // Local test: the real game sends the player to the redeem page here
            RaidBanner.Show($"YOU REACHED TODAY'S {GalaxyRaidRules.Money(PayoutLimits.PlayerDailyCapCents)} WINNINGS LIMIT. REDEEM YOUR BALANCE. PLAY RESUMES TOMORROW.", new Color(1f, 0.85f, 0.2f), 6f);
            Debug.Log($"[GalaxyRaid] Player reached the {GalaxyRaidRules.Money(PayoutLimits.PlayerDailyCapCents)} daily limit. Send to the redeem page.");
        }

        // ---------- Payout pacing ----------
        // Each shot has a budget of MaxPayoutPerShotCents paid directly.
        // Anything above that waits in a queue and is released evenly over PayoutReleaseSeconds.
        public const long BigWinCents = 5000;   // $50 and up gets the BIG WIN celebration
        private long _shotPaidCents;   // paid directly during the current shot
        private long _queuedCents;     // waiting to be released

        /// <summary>Money still waiting in the payout queue (cents).</summary>
        public long QueuedCents => _queuedCents;

        /// <summary>Takes the bet for one shot. Free during bonus games. Each shot starts a fresh payout budget.</summary>
        public bool TrySpendBet()
        {
            _shotPaidCents = 0;
            if (ServerMode)
            {
                // The server takes the bet and applies every limit. Here the bet only leaves the display.
                int sb = EffectiveBet;
                if (coins < sb) return false;
                coins -= sb;
                totalBet += sb;
                _shotsInFlight++;
                OnCoinsChanged?.Invoke(coins);
                return true;
            }
            if (PayoutLimits.PlayerLockedOut)
            {
                RaidBanner.Show("DAILY WINNINGS LIMIT REACHED. REDEEM YOUR BALANCE. PLAY RESUMES TOMORROW.", new Color(1f, 0.6f, 0.2f), 3f);
                return false;
            }
            if (BonusModes.FreePlay) return true;
            int bet = EffectiveBet;
            if (coins < bet) return false;
            coins -= bet;
            totalBet += bet;
            PayoutLimits.RecordBet(bet);
            OnCoinsChanged?.Invoke(coins);
            return true;
        }

        public void AddCoins(long amount)
        {
            coins += amount;
            OnCoinsChanged?.Invoke(coins);
        }

        /// <summary>
        /// Pays a win in cents. Up to MaxPayoutPerShotCents is paid right away for this shot;
        /// anything above that is queued and paid out over the next few seconds.
        /// </summary>
        /// <summary>Switches to the server balance after sign-in (cents).</summary>
        public void UseServerBalance(long cents)
        {
            coins = cents;
            _serverBalanceCents = cents;
            _unshownWinCents = 0; _shotsInFlight = 0; _queuedCents = 0; _capBannerShown = false;
            ApplySettings();
            OnCoinsChanged?.Invoke(coins);
            OnBetChanged?.Invoke(CurrentBet);
        }

        /// <summary>Back to the local test balance and bet ladder (offline play or after sign-out).</summary>
        public void UseLocalBalance()
        {
            coins = 0;   // signed out: no test balance
            _unshownWinCents = 0; _shotsInFlight = 0; _queuedCents = 0;
            ApplySettings();
            OnCoinsChanged?.Invoke(coins);
            OnBetChanged?.Invoke(CurrentBet);
        }

        /// <summary>Editor demo autopilot only (CashWorld > Demo menu): a $50.00 practice balance. Players never see this.</summary>
        public void UseDemoBalance()
        {
            UseLocalBalance();
            coins = 5000;
            OnCoinsChanged?.Invoke(coins);
        }

        /// <summary>The server answered a shot. Failed shots give the bet back on screen (the server took nothing).</summary>
        public void OnServerResult(ShotTicket t)
        {
            _shotsInFlight = Math.Max(0, _shotsInFlight - 1);
            if (t.Failed)
            {
                coins += t.BetCents;
                totalBet -= t.BetCents;
                OnCoinsChanged?.Invoke(coins);
                RaidBanner.Show(("SHOT NOT PLAYED: " + t.Error).ToUpper(), new Color(1f, 0.5f, 0.3f), 2.5f);
                return;
            }
            _serverBalanceCents = t.BalanceCents;
            _unshownWinCents += t.WinCents;
            if (t.JackpotCents > 0) JackpotPopup.Show(string.IsNullOrEmpty(t.JackpotTier) ? "JACKPOT" : t.JackpotTier.ToUpper() + " JACKPOT", t.JackpotCents);
            if (t.DailyCapReached && !_capBannerShown)
            {
                _capBannerShown = true;
                RaidBanner.Show("YOU REACHED TODAY'S WINNINGS LIMIT. BIG CHARACTERS PAY AGAIN TOMORROW. SMALL ONES CAN STILL PAY.", new Color(1f, 0.85f, 0.2f), 6f);
            }
        }

        public void AddWinnings(long amount, FishCreature fish) => AddWinnings(amount, fish, false);

        /// <summary>fromServer = the amount came from the server's answer to a shot.</summary>
        public void AddWinnings(long amount, FishCreature fish, bool fromServer)
        {
            if (amount <= 0) return;
            if (ServerMode && !fromServer) return;   // only the server pays while signed in
            // Jackpot roulette catches get the jackpot sound.
            if (fish != null && fish.Def != null && fish.Def.Special == SpecialKind.JackpotRoulette)
                FishShooter.Audio.SoundManager.Instance?.PlayJackpot();
            if (fromServer) _unshownWinCents = Math.Max(0, _unshownWinCents - amount);
            // Hard limit: no single payment above the per-catch cap (feature and bonus totals included)
            if (!fromServer)
            {
                amount = Math.Min(amount, GalaxyRaidRules.CatchCapCents(fish != null ? fish.Def : null));
                // Daily player cap and house daily/weekly caps. Anything beyond these is not paid.
                amount = PayoutLimits.Allow(amount);
                if (amount <= 0) return;
                PayoutLimits.Record(amount);
            }

            long room = Math.Max(0, GalaxyRaidRules.MaxPayoutPerShotCents - _shotPaidCents);
            long direct = Math.Min(amount, room);
            long overflow = amount - direct;

            _shotPaidCents += direct;
            _queuedCents += overflow;

            // Stats and bonus tracking count the full win, whether it is paid now or queued
            totalCoinsWon += amount;
            if (fish != null) totalFishCaught++;
            OnFishCaught?.Invoke(fish, amount);
            BonusModes.OnWin(amount);

            if (direct > 0) CreditNow(direct);
            if (overflow > 0) Debug.Log($"[GalaxyRaid] {GalaxyRaidRules.Money(overflow)} queued, paid over {GalaxyRaidRules.PayoutReleaseSeconds:0}s.");
            SoundManager.Instance?.PlayCoin();

            // Big wins get their own celebration. Boss catches already show their own banner.
            if (amount >= BigWinCents && (fish == null || !fish.IsBoss))
            {
                RaidBanner.ShowWin("BIG WIN", amount, new Color(1f, 0.85f, 0.2f), 2.6f);
                SideBlasters.Instance?.Celebrate();
                SoundManager.Instance?.PlayCatch(true);
            }
        }

        private void CreditNow(long cents)
        {
            coins += cents;
            OnCoinsChanged?.Invoke(coins);
        }

        private void Update()
        {
            // Server play: once every shot is answered and every win shown, match the server balance exactly.
            if (ServerMode && _shotsInFlight == 0 && _unshownWinCents == 0 && _queuedCents == 0 && coins != _serverBalanceCents)
            {
                coins = _serverBalanceCents;
                OnCoinsChanged?.Invoke(coins);
            }
            if (_queuedCents <= 0) return;
            // Release at a steady rate: at least one shot's budget per release window,
            // faster only if the queue is large, so the queue empties in roughly PayoutReleaseSeconds.
            double perSecond = Math.Max(
                GalaxyRaidRules.MaxPayoutPerShotCents / (double)GalaxyRaidRules.PayoutReleaseSeconds,
                _queuedCents / (double)GalaxyRaidRules.PayoutReleaseSeconds);
            long release = Math.Min(_queuedCents, Math.Max(1, (long)Math.Ceiling(perSecond * Time.deltaTime)));
            _queuedCents -= release;
            CreditNow(release);
        }

        /// <summary>Older name for AddWinnings.</summary>
        public void RegisterFishCatch(FishCreature fish, long rewardValue) => AddWinnings(rewardValue, fish);

        // POWER button: switch bet (wraps around like the cabinet)
        public void IncreaseBet()
        {
            currentBetIndex = currentBetIndex >= _bets.Length - 1 ? 0 : currentBetIndex + 1;
            OnBetChanged?.Invoke(CurrentBet);
            SoundManager.Instance?.PlayBetChange();
        }

        public void DecreaseBet()
        {
            currentBetIndex = currentBetIndex <= 0 ? _bets.Length - 1 : currentBetIndex - 1;
            OnBetChanged?.Invoke(CurrentBet);
            SoundManager.Instance?.PlayBetChange();
        }

        public void SetMaxBet()
        {
            currentBetIndex = _bets.Length - 1;
            OnBetChanged?.Invoke(CurrentBet);
            SoundManager.Instance?.PlayBetChange();
        }
    }
}
