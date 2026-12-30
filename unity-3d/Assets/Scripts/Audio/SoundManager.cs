using UnityEngine;

namespace FishShooter.Audio
{
    // Plays the imported CashWorld clips from Assets/Resources/Audio.
    // Any clip that is missing falls back to the built-in synth tone, so nothing goes silent.
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;

        private AudioClip _shootClip;
        private AudioClip _hitClip;
        private AudioClip _catchClip;
        private AudioClip _coinClip;
        private AudioClip _jackpotClip;
        private AudioClip _betChangeClip;

        // Imported clips, looked up by weapon / boss name.
        private static readonly string[] WeaponNames = { "Plasma_Blaster", "Frost_Laser", "Quantum_Railgun" };
        private static readonly string[] BossNames = { "Cash_Leviathan", "Galactic_Mosasaur", "Iron_Kraken_X", "Orbit_Dolphin", "Royal_Sea_Lion", "Tidal_Warshark" };

        // No looping ambience: the MP3 soundtrack is the only background sound.
        public const string AmbienceClip = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.playOnAwake = false;
            _ambientSource.loop = true;
            _ambientSource.volume = 0.3f;

            GenerateProceduralAudioClips();
            StartAmbience();
        }

        // ---------- Clip loading ----------

        private static AudioClip Imported(string relPath)
        {
            return string.IsNullOrEmpty(relPath) ? null : Resources.Load<AudioClip>("Audio/" + relPath);
        }

        private void StartAmbience()
        {
            var clip = Imported(AmbienceClip);
            if (clip == null) return;
            _ambientSource.clip = clip;
            _ambientSource.Play();
        }

        private void GenerateProceduralAudioClips()
        {
            _shootClip = CreateSynthClip("Shoot", 0.12f, (t, dur) =>
            {
                float freq = Mathf.Lerp(880f, 220f, t / dur);
                float env = 1f - (t / dur);
                return Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.5f;
            });

            _hitClip = CreateSynthClip("Hit", 0.08f, (t, dur) =>
            {
                float freq = Mathf.Lerp(300f, 90f, t / dur);
                float noise = (Random.value * 2f - 1f) * 0.4f;
                float env = Mathf.Exp(-t * 30f);
                return (Mathf.Sin(2 * Mathf.PI * freq * t) + noise) * env * 0.6f;
            });

            _catchClip = CreateSynthClip("Catch", 0.35f, (t, dur) =>
            {
                float f1 = Mathf.Lerp(440f, 880f, t / dur);
                float f2 = Mathf.Lerp(554f, 1108f, t / dur);
                float env = Mathf.Sin((t / dur) * Mathf.PI);
                return (Mathf.Sin(2 * Mathf.PI * f1 * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * f2 * t) * 0.5f) * env * 0.6f;
            });

            _coinClip = CreateSynthClip("Coin", 0.2f, (t, dur) =>
            {
                float freq = (t < 0.1f) ? 987.77f : 1318.51f; // B5 to E6
                float env = 1f - ((t % 0.1f) / 0.1f);
                return Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.45f;
            });

            _jackpotClip = CreateSynthClip("Jackpot", 0.6f, (t, dur) =>
            {
                int noteIdx = Mathf.Min(4, Mathf.FloorToInt((t / dur) * 5));
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }; // C5, E5, G5, C6, E6
                float freq = notes[noteIdx];
                float subT = (t % (dur / 5f)) / (dur / 5f);
                float env = 1f - subT;
                return Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.5f;
            });

            _betChangeClip = CreateSynthClip("BetChange", 0.05f, (t, dur) =>
            {
                float freq = 600f;
                float env = 1f - (t / dur);
                return Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.3f;
            });
        }

        private AudioClip CreateSynthClip(string clipName, float duration, System.Func<float, float, float> sampleFunc)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                samples[i] = sampleFunc(t, duration);
            }

            AudioClip clip = AudioClip.Create(clipName, totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ---------- Public API ----------

        // Weapon fire. Cannon uses Plasma Blaster, machine gun uses Frost Laser, lock-on uses Quantum Railgun.
        // Every shot uses that weapon's own fire sound (no lever clicks).
        public void PlayShoot(int weaponIndex, float pitch = 1.0f)
        {
            var clip = Imported("Weapons/" + WeaponNames[Mathf.Clamp(weaponIndex, 0, WeaponNames.Length - 1)] + "_Fire");
            if (clip != null) PlayClip(clip, pitch, 0.55f); else PlaySFX(_shootClip, pitch);
        }

        // Kept for existing callers.
        public void PlayShoot(float pitch = 1.0f)
        {
            PlayShoot(0, pitch);
        }

        // Unlocking a special weapon: the lever releases.
        public void PlayWeaponReload(int weaponIndex)
        {
            PlaySlot("02_Lever_Release", 1f);
        }

        // Boss entrance. Each boss species keeps its own voice.
        // Boss entrance: the reels spin up like a drum roll.
        public void PlayBossEntrance(string speciesName)
        {
            // each boss species has its own entrance roar (no slot-reel clicking)
            string file = BossFileName(speciesName);
            if (file == "Orbit_Dolphin") return;   // owner removed the Orbit Dolphin entrance sound
            PlayClip(Imported("Bosses/" + file + "_Entrance"), 1f, 0.8f);
        }

        public void PlayBossAttack(string speciesName)
        {
            string file = BossFileName(speciesName);
            if (file == "Orbit_Dolphin") return;   // owner removed the Orbit Dolphin attack sound
            PlayClip(Imported("Bosses/" + file + "_Attack"), 1f);
        }

        public void PlayBossDefeat(string speciesName)
        {
            PlayClip(Imported("Bosses/" + BossFileName(speciesName) + "_Defeat"), 1f);
        }

        // ---------- Character voices ----------
        // Every character keeps its own sound: the clip and pitch are picked from its id, so the same character
        // always sounds the same and different characters sound different. Bosses use their own boss clips.
        private static readonly string[] SmallVoices   = { "Treasure/Gold_Coin_Pickup", "Treasure/Gold_Coin_Drop", "Treasure/Diamond_Pickup" };
        private static readonly string[] MediumVoices  = { "Treasure/Crystal_Shatter", "Treasure/Coin_Pile_Impact", "Space/Alien_Sonar" };
        private static readonly string[] LargeVoices   = { "Treasure/Rare_Gem_Discovery", "Treasure/Gold_Burst", "Space/Asteroid_Flyby" };
        private static readonly string[] SpecialVoices = { "Treasure/Treasure_Unlock", "Treasure/Treasure_Reveal", "Space/Warp_Jump" };
        private float _voiceNext;

        private static int VoiceKey(string id)
        {
            int h = 17;
            if (id != null) foreach (char c in id) h = unchecked(h * 31 + c);
            return h & 0x7fffffff;
        }

        /// <summary>A shot landed on this character. Same soft thud for all, pitched per character.</summary>
        public void PlayCharacterHit(string characterId, bool boss)
        {
            if (_sfxSource == null) return;
            if (boss) { PlayHit(); return; }
            _sfxSource.pitch = 0.85f + (VoiceKey(characterId) % 7) * 0.05f;
            _sfxSource.PlayOneShot(_hitClip, 0.28f);
        }

        /// <summary>This character was defeated. tier: 0 small, 1 medium, 2 large, 3 boss, 4 special.</summary>
        public void PlayCharacterDefeat(string characterId, int tier)
        {
            if (Time.unscaledTime < _voiceNext) return;      // several falling at once: one voice, not a pile-up
            _voiceNext = Time.unscaledTime + 0.06f;
            string[] pool = tier <= 0 ? SmallVoices : tier == 1 ? MediumVoices : tier == 4 ? SpecialVoices : LargeVoices;
            int key = VoiceKey(characterId);
            string clip = characterId == "Astronaut" ? "Space/Spaceship_Engine" : pool[key % pool.Length];
            float pitch = 0.9f + ((key / 7) % 5) * 0.05f;
            PlayClip(Imported(clip), pitch, 0.7f);
        }

        public void PlayHit()
        {
            // soft thud only (the metal clank on every hit was too clicky)
            if (_sfxSource != null) { _sfxSource.pitch = Random.Range(0.9f, 1.1f); _sfxSource.PlayOneShot(_hitClip, 0.25f); }
        }

        // Plays one slot-pack clip by name (files in Assets/Resources/Audio/SlotPack). Returns false if it is missing.
        public bool PlaySlot(string name, float pitch = 1f)
        {
            var clip = Imported("SlotPack/" + name);
            if (clip == null) return false;
            PlayClip(clip, pitch);
            return true;
        }

        // Plays any imported clip by its path under Assets/Resources/Audio (e.g. "Space/Warp_Jump").
        public void PlayImported(string relPath, float pitch = 1f)
        {
            PlayClip(Imported(relPath), pitch);
        }

        // Payout sound by win tier (see WinBanner.TierFor). Louder and richer as the win grows.
        //   Small   : one coin pickup
        //   Medium  : coin pile lands
        //   Big     : gold burst + treasure reveal
        //   Mega    : chest opens + gem discovery + announcer
        //   Jackpot : coin shower + treasure unlock + announcer
        public void PlayWin(int tier, bool isBoss)
        {
            switch (tier)
            {
                case 0: PlaySlot("06_Coin_Drop", Random.Range(0.98f, 1.02f)); break;
                case 1: PlaySlot("07_Coins_Into_Metal_Tray", 1f); break;
                case 2:
                    PlaySlot("07_Coins_Into_Metal_Tray", 1f);
                    PlayImported("Treasure/Gold_Burst", 1f);
                    break;
                case 3:
                    PlaySlot("11_Arcade_Win_Jingle", 1f);
                    PlaySlot("08_Coin_Shower", 0.9f);
                    break;
                case 4:
                case 5:
                    PlaySlot("Big_Win", 1f);
                    PlaySlot("08_Coin_Shower", 1f);
                    break;
                default:
                    if (isBoss) PlaySlot("09_Jackpot_Chime", 1f);
                    break;
            }
        }

        // Female announcer voice line (Assets/Resources/Audio/Announcer/CashWorld_Female_Announcer).
        // Played only for big moments (boss treasure bonus, summon card), never on ordinary hits.
        private float _announcerNext;
        public void PlayAnnouncer(string clipName = "CashWorld_Female_Announcer")
        {
            if (Time.unscaledTime < _announcerNext) return;
            _announcerNext = Time.unscaledTime + 6f;   // never back-to-back
            PlayImported("Announcer/" + clipName);
        }

        public void PlayCatch(bool isBoss = false)
        {
            if (isBoss)
            {
                if (!PlaySlot("09_Jackpot_Chime", 1f)) PlaySFX(_jackpotClip, 1.0f);
            }
            else if (!PlaySlot("07_Coins_Into_Metal_Tray", Random.Range(0.95f, 1.05f))) PlaySFX(_catchClip, Random.Range(0.95f, 1.05f));
        }

        public void PlayCoin()
        {
            if (!PlaySlot("06_Coin_Drop", Random.Range(0.98f, 1.02f))) PlaySFX(_coinClip, Random.Range(0.98f, 1.02f));
        }

        public void PlayJackpot()
        {
            PlaySlot("09_Jackpot_Chime", 1f);
            PlaySlot("08_Coin_Shower", 1f);
        }

        // Bet change: one arcade button press.
        public void PlayBetChange()
        {
            if (!PlaySlot("05_Arcade_Button", 1f)) PlaySFX(_betChangeClip, 1.2f);
        }

        // Blaster cells fill silently (the per-shot ratchet tick was the continuous clicking).
        public void PlayChargeTick(int cell) { }

        public void PlayWarp()
        {
            PlayClip(Imported("Space/Warp_Jump"), 1f, 0.45f);
        }

        // ---------- Helpers ----------

        private static string BossFileName(string speciesName)
        {
            if (string.IsNullOrEmpty(speciesName)) return BossNames[0];
            // Stable mapping: the same species always gets the same boss voice.
            int h = 0;
            foreach (char c in speciesName) h = (h * 31 + c) & 0x7fffffff;
            return BossNames[h % BossNames.Length];
        }

        private void PlayClip(AudioClip clip, float pitch, float volume = 1f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }

        private void PlaySFX(AudioClip clip, float pitch = 1.0f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip);
        }
    }
}
