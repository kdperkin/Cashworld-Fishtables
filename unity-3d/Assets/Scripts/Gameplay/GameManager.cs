using System;
using UnityEngine;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Economy Settings")]
        [SerializeField] private long coins = 5000;
        [SerializeField] private int[] betTiers = { 10, 20, 50, 100, 200, 500, 1000 };
        [SerializeField] private int currentBetIndex = 1; // Default: 20

        [Header("Stats")]
        [SerializeField] private long totalFishCaught = 0;
        [SerializeField] private long totalCoinsWon = 0;
        [SerializeField] private int comboCount = 0;
        [SerializeField] private float comboTimer = 0f;
        [SerializeField] private float comboTimeout = 4.0f;

        public event Action<long> OnCoinsChanged;
        public event Action<int> OnBetChanged;
        public event Action<int, float> OnComboChanged; // count, remaining normalized time
        public event Action<FishCreature, long> OnFishCaught;

        public long Coins => coins;
        public int CurrentBet => betTiers[Mathf.Clamp(currentBetIndex, 0, betTiers.Length - 1)];
        public int Combo => comboCount;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            OnCoinsChanged?.Invoke(coins);
            OnBetChanged?.Invoke(CurrentBet);
        }

        private void Update()
        {
            if (comboCount > 0)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f)
                {
                    comboCount = 0;
                    OnComboChanged?.Invoke(0, 0f);
                }
                else
                {
                    OnComboChanged?.Invoke(comboCount, comboTimer / comboTimeout);
                }
            }
        }

        public bool TrySpendBet()
        {
            int bet = CurrentBet;
            if (coins >= bet)
            {
                coins -= bet;
                OnCoinsChanged?.Invoke(coins);
                return true;
            }
            
            // Auto refill if empty for arcade continuous fun
            if (coins < 10)
            {
                AddCoins(1000);
            }
            return false;
        }

        public void AddCoins(long amount)
        {
            coins += amount;
            totalCoinsWon += amount;
            OnCoinsChanged?.Invoke(coins);
        }

        public void RegisterFishCatch(FishCreature fish, long rewardValue)
        {
            comboCount++;
            comboTimer = comboTimeout;

            float comboMultiplier = 1.0f + Mathf.Min(comboCount * 0.1f, 1.5f);
            long finalReward = Mathf.RoundToInt(rewardValue * comboMultiplier);

            AddCoins(finalReward);
            totalFishCaught++;

            OnFishCaught?.Invoke(fish, finalReward);
            OnComboChanged?.Invoke(comboCount, 1.0f);

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayCatch(fish.IsBoss);
                SoundManager.Instance.PlayCoin();
            }
        }

        public void IncreaseBet()
        {
            if (currentBetIndex < betTiers.Length - 1)
            {
                currentBetIndex++;
                OnBetChanged?.Invoke(CurrentBet);
                SoundManager.Instance?.PlayBetChange();
            }
        }

        public void DecreaseBet()
        {
            if (currentBetIndex > 0)
            {
                currentBetIndex--;
                OnBetChanged?.Invoke(CurrentBet);
                SoundManager.Instance?.PlayBetChange();
            }
        }

        public void SetMaxBet()
        {
            currentBetIndex = betTiers.Length - 1;
            OnBetChanged?.Invoke(CurrentBet);
            SoundManager.Instance?.PlayBetChange();
        }
    }
}
