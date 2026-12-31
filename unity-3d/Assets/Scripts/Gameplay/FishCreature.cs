using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishShooter.Audio;
using TMPro;

namespace FishShooter.Gameplay
{
    public enum CaptureSource { Player, Effect }

    /// <summary>
    /// A character swimming through the galaxy. Nets roll a catch chance from the pay table (see GalaxyRaidRules);
    /// a catch pays points x bet, shows the win, and starts the character's special attack if it has one.
    /// </summary>
    public class FishCreature : MonoBehaviour
    {
        public static readonly List<FishCreature> Active = new List<FishCreature>();

        [Header("Character")]
        [SerializeField] private string characterId;

        [Header("Legacy (used only when no character id is set)")]
        [SerializeField] private string speciesName = "Cosmic Fish";
        [SerializeField] private int baseRewardMultiplier = 5;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool isBoss = false;
        [SerializeField] private Color rewardColor = new Color(1.0f, 0.85f, 0.2f);

        private Renderer[] _renderers;
        private MaterialPropertyBlock _propBlock;
        private Coroutine _flashCoroutine;
        private bool _isDead;
        private Vector3 _baseScale;
        private CharacterDef _def;

        public CharacterDef Def => _def ??= GalaxyRaidPaytable.Get(characterId);
        public string CharacterId => characterId;
        public FishVariant Variant { get; private set; }
        public string SpeciesName => Def != null ? Def.Name : speciesName;
        public int BaseRewardMultiplier => Def != null ? Def.MaxPoints(GalaxyRaidRules.Odds) : baseRewardMultiplier;
        public bool IsBoss => Def != null ? Def.IsBoss : isBoss;
        public bool IsDead => _isDead;
        public float HealthNormalized => _isDead ? 0f : 1f;
        public Color RewardColor => Def != null ? Def.Glow : rewardColor;

        /// <summary>Approximate size of the character in world units.</summary>
        public float Radius
        {
            get
            {
                var sc = GetComponent<SphereCollider>();
                if (sc == null) return 1f;
                Vector3 s = transform.lossyScale;
                return sc.radius * Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            }
        }

        public event Action<FishCreature> OnDied;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _propBlock = new MaterialPropertyBlock();
            _baseScale = transform.localScale;

            if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
            {
                var col = gameObject.AddComponent<SphereCollider>();
                col.radius = 1.0f;
            }
        }

        private void OnEnable() { if (!_isDead && !Active.Contains(this)) Active.Add(this); }
        private void OnDisable() { Active.Remove(this); }

        // ---------------- Setup ----------------

        public void SetCharacter(string id)
        {
            characterId = id;
            _def = GalaxyRaidPaytable.Get(id);
            BuildValueTag();
        }

        // ---------------- Value tag ----------------
        // A small label above each character showing its points (x bet), so valuable characters are easy to spot.

        private TextMeshPro _tag;
        private const float TagWorldScale = 0.35f;

        private void BuildValueTag()
        {
            if (_tag != null) Destroy(_tag.gameObject);
            // Prefabs carry a ValueTag saved when they were built; the script never updates that copy, so it
            // flips with the character and reads backwards ("Ɛx"). Remove it and keep only the live tag.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name == "ValueTag") { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            }
            if (Def == null) return;

            var go = new GameObject("ValueTag");
            go.transform.SetParent(transform, false);
            _tag = go.AddComponent<TextMeshPro>();
            _tag.alignment = TextAlignmentOptions.Center;
            _tag.fontSize = 7.5f;   // a little bigger so values read during busy moments
            _tag.textWrappingMode = TextWrappingModes.NoWrap;
            _tagText = Def.IsSpecial ? "BONUS" : ValueText();
            CasinoText.Apply(_tag, _tagText, CasinoText.Style.Tag, Def.Glow);

            // Place the label just above the top of the model (in local units)
            float topLocal = 1.5f;
            if (_renderers != null)
            {
                bool any = false;
                Bounds b = new Bounds(transform.position, Vector3.zero);
                foreach (var r in _renderers)
                {
                    if (r == null || r.gameObject == go) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) topLocal = transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y + 0.4f;
            }
            go.transform.localPosition = new Vector3(0f, topLocal, 0f);
        }

