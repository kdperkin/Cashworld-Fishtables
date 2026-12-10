using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FishShooter.Gameplay;

namespace FishShooter.UI
{
    public class GameHUD : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private TextMeshProUGUI betText;
        [SerializeField] private TextMeshProUGUI comboText;
        [SerializeField] private TextMeshProUGUI autoFireText;
        [SerializeField] private Image comboFillImage;
        [SerializeField] private Button betDownButton;
        [SerializeField] private Button betUpButton;
        [SerializeField] private Button maxBetButton;
        [SerializeField] private Button autoFireButton;

        private PlayerCannon _playerCannon;

        private void Start()
        {
            _playerCannon = Object.FindAnyObjectByType<PlayerCannon>();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnCoinsChanged += UpdateCoinsDisplay;
                GameManager.Instance.OnBetChanged += UpdateBetDisplay;
                GameManager.Instance.OnComboChanged += UpdateComboDisplay;
                GameManager.Instance.OnFishCaught += OnFishCaughtBanner;

                UpdateCoinsDisplay(GameManager.Instance.Coins);
                UpdateBetDisplay(GameManager.Instance.CurrentBet);
            }

            if (betDownButton != null) betDownButton.onClick.AddListener(() => GameManager.Instance?.DecreaseBet());
            if (betUpButton != null) betUpButton.onClick.AddListener(() => GameManager.Instance?.IncreaseBet());
            if (maxBetButton != null) maxBetButton.onClick.AddListener(() => GameManager.Instance?.SetMaxBet());
            if (autoFireButton != null) autoFireButton.onClick.AddListener(OnToggleAutoFire);

            UpdateComboDisplay(0, 0f);
            UpdateAutoFireDisplay(false);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnCoinsChanged -= UpdateCoinsDisplay;
                GameManager.Instance.OnBetChanged -= UpdateBetDisplay;
                GameManager.Instance.OnComboChanged -= UpdateComboDisplay;
                GameManager.Instance.OnFishCaught -= OnFishCaughtBanner;
            }
        }

        private void UpdateCoinsDisplay(long coins)
        {
            if (coinsText != null)
            {
                coinsText.text = $"POINTS  {coins:N0}";
            }
        }

        private void UpdateBetDisplay(int bet)
        {
            if (betText != null)
            {
                betText.text = $"BET: {bet:N0}";
            }
        }

        private void UpdateComboDisplay(int count, float normalizedTime)
        {
            if (comboText != null)
            {
                if (count > 1)
                {
                    comboText.gameObject.SetActive(true);
                    comboText.text = $"COMBO x{count}!";
                }
                else
                {
                    comboText.gameObject.SetActive(false);
                }
            }

            if (comboFillImage != null)
            {
                comboFillImage.fillAmount = normalizedTime;
                comboFillImage.gameObject.SetActive(count > 0);
            }
        }

        private void OnToggleAutoFire()
        {
            if (_playerCannon == null) _playerCannon = Object.FindAnyObjectByType<PlayerCannon>();
            if (_playerCannon != null)
            {
                _playerCannon.ToggleAutoFire();
                UpdateAutoFireDisplay(_playerCannon.AutoFire);
            }
        }

        private void UpdateAutoFireDisplay(bool isAuto)
        {
            if (autoFireText != null)
            {
                autoFireText.text = isAuto ? "AUTO: ON" : "AUTO: OFF";
                autoFireText.color = isAuto ? new Color(0.2f, 1f, 0.4f) : Color.white;
            }
        }

        private void OnFishCaughtBanner(FishCreature fish, long reward)
        {
            // UI hook for high value catches
        }
    }
}
