using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Galaxy Raid 4-player table. The server seats up to 4 players per table and relays where each one taps.
    /// You always sit at the bottom (your normal cannon); the other three sit on the left, top and right sides,
    /// each with a small cannon, a name tag and a seat colour. Their taps turn their cannon, fire a bolt and show
    /// the gold target in their colour.
    /// Cosmetic only: no money moves here. Every real shot still goes through the server's shot endpoint.
    /// Server side: src/sockets/galaxyTables.js (events galaxy:join / galaxy:tap / galaxy:seated / galaxy:players).
    /// </summary>
    public class MultiplayerTable : MonoBehaviour
    {
        public const int Seats = 4;
        public static MultiplayerTable Instance { get; private set; }

        // seat colours by seat number, so every player sees the same colour for the same person
        public static readonly Color[] SeatColors =
        {
            new Color(0.35f, 0.95f, 1f),    // cyan
            new Color(1f, 0.4f, 0.85f),     // pink
            new Color(0.55f, 1f, 0.4f),     // green
            new Color(1f, 0.6f, 0.2f),      // orange
        };

        public int MySeat { get; private set; } = -1;
        public bool Seated => MySeat >= 0;
        public int PlayerCount { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int CWMP_Connect(string token, string objectName);
        [DllImport("__Internal")] private static extern void CWMP_Tap(float x, float y);
        [DllImport("__Internal")] private static extern void CWMP_Close();
#else
        private static int CWMP_Connect(string token, string objectName) => 0;
        private static void CWMP_Tap(float x, float y) { }
        private static void CWMP_Close() { }
#endif

        private readonly string[] _names = new string[Seats];
        private readonly RectTransform[] _seatRoots = new RectTransform[Seats];   // indexed by position: 1 left, 2 top, 3 right
        private readonly RectTransform[] _barrels = new RectTransform[Seats];
        private readonly TextMeshProUGUI[] _tags = new TextMeshProUGUI[Seats];
        private Canvas _canvas;
        private bool _connectTried;
        private bool _bots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null || !GalaxyRaidFeatures.Multiplayer) return;   // single-player build: no table, no connection
            if (FindAnyObjectByType<PlayerCannon>() == null) return;      // only in the fish-table scene
            var go = new GameObject("MultiplayerTable");
            go.AddComponent<MultiplayerTable>();
        }

        private void Awake()
        {
            Instance = this;
            BuildSeats();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CWMP_Close();
        }

        private void Update()
        {
            if (_connectTried || _bots) return;
            var server = CashWorldServer.Instance;
            if (server == null || !server.IsLoggedIn) return;
            _connectTried = true;
            CWMP_Connect(server.AccessToken, gameObject.name);
        }

        // ---------------- your taps ----------------

        /// <summary>Called by the cannon on each tap that fires: tells the other players at the table where you tapped.</summary>
        public static void SendTap(Vector2 screenPos)
        {
            var me = Instance;
            if (me == null || !me.Seated || Screen.width <= 0 || Screen.height <= 0) return;
            CWMP_Tap(Mathf.Clamp01(screenPos.x / Screen.width), Mathf.Clamp01(screenPos.y / Screen.height));
        }

        // ---------------- messages from the server ----------------

        [Serializable] private class NetPlayer { public int seat; public string name; }
        [Serializable] private class NetSeated { public string tableId; public int seat = -1; public NetPlayer[] players; }
        [Serializable] private class NetTap { public int seat; public float x; public float y; }

        /// <summary>Called from the browser plug-in as "event|json".</summary>
        public void OnNet(string msg)
        {
            int bar = msg.IndexOf('|');
            if (bar < 0) return;
            string ev = msg.Substring(0, bar), json = msg.Substring(bar + 1);
            try
            {
                switch (ev)
                {
                    case "galaxy:seated":
                    {
                        var s = JsonUtility.FromJson<NetSeated>(json);
                        MySeat = s.seat;
                        ApplyPlayers(s.players);
                        break;
                    }
                    case "galaxy:players":
                        ApplyPlayers(JsonUtility.FromJson<NetSeated>(json).players);
                        break;
                    case "galaxy:tap":
                    {
                        var t = JsonUtility.FromJson<NetTap>(json);
                        RemoteTap(t.seat, new Vector2(t.x * Screen.width, t.y * Screen.height));
                        break;
                    }
                    case "disconnect":
                        MySeat = -1;
                        ApplyPlayers(null);
                        break;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Multiplayer] bad message: " + e.Message); }
        }

        private void ApplyPlayers(NetPlayer[] players)
        {
            for (int i = 0; i < Seats; i++) _names[i] = null;
            PlayerCount = 0;
            if (players != null)
                foreach (var p in players)
                    if (p != null && p.seat >= 0 && p.seat < Seats) { _names[p.seat] = string.IsNullOrEmpty(p.name) ? "Player" : p.name; PlayerCount++; }
            RefreshSeats();
        }

        // seat number -> position around the table relative to you: 0 you (bottom), 1 left, 2 top, 3 right
        private int PositionOf(int seat) => MySeat < 0 ? -1 : ((seat - MySeat) % Seats + Seats) % Seats;

        private void RefreshSeats()
        {
            for (int pos = 1; pos < Seats; pos++) _seatRootsOuter[pos].gameObject.SetActive(false);
            for (int seat = 0; seat < Seats; seat++)
            {
                int pos = PositionOf(seat);
                if (pos <= 0 || _names[seat] == null) continue;
                _seatRootsOuter[pos].gameObject.SetActive(true);
                _tags[pos].text = _names[seat];
                _tags[pos].color = SeatColors[seat];
            }
        }

        // ---------------- another player's tap ----------------

        private void RemoteTap(int seat, Vector2 screenTap)
        {
            int pos = PositionOf(seat);
            if (pos <= 0 || _names[seat] == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Color col = SeatColors[seat];

            // turn their barrel toward the tap
            var barrel = _barrels[pos];
            Vector2 seatScreen = RectTransformUtility.WorldToScreenPoint(null, _seatRoots[pos].position);
            Vector2 d = screenTap - seatScreen;
            float worldAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;              // 0 = barrel pointing up the screen
            barrel.localRotation = Quaternion.Euler(0f, 0f, worldAngle - _seatRoots[pos].eulerAngles.z);
            StartCoroutine(Recoil(barrel));

            // bolt from their barrel tip to the tap, then the gold target in their colour
            Vector2 tipScreen = RectTransformUtility.WorldToScreenPoint(null, barrel.TransformPoint(new Vector3(0f, barrel.rect.height, 0f)));
            if (ScreenToLane(cam, tipScreen, out var from) && ScreenToLane(cam, screenTap, out var to))
            {
                float len = Vector3.Distance(from, to);
                int seg = Mathf.Clamp(Mathf.RoundToInt(len / 1.2f), 6, 16);
                GalaxyFx.Bolt(from, to, col, 0.32f, 0.14f, seg, Mathf.Clamp(len * 0.02f, 0.12f, 0.5f));
                GalaxyFx.Bolt(from, to, Color.white, 0.1f, 0.1f, seg, 0.08f);
                TapMarker.ShowForPlayer(to, col);
            }
        }

        private static bool ScreenToLane(Camera cam, Vector2 screen, out Vector3 point)
        {
            point = Vector3.zero;
            Ray ray = cam.ScreenPointToRay(screen);
            var lane = new Plane(-cam.transform.forward, Vector3.zero);
            if (!lane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        private static IEnumerator Recoil(RectTransform barrel)
        {
            Vector2 home = Vector2.zero;
            for (float t = 0f; t < 0.12f && barrel != null; t += Time.unscaledDeltaTime)
            {
                barrel.anchoredPosition = home - (Vector2)(barrel.localRotation * Vector3.up) * Mathf.Sin(t / 0.12f * Mathf.PI) * 10f;
                yield return null;
            }
            if (barrel != null) barrel.anchoredPosition = home;
        }

        // ---------------- the three other seats on screen ----------------

        private void BuildSeats()
        {
            var cgo = new GameObject("MultiplayerSeats", typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 38;                         // over the fish and shots, under the HUD (40)
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var bodySprite = Resources.Load<Sprite>("HUD/Cannon_Body");
            var barrelSprite = Resources.Load<Sprite>("HUD/Cannon_Barrel");
            // position 1 left side (faces right), 2 top (faces down), 3 right side (faces left)
            Vector2[] anchors = { Vector2.zero, new Vector2(0f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f) };
            Vector2[] offsets = { Vector2.zero, new Vector2(70f, 270f), new Vector2(0f, -70f), new Vector2(-70f, 270f) };   // side seats sit high, clear of the skill buttons
            float[] turns = { 0f, -90f, 180f, 90f };
            const float bodyW = 170f, bodyH = bodyW * 252f / 392f;

            for (int pos = 1; pos < Seats; pos++)
            {
                var root = new GameObject("Seat" + pos, typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(cgo.transform, false);
                root.anchorMin = root.anchorMax = anchors[pos];
                root.pivot = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = offsets[pos];
                root.sizeDelta = new Vector2(bodyW, bodyH);

                // the cannon turned to face into the table
                var turn = new GameObject("Cannon", typeof(RectTransform)).GetComponent<RectTransform>();
                turn.SetParent(root, false);
                turn.anchorMin = turn.anchorMax = new Vector2(0.5f, 0.5f);
                turn.sizeDelta = new Vector2(bodyW, bodyH);
                turn.localRotation = Quaternion.Euler(0f, 0f, turns[pos]);

                var barrel = new GameObject("Barrel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                barrel.SetParent(turn, false);
                barrel.anchorMin = barrel.anchorMax = new Vector2(0.5f, 1f);
                barrel.pivot = new Vector2(0.5f, 0.05f);
                barrel.sizeDelta = new Vector2(272f, 214f) * (bodyW / 392f);
                barrel.anchoredPosition = Vector2.zero;
                var bi = barrel.GetComponent<Image>(); bi.sprite = barrelSprite; bi.raycastTarget = false;
                if (barrelSprite == null) bi.color = new Color(1f, 1f, 1f, 0f);

                var body = new GameObject("Body", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                body.SetParent(turn, false);
                body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
                body.offsetMin = body.offsetMax = Vector2.zero;
                var boi = body.GetComponent<Image>(); boi.sprite = bodySprite; boi.raycastTarget = false;
                if (bodySprite == null) boi.color = new Color(0.2f, 0.25f, 0.5f, 0.8f);

                // name tag stays upright, just inside the cannon
                var tagRt = new GameObject("Name", typeof(RectTransform)).GetComponent<RectTransform>();
                tagRt.SetParent(root, false);
                tagRt.anchorMin = tagRt.anchorMax = new Vector2(0.5f, 0.5f);
                tagRt.sizeDelta = new Vector2(220f, 40f);
                tagRt.anchoredPosition = pos == 2 ? new Vector2(0f, -bodyH * 0.5f - 64f) : new Vector2(0f, bodyH * 0.5f + 60f);   // side seats: name above the cannon, clear of the skill buttons
                var tmp = tagRt.gameObject.AddComponent<TextMeshProUGUI>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 26f;
                tmp.raycastTarget = false;
                CasinoText.Apply(tmp, "", CasinoText.Style.Tag, Color.white);

                _seatRoots[pos] = turn;     // seat transform = the turned cannon (used for aiming)
                _barrels[pos] = barrel;
                _tags[pos] = tmp;
                _seatRootsOuter[pos] = root;   // the whole seat (cannon + name), hidden until someone sits there
            }
            for (int pos = 1; pos < Seats; pos++) _seatRootsOuter[pos].gameObject.SetActive(false);
        }

        private readonly RectTransform[] _seatRootsOuter = new RectTransform[Seats];

#if UNITY_EDITOR
        // ---------------- editor test: three bot players tapping at random ----------------
        public void StartBots()
        {
            _bots = true;
            MySeat = 0;
            ApplyPlayers(new[]
            {
                new NetPlayer { seat = 0, name = "You" }, new NetPlayer { seat = 1, name = "Bot Ace" },
                new NetPlayer { seat = 2, name = "Bot Lucky" }, new NetPlayer { seat = 3, name = "Bot Neo" },
            });
            StopAllCoroutines();
            StartCoroutine(BotLoop());
        }

        private IEnumerator BotLoop()
        {
            while (_bots)
            {
                yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.15f, 0.45f));
                var fish = FindObjectsByType<FishCreature>(FindObjectsSortMode.None);
                var cam = Camera.main;
                Vector2 p = new Vector2(UnityEngine.Random.Range(0.15f, 0.85f), UnityEngine.Random.Range(0.25f, 0.8f));
                if (fish.Length > 0 && cam != null)
                {
                    var f = fish[UnityEngine.Random.Range(0, fish.Length)];
                    var sp = cam.WorldToScreenPoint(f.transform.position);
                    if (sp.z > 0f && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height) p = new Vector2(sp.x / Screen.width, sp.y / Screen.height);
                }
                RemoteTap(UnityEngine.Random.Range(1, Seats), new Vector2(p.x * Screen.width, p.y * Screen.height));
            }
        }
#endif
    }
}
