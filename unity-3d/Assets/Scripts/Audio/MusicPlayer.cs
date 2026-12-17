using UnityEngine;

namespace FishShooter.Audio
{
    /// <summary>
    /// CashWorld soundtrack. Plays the tracks in Resources/Music one after another and keeps
    /// going from where it left off on the next visit (so each login picks up the next song).
    /// Lives across scenes, so the login screen, the player dashboard and the rest of the game share one player.
    /// Mute is saved on the device and is shared with the SOUND button.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const string MuteKey = "cw_music_muted";
        private const string IndexKey = "cw_music_index";
        public const float Volume = 0.45f;
        private const string GameTrackPath = "GameMusic/CashWorld_Slot_Machine_Background2";

        private static MusicPlayer _instance;
        private AudioSource _src;
        private AudioClip[] _tracks;
        private int _index = -1;

        public static bool Muted => PlayerPrefs.GetInt(MuteKey, 0) == 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("MusicPlayer");
            _instance = go.AddComponent<MusicPlayer>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Mutes or unmutes the music and the sound effects together.</summary>
        public static void SetMuted(bool muted)
        {
            PlayerPrefs.SetInt(MuteKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            AudioListener.pause = muted;
            if (_instance != null && _instance._src != null) _instance._src.mute = muted;
        }

        /// <summary>Flips mute on or off and returns the new state.</summary>
        public static bool ToggleMuted()
        {
            SetMuted(!Muted);
            return Muted;
        }

        private void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = false;
            _src.spatialBlend = 0f;
            _src.volume = Volume;

            _tracks = Resources.LoadAll<AudioClip>("Music");
            System.Array.Sort(_tracks, (a, b) => string.CompareOrdinal(a.name, b.name));

            // apply the saved mute state before anything plays
            SetMuted(Muted);

            // The game plays one track on loop. Fall back to the playlist only if it is missing.
            var gameTrack = Resources.Load<AudioClip>(GameTrackPath);
            if (gameTrack != null)
            {
                _src.clip = gameTrack;
                _src.loop = true;
                _src.Play();
                return;
            }
            PlayNext();
        }

        private void Update()
        {
            if (_src.loop) return; // single game track is looping
            if (_tracks == null || _tracks.Length == 0) return;
            if (!_src.isPlaying) PlayNext();
        }

        private void PlayNext()
        {
            if (_tracks == null || _tracks.Length == 0) return;
            _index = (PlayerPrefs.GetInt(IndexKey, -1) + 1) % _tracks.Length;
            PlayerPrefs.SetInt(IndexKey, _index);
            _src.clip = _tracks[_index];
            _src.Play();
        }
    }
}