        private string _tagText;
        private float _nextTagCheck;

        /// <summary>What this character pays right now, in bets. It follows the pace, so the number shown is the number paid.</summary>
        private string ValueText()
        {
            int bet = GameManager.Instance != null ? GameManager.Instance.EffectiveBet : 100;
            float share = GalaxyRaidRules.PayShare(Def, Variant, bet);
            float cap = GalaxyRaidRules.CatchCapCents(Def) / (float)Mathf.Max(1, bet);   // no catch pays more than this, before the share
            int lo = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(cap, Def.MinPoints(GalaxyRaidRules.Odds)) * share));
            int hi = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(cap, Def.MaxPoints(GalaxyRaidRules.Odds)) * share));
            return hi > lo ? $"x{lo}-{hi}" : $"x{lo}";
        }

        private void LateUpdate()
        {
            if (_tag == null || !_tag.gameObject.activeSelf) return;
            if (Def != null && !Def.IsSpecial && Time.time >= _nextTagCheck)
            {
                _nextTagCheck = Time.time + 0.5f;
                string now = ValueText();
                if (now != _tagText) { _tagText = now; _tag.text = now; }
            }
            var cam = Camera.main;
            if (cam != null) _tag.transform.rotation = cam.transform.rotation;   // always readable
            // Keep the label the same size on screen even though the fish itself is scaled
            // ...and never mirrored: a character flipped to face its swim direction has a negative scale, so cancel it per axis
            Vector3 ls = transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y)), sz = Mathf.Max(0.0001f, Mathf.Abs(ls.z));
            _tag.transform.localScale = new Vector3(TagWorldScale / sx, TagWorldScale / sy, TagWorldScale / sz);
            // A flipped or turned character can leave the label mirrored or upside down.
            // Compare the label's real on-screen axes with the camera's and flip any that point the wrong way.
            if (cam != null)
            {
                var m = _tag.transform.localToWorldMatrix;
                var s = _tag.transform.localScale;
                if (Vector3.Dot(m.GetColumn(0), cam.transform.right) < 0f) s.x = -s.x;
                if (Vector3.Dot(m.GetColumn(1), cam.transform.up) < 0f) s.y = -s.y;
                _tag.transform.localScale = s;
            }
        }

        public void SetVariant(FishVariant variant)
        {
            Variant = variant;
            if (variant != FishVariant.Normal && Application.isPlaying) VariantAura.Attach(this, variant);
            if (Application.isPlaying) { GoldAura.Attach(this); FishBacking.Attach(this); MagicRing.Attach(this); }
        }

        /// <summary>Legacy setup used by the old scene builder.</summary>
        public void Setup(string name, int multiplier, float health, bool boss, Color color)
        {
            speciesName = name;
            baseRewardMultiplier = multiplier;
            maxHealth = health;
            isBoss = boss;
            rewardColor = color;
        }

        // ---------------- Hits ----------------

        /// <summary>
        /// Server play: a shot aimed at this character landed but did not catch it. Shows the hit on the character.
        /// There is no health bar: the server decides every catch, and a caught character bursts into coins.
        /// </summary>
        public void ServerHit(int bet)
        {
            if (_isDead) return;
            ShowHit();
        }

        /// <summary>What every landed shot looks and sounds like on this character: its own hit sound, a flash on the
        /// body, sparks, and a burst in the character's own colour. Bosses also shake the view.</summary>
        private void ShowHit()
        {
            SoundManager.Instance?.PlayCharacterHit(characterId, IsBoss);
            if (_flashCoroutine != null) StopCoroutine(_flashCoroutine);
            _flashCoroutine = StartCoroutine(HitFlashRoutine());

            CasinoFx.HitSpark(transform.position);
            ImpactFx.Hit(VisualCenter(), VisualSize(), IsBoss);
            Color glow = RewardColor;
            if (IsBoss)
            {
                GalaxyFx.Flash(transform.position, Mathf.Max(0.8f, Radius * 0.7f), new Color(1f, 0.35f, 0.2f), 0.22f);
                GalaxyFx.Shake(0.4f, 0.1f);
            }
            else GalaxyFx.Flash(VisualCenter(), Mathf.Clamp(VisualSize() * 0.45f, 0.5f, 2.2f), glow, 0.18f, 3f);
        }

        /// <summary>Kept for older callers: one net hit with no other characters in the net.</summary>
        public void TakeDamage(float damage, int betValue) => OnNetHit(betValue, 1);

        /// <summary>A player's net touched this character. sharedHits = how many characters the same net touched.</summary>
        public bool OnNetHit(int bet, int sharedHits)
        {
            if (_isDead) return false;
            ShowHit();   // a spark, flash and the character's own sound on every hit, so each shot that lands is felt

            bool caught = Def != null
                ? GalaxyRaidRules.RollCapture(Def, Variant, sharedHits, bet)
                : UnityEngine.Random.value < GalaxyRaidRules.Rtp / (Mathf.Max(1, baseRewardMultiplier) * Mathf.Max(1, sharedHits));

            if (caught) Capture(bet, CaptureSource.Player);
            return caught;
        }

        /// <summary>Catches this character and shows the win the server already paid (cents).</summary>
        public long CaptureServer(int bet, long winCents, int awaken)
        {
            return Capture(bet, CaptureSource.Player, 1, winCents, awaken);
        }

        /// <summary>Catches this character and pays it. Returns the points won.</summary>
        public long Capture(int bet, CaptureSource source, int multiplier = 1) => Capture(bet, source, multiplier, -1, 0);

        private long Capture(int bet, CaptureSource source, int multiplier, long serverWinCents, int serverAwaken)
        {
            bool fromServer = serverWinCents >= 0;
            if (_isDead) return 0;
            _isDead = true;
            Active.Remove(this);
            if (_tag != null) _tag.gameObject.SetActive(false);   // hide the value once it is caught

            int points = fromServer
                ? (int)(serverWinCents / System.Math.Max(1, bet))
                : Def != null ? (Def.IsSpecial ? 0 : GalaxyRaidRules.RollPoints(Def)) : baseRewardMultiplier;

            int awaken = 1;
            if (fromServer)
            {
                awaken = System.Math.Max(1, serverAwaken);
                if (awaken > 1) SpecialAttacks.AwakenAttack(transform.position, SpeciesName, awaken);
            }
            else if (Def != null && Def.PowerUp && UnityEngine.Random.value < GalaxyRaidRules.PowerUpChance)
            {
                awaken = GalaxyRaidRules.RollAwaken();
                SpecialAttacks.AwakenAttack(transform.position, SpeciesName, awaken);
            }

            // base-game multiplier (regular catches only): x2 or x3, applied to the payout below
            if (!fromServer && Def != null && !Def.IsSpecial && UnityEngine.Random.value < GalaxyRaidRules.BaseMultiplierChance)
                awaken *= GalaxyRaidRules.RollBaseMultiplier();

            // bet is in cents, so win is in cents: $2.00 bet x 20 = $40.00.
            // No catch pays more than the per-catch cap ($500). GameManager then applies the per-shot cap and paces the rest.
            long win;
            if (fromServer)
            {
                win = serverWinCents;
                if (win > 0) GameManager.Instance?.AddWinnings(win, this, true);
            }
            else
            {
                win = (long)points * Mathf.Max(1, bet) * Mathf.Max(1, multiplier) * awaken;
                win = System.Math.Min(win, GalaxyRaidRules.CatchCapCents(Def));
                if (source == CaptureSource.Player) win = (long)(win * GalaxyRaidRules.PayShare(Def, Variant, bet));   // the pace lowers what big ones pay
                if (win > 0) GameManager.Instance?.AddWinnings(win, this);
            }
            PayoutPop.Show(transform.position, win, bet, IsBoss);
            int winTier = WinBanner.TierFor(win, bet, IsBoss);
            SoundManager.Instance?.PlayWin(winTier, IsBoss);
            if (IsBoss && win > 0) TreasureBonus.Begin(transform.position, win, bet);   // boss: the full treasure show
            else if (winTier >= WinBanner.Big) WinBanner.ShowTier(winTier);
            if (!IsBoss && winTier >= WinBanner.Mega) ArcadeFx.GoldScreenFlash(winTier >= WinBanner.Jackpot ? 1f : 0.6f);

            // Show the win
            Vector3 pos = transform.position + Vector3.up * 0.6f;
            if (win > 0)
            {
                string label = IsBoss ? $"{SpeciesName}\n+{GalaxyRaidRules.Money(win)}" : $"+{GalaxyRaidRules.Money(win)}";
                FloatingText.Spawn(pos, label, Color.Lerp(RewardColor, new Color(1f, 0.85f, 0.2f), 0.6f), IsBoss ? 12f : 8f);
                // coins and bills burst out; the bigger the win, the bigger the show
                CasinoFx.Win(transform.position, win / (float)Mathf.Max(1, bet), IsBoss, VisualSize());
                ImpactFx.Catch(VisualCenter(), VisualSize(), win / (float)Mathf.Max(1, bet), IsBoss);
                if (IsBoss) RaidBanner.ShowWin(SpeciesName.ToUpper(), win, new Color(1f, 0.82f, 0.2f));
            }
            else CasinoFx.HitSpark(transform.position);

            // Only the player's own catch starts a feature (prevents endless chains)
            // Off in server play: feature chains pay locally, and the server already paid this catch.
            if (!fromServer && source == CaptureSource.Player && Def != null && (Def.IsSpecial || Variant != FishVariant.Normal))
                SpecialAttacks.Trigger(this, bet);

            if (IsBoss) SoundManager.Instance?.PlayBossDefeat(SpeciesName);
            else SoundManager.Instance?.PlayCharacterDefeat(characterId, Def != null ? (int)Def.Tier : 0);   // each character has its own defeat sound
            if (!IsBoss && win > 0 && winTier >= WinBanner.Jackpot) JackpotPopup.Show("JACKPOT", win);          // jackpot-size catch: the jackpot page
            // a paid catch bursts into coins; a catch that paid nothing is pulled into the portal
            bool burst = win > 0;
            if (!burst)
            {
                CasinoFx.Portal(VisualCenter(), VisualSize(), IsBoss);
                SoundManager.Instance?.PlayWarp();
            }
            OnDied?.Invoke(this);
            var mover = GetComponent<FishPathMovement>();
            if (mover != null) mover.enabled = false;
            StartCoroutine(burst ? CoinBurstRoutine(win / (float)Mathf.Max(1, bet)) : DeathAnimationRoutine());
            return win;
        }

