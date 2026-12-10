using UnityEngine;

namespace FishShooter.Audio
{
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

        public void PlayShoot(float pitch = 1.0f)
        {
            PlaySFX(_shootClip, pitch);
        }

        public void PlayHit()
        {
            PlaySFX(_hitClip, Random.Range(0.9f, 1.15f));
        }

        public void PlayCatch(bool isBoss = false)
        {
            if (isBoss) PlaySFX(_jackpotClip, 1.0f);
            else PlaySFX(_catchClip, Random.Range(0.95f, 1.05f));
        }

        public void PlayCoin()
        {
            PlaySFX(_coinClip, Random.Range(0.98f, 1.02f));
        }

        public void PlayBetChange()
        {
            PlaySFX(_betChangeClip, 1.2f);
        }

        private void PlaySFX(AudioClip clip, float pitch = 1.0f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip);
        }
    }
}
