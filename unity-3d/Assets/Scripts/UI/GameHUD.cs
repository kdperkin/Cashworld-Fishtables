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

            // Game-screen lines use the CashWorld letters. Balance, bet and buttons keep the plain font.
            var hint = GameObject.Find("ControlsHint");
            var hintText = hint != null ? hint.GetComponent<TMP_Text>() : null;
            if (hintText != null)
            {
                hintText.enableAutoSizing = true;
                hintText.fontSizeMax = Mathf.Max(hintText.fontSize, 26f);
                hintText.fontSizeMin = 12f;
                hintText.enableWordWrapping = false;
                CashWorldLetters.Apply(hintText, "CASHWORLD: GALAXY RAID   TAP TO SHOOT   WEAPON BUTTON SWITCHES CANNON / MACHINE GUN / LOCK-ON");
            }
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
                coinsText.text = $"BALANCE  {GalaxyRaidRules.Money(coins)}";
            }
        }

        private void UpdateBetDisplay(int bet)
        {
            if (betText != null)
            {
                betText.text = $"BET  {GalaxyRaidRules.Money(bet)}";
            }
        }

        private void UpdateComboDisplay(int count, float normalizedTime)
        {
            if (comboText != null)
            {
                if (count > 1)
                {
                    comboText.gameObject.SetActive(true);
                    CashWorldLetters.Apply(comboText, $"COMBO x{count}!");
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
                _playerCannon.CycleWeapon();
                UpdateAutoFireDisplay(_playerCannon.AutoFire);
            }
        }

        private void UpdateAutoFireDisplay(bool isAuto)
        {
            if (autoFireText != null)
            {
                var w = _playerCannon != null ? _playerCannon.CurrentWeapon : PlayerCannon.Weapon.Cannon;
                autoFireText.text = PlayerCannon.WeaponLabel(w);
                autoFireText.color = w == PlayerCannon.Weapon.Cannon ? Color.white : (w == PlayerCannon.Weapon.MachineGun ? new Color(1f, 0.75f, 0.2f) : new Color(0.3f, 1f, 0.5f));
            }
        }

        private void OnFishCaughtBanner(FishCreature fish, long reward)
        {
            // UI hook for high value catches
        }
    }
}