#if UNITY_EDITOR
        /// <summary>Editor preview only: shows this character being beaten (sound, blast, coins). Nothing is paid or recorded.</summary>
        public void PreviewDefeat(float winMultiple)
        {
            if (_isDead) return;
            _isDead = true;
            Active.Remove(this);
            if (_tag != null) _tag.gameObject.SetActive(false);
            CasinoFx.Win(transform.position, winMultiple, IsBoss, VisualSize());
            ImpactFx.Catch(VisualCenter(), VisualSize(), winMultiple, IsBoss);
            if (IsBoss) SoundManager.Instance?.PlayBossDefeat(SpeciesName);
            else SoundManager.Instance?.PlayCharacterDefeat(characterId, Def != null ? (int)Def.Tier : 0);
            OnDied?.Invoke(this);
            var mover = GetComponent<FishPathMovement>();
            if (mover != null) mover.enabled = false;
            StartCoroutine(CoinBurstRoutine(winMultiple));
        }
#endif

        // ---------------- Visuals ----------------

        private IEnumerator HitFlashRoutine()
        {
            if (IsBoss)
            {
                // bosses flash hard, twice, on every hit so each one is obvious
                for (int i = 0; i < 2; i++)
                {
                    SetEmissionColor(new Color(1f, 0.8f, 0.8f) * 5f);
                    yield return new WaitForSeconds(0.05f);
                    SetEmissionColor(Color.clear);
                    yield return new WaitForSeconds(0.04f);
                }
                yield break;
            }
            // gold flash while hit, fading back (reference video 2)
            SetEmissionColor(new Color(1f, 0.75f, 0.25f) * 3.5f);
            yield return new WaitForSeconds(0.07f);
            SetEmissionColor(new Color(1f, 0.75f, 0.25f) * 1.5f);
            yield return new WaitForSeconds(0.08f);
            SetEmissionColor(Color.clear);
        }

        private void SetEmissionColor(Color color)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].GetPropertyBlock(_propBlock);
                _propBlock.SetColor("_EmissionColor", color);
                _renderers[i].SetPropertyBlock(_propBlock);
            }
        }

        /// <summary>Call after resizing at spawn, so hit and death animations start from the new size.</summary>
        public void RebaseScale() { _baseScale = transform.localScale; }

        /// <summary>Largest on-screen dimension of the character's body, in world units.</summary>
        public float VisualSize()
        {
            if (_renderers == null || _renderers.Length == 0) return 2f;
            bool any = false; Bounds b = default;
            foreach (var r in _renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? Mathf.Max(b.size.x, b.size.y) : 2f;
        }

        private Vector3 VisualCenter()
        {
            if (_renderers == null) return transform.position;
            bool any = false; Bounds b = default;
            foreach (var r in _renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? b.center : transform.position;
        }

        /// <summary>The character swells, flashes white and pops into coins. Bigger characters and bigger wins throw more.</summary>
        private IEnumerator CoinBurstRoutine(float winMultiple)
        {
            float duration = IsBoss ? 0.45f : 0.2f;
            float elapsed = 0f;
            Vector3 center = VisualCenter();
            float size = VisualSize();
            Vector3 start = transform.position;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.localScale = _baseScale * (1f + 0.35f * t * t);
                transform.position = start + (Vector3)(UnityEngine.Random.insideUnitCircle * size * 0.03f * t);
                SetEmissionColor(Color.Lerp(RewardColor * 3f, Color.white * 7f, t));
                yield return null;
            }
            int coins = Mathf.RoundToInt(8f + size * 2f + Mathf.Sqrt(Mathf.Max(1f, winMultiple)) * 2f);
            GalaxyFx.CoinBurst(center, Mathf.Min(coins, IsBoss ? 60 : 36));
            GalaxyFx.FlashBall(center, Mathf.Max(1.2f, size * 0.7f), Color.white, 0.16f, 7f);
            Destroy(gameObject);
        }

        private IEnumerator DeathAnimationRoutine()
        {
            // swirl into the portal: spin around the view axis while shrinking to nothing
            float duration = IsBoss ? 1.3f : 0.8f;
            float elapsed = 0f;
            Vector3 center = VisualCenter();
            Vector3 start = transform.position;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                transform.localScale = Vector3.Lerp(_baseScale, Vector3.zero, t * t);
                transform.position = Vector3.Lerp(start, center, t);
                transform.Rotate(Vector3.forward, 900f * t * Time.deltaTime, Space.World);
                transform.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);
                SetEmissionColor(Color.Lerp(RewardColor * 4f, Color.white * 6f, t));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
