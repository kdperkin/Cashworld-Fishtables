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

        [Header("Balance in cents (local test balance $50.00)")]
        [SerializeField] private long coins = 5000;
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

        public event Action<long> OnCoinsChanged;
        public event Action<int> OnBetChanged;
        public event Action<int, float> OnComboChanged; // kept for the HUD; Galaxy Raid has no combo bonus
        public event Action<FishCreature, long> OnFishCaught;

        /// <summary>Balance in cents. $1.00 = 100.</summary>
        public long BalanceCents => coins;
        public long Coins => coins; // same value; kept for older callers
        public string BalanceText => GalaxyRaidRules.Money(coins);
        public int CurrentBet => _bets[Mathf.Clamp(currentBetIndex, 0, _bets.Length - 1)];
        public int Combo => 0;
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
            foreach (var b in GalaxyRaidRules.BetLadder)
                if (b >= minBet && b <= maxBet) list.Add(b);
            if (list.Count == 0) list.Add(Mathf.Max(1, minBet));
            _bets = list.ToArray();
            currentBetIndex = Mathf.Clamp(currentBetIndex, 0, _bets.Length - 1);
        }

        private void Start()
        {
            OnCoinsChanged?.Invoke(coins);
            OnBetChanged?.Invoke(CurrentBet);
            OnComboChanged?.Invoke(0, 0f);
        }

        /// <summary>Takes the bet for one shot. Free during bonus games.</summary>
        public bool TrySpendBet()
        {
            if (BonusModes.FreePlay) return true;
            int bet = CurrentBet;
            if (coins < bet) return false;
            coins -= bet;
            totalBet += bet;
            OnCoinsChanged?.Invoke(coins);
            return true;
        }

        public void AddCoins(long amount)
        {
            coins += amount;
            OnCoinsChanged?.Invoke(coins);
        }

        /// <summary>Pays a win (points x bet already worked out).</summary>
        public void AddWinnings(long amount, FishCreature fish)
        {
            if (amount <= 0) return;
            coins += amount;
            totalCoinsWon += amount;
            if (fish != null) totalFishCaught++;
            OnCoinsChanged?.Invoke(coins);
            OnFishCaught?.Invoke(fish, amount);
            BonusModes.OnWin(amount);
            SoundManager.Instance?.PlayCoin();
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
