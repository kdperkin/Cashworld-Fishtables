using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace FishShooter.Audio
{
    /// <summary>
    /// CashWorld soundtrack. Plays the tracks one after another and keeps going from where it left off on the
    /// next visit (so each login picks up the next song).
    /// The songs are NOT packed into the game download: the web game streams each MP3 from the server
    /// (game/music/ next to the game page, cached by Cloudflare), so the game starts sooner at full music quality.
    /// In the editor it plays the same files from Assets/Audio/StreamedMusic.
    /// Lives across scenes, so the login screen, the player dashboard and the rest of the game share one player.
    /// Mute is saved on the device and is shared with the SOUND button.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const string MuteKey = "cw_music_muted";
        private const string IndexKey = "cw_music_index";
        public const float Volume = 0.45f;

        private static MusicPlayer _instance;
        private AudioSource _src;
        private int _index = -1;
        private bool _loading;
        private AudioClip _current;

        /// <summary>Song files, in play order (same names on the server in game/music/).</summary>
        public static readonly string[] Tracks =
        {
            "Soundtrack_01_Mijauju_60s_Pop_Rock_Soul.mp3",
            "Soundtrack_02_Producedg_Gazing_RnB.mp3",
            "Soundtrack_03_Musictown_Soulful_Afternoon.mp3",
            "Soundtrack_04_Guitar_Obsession_My_Obsession.mp3",
            "Soundtrack_05_Guitar_Obsession_Suite_Room.mp3",
            "Soundtrack_06_Bodleasons_Lofi_Chill.mp3",
            "Soundtrack_07_Undruground_Chill_Soul.mp3",
            "Soundtrack_08_Andreas_Woll_Funtey.mp3",
            "Soundtrack_09_MJRtist_Neo_Soul.mp3",
            "Soundtrack_10_Guitar_Obsession_Melody.mp3",
            "Soundtrack_11_Undruground_Soulfully.mp3",
        };

        private static string UrlFor(string file)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer && !string.IsNullOrEmpty(Application.absoluteURL))
                return new System.Uri(new System.Uri(Application.absoluteURL), "music/" + System.Uri.EscapeDataString(file)).ToString();
            return "file://" + Application.dataPath + "/Audio/StreamedMusic/" + file;
        }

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

            // apply the saved mute state before anything plays
            SetMuted(Muted);
            PlayNext();
        }

        // The music steps back while the announcer speaks or a jackpot plays, then comes back up.
        private static float _duckTo = 1f, _duckUntil;
        public static void Duck(float level, float seconds)
        {
            _duckTo = Mathf.Clamp01(level);
            _duckUntil = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            float want = Volume * (Time.unscaledTime < _duckUntil ? _duckTo : 1f);
            _src.volume = Mathf.MoveTowards(_src.volume, want, Time.unscaledDeltaTime * 1.2f);
            if (!_loading && !_src.isPlaying) PlayNext();
        }

        private void PlayNext()
        {
            if (Tracks.Length == 0 || _loading) return;
            _index = (PlayerPrefs.GetInt(IndexKey, -1) + 1) % Tracks.Length;
            PlayerPrefs.SetInt(IndexKey, _index);
            StartCoroutine(LoadAndPlay(Tracks[_index]));
        }

        private IEnumerator LoadAndPlay(string file)
        {
            _loading = true;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(UrlFor(file), AudioType.MPEG))
            {
                ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = true;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[CashWorld] Music not loaded (" + file + "): " + req.error);
                    yield return new WaitForSecondsRealtime(10f);   // try the next song a little later
                    _loading = false;
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (_current != null) { _src.Stop(); Destroy(_current); }   // free the last song's memory
                _current = clip;
                _src.clip = clip;
                _src.Play();
            }
            _loading = false;
        }
    }
}
