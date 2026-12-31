using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// In-game "Purchase Amount" panel (add money), like the reference game.
    /// 1. Pick an amount.  2. Pick how you paid (Cash App / PayPal / Venmo / Apple Pay, as set up in the admin),
    /// send the money to the handle shown, and enter the name you paid from.  3. A load request is filed.
    /// Points are added only when the owner approves the request in the admin. Nothing is charged in the game.
    /// Only shown while a player is signed in.
    /// </summary>
    public class PurchasePanel : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        // The server's smallest load is $10 (cashier rules), so the buttons start there.
        private static readonly int[] Amounts = { 10, 20, 50, 100, 200, 500 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<PlayerCannon>() == null || FindAnyObjectByType<PurchasePanel>() != null) return;
            new GameObject("PurchasePanel").AddComponent<PurchasePanel>();
        }

        private RectTransform _root, _panel, _body;
        private GameObject _addButton;
        private TextMeshProUGUI _title, _message;
        private int _amount;
        private CashWorldServer.LoadOption _method;

        private void Start()
        {
            _instance = this;
            var canvasGo = new GameObject("PurchaseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 960;   // above banners, so it's always usable
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)canvasGo.transform;

            // "+ ADD FUNDS" button, left side above the x2 cannon
            _addButton = Pill(_root, "+ ADD FUNDS", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 330f), new Vector2(260f, 70f), Open).gameObject;

            // dim backdrop that also swallows taps, so nothing is fired behind the panel
            var dim = Box(_root, "Dim", new Color(0, 0, 0, 0.6f));
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
            _panel = dim;

            var frame = Box(dim, "Frame", new Color(0.95f, 0.75f, 0.3f));
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(1140f, 560f);
            var inner = Box(frame, "Inner", new Color(0.07f, 0.04f, 0.1f, 0.97f));
            inner.anchorMin = Vector2.zero; inner.anchorMax = Vector2.one; inner.offsetMin = new Vector2(6, 6); inner.offsetMax = new Vector2(-6, -6);

            _title = Label(inner, "Purchase Amount", 64f, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 90f));
            Pill(inner, "X", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(70f, 70f), Close);

            _body = Box(inner, "Body", new Color(0, 0, 0, 0));
            _body.anchorMin = new Vector2(0f, 0f); _body.anchorMax = new Vector2(1f, 1f);
            _body.offsetMin = new Vector2(30f, 30f); _body.offsetMax = new Vector2(-30f, -130f);

            _panel.gameObject.SetActive(false);
        }

        private static PurchasePanel _instance;
        private bool _autoShown;
        private float _onlineFor;   // opened once per time the money runs out, never on a loop

#if UNITY_EDITOR
        /// <summary>Editor test only: open the panel to check its look.</summary>
        public static void TestOpen() { if (_instance != null) _instance.Open(); }
#endif

        /// <summary>Called when the balance can't cover a shot. Opens the panel once until money is added.</summary>
        public static void OutOfFunds()
        {
            if (_instance == null || IsOpen || _instance._autoShown || !CashWorldServer.Online) return;
            _instance._autoShown = true;
            _instance.Open();
            _instance._title.text = "Out of funds - add more?";
        }

        private void Update()
        {
            if (_addButton != null)
            {
                _addButton.SetActive(CashWorldServer.Online && !IsOpen);
                // just above the bar, in the gap between the x2 side cannon and the middle one
                var canvas = _root != null ? _root.GetComponent<Canvas>() : null;
                if (canvas != null && canvas.scaleFactor > 0f)
                {
                    Vector2 p = FishShooter.UI.CashWorldDashboard.DesignToScreen(526f, 699f) / canvas.scaleFactor;
                    // sized with the dashboard, so it fits the gap and never covers a cannon
                    float unit = (FishShooter.UI.CashWorldDashboard.DesignToScreen(1f, 0f).x - FishShooter.UI.CashWorldDashboard.DesignToScreen(0f, 0f).x) / canvas.scaleFactor;
                    var rt = (RectTransform)_addButton.transform;
                    rt.anchorMin = rt.anchorMax = Vector2.zero;
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.localScale = Vector3.one * (218f * unit / 260f);
                    rt.anchoredPosition = p;
                }
            }
            if (!CashWorldServer.Online) { _onlineFor = 0f; return; }
            _onlineFor += Time.unscaledDeltaTime;
            if (_onlineFor < 4f) return;            // give the balance time to load after sign-in
            long points = CashWorldServer.Instance.BalanceCents;
            if (points <= 0) OutOfFunds();          // balance hit zero
            else if (_autoShown && !IsOpen) _autoShown = false;   // money is back: it may pop up again next time
        }

        // ---------------- steps ----------------

        private void Open()
        {
            IsOpen = true;
            _panel.gameObject.SetActive(true);
            ShowAmounts();
        }

        private void Close()
        {
            IsOpen = false;
            _panel.gameObject.SetActive(false);
        }

        private void ClearBody()
        {
            for (int i = _body.childCount - 1; i >= 0; i--) Destroy(_body.GetChild(i).gameObject);
        }

        private void ShowAmounts()
        {
            ClearBody();
            _title.text = "Purchase Amount";
            float w = 160f, gap = 14f, start = -(Amounts.Length - 1) * (w + gap) * 0.5f;
            for (int i = 0; i < Amounts.Length; i++)
            {
                int amt = Amounts[i];
                Pill(_body, "$" + amt, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(start + i * (w + gap), 0f), new Vector2(w, 80f), () => PickAmount(amt));
            }
            _message = Label(_body, "Points are added after your payment is approved.", 30f, new Vector2(0.5f, 0.15f), Vector2.zero, new Vector2(1000f, 60f));
        }

        private void PickAmount(int amt)
        {
            _amount = amt;
            ClearBody();
            _title.text = "Pay $" + amt;
            _message = Label(_body, "Loading payment options...", 30f, new Vector2(0.5f, 0.85f), Vector2.zero, new Vector2(1000f, 60f));
            CashWorldServer.Instance.LoadOptions((options, err) =>
            {
                if (err != null) { _message.text = err; return; }
                var ready = System.Array.FindAll(options, o => o.available);
                if (ready.Length == 0) { _message.text = "Adding money isn't set up yet. Ask the cashier."; return; }
                _message.text = "How will you pay?";
                float w = 220f, gap = 16f, start = -(ready.Length - 1) * (w + gap) * 0.5f;
                for (int i = 0; i < ready.Length; i++)
                {
                    var o = ready[i];
                    Pill(_body, o.name, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(start + i * (w + gap), 0f), new Vector2(w, 80f), () => { if (o.mode == "order" || o.mode == "checkout") PayByOrder(o); else PickMethod(o); });
                }
                Pill(_body, "BACK", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 64f), ShowAmounts);
            });
        }

        // Cash App (cashtag + order code) and PayPal checkout. The link opens from its own button, so phones don't block it.
        private void PayByOrder(CashWorldServer.LoadOption o)
        {
            bool paypal = o.mode == "checkout";
            ClearBody();
            _title.text = "Pay $" + _amount + " by " + o.name;
            _message = Label(_body, "One moment...", 32f, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1040f, 170f));
            Pill(_body, "BACK", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(-300f, 0f), new Vector2(220f, 64f), () => PickAmount(_amount));
            var text = _message;
            CashWorldServer.Instance.StartPayOrder(_amount, paypal, (order, err) =>
            {
                if (text == null) return;   // the player went back
                if (err != null) { text.text = err; return; }
                string url = paypal ? order.approveUrl : order.cashtagUrl;
                text.text = paypal
                    ? "Pay on PayPal, then come back here.\nYour balance updates by itself."
                    : "Send $" + _amount + " to  " + order.cashtag + "\nPut this in the note:  " + order.note + "\nYour balance is added once we confirm it.";
                Pill(_body, paypal ? "OPEN PAYPAL" : "OPEN CASH APP", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 64f), () => Application.OpenURL(url));
                Pill(_body, "DONE", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(300f, 0f), new Vector2(220f, 64f), Close);
            });
        }

        private void PickMethod(CashWorldServer.LoadOption o)
        {
            _method = o;
            ClearBody();
            _title.text = "Pay $" + _amount + " by " + o.name;
            Label(_body, "Send $" + _amount + " to  " + o.handle + "  on " + o.name + ".\nThen enter the name or handle you paid from:", 32f, new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(1040f, 110f));
            var input = Input(_body, new Vector2(0.5f, 0.5f), new Vector2(560f, 70f));
            _message = Label(_body, "", 28f, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(1000f, 50f));
            Pill(_body, "BACK", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(-140f, 0f), new Vector2(220f, 64f), () => PickAmount(_amount));
            Pill(_body, "I PAID", new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(140f, 0f), new Vector2(220f, 64f), () =>
            {
                string from = input.text.Trim();
                if (from.Length == 0) { _message.text = "Enter the name or handle you paid from."; return; }
                _message.text = "Sending...";
                CashWorldServer.Instance.RequestLoad(_amount, _method.key, from, err =>
                {
                    if (err != null) { _message.text = err; return; }
                    ClearBody();
                    _title.text = "Request sent";
                    Label(_body, "Your $" + _amount + " will be added to your balance\nas soon as the payment is approved.", 36f, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1040f, 140f));
                    Pill(_body, "OK", new Vector2(0.5f, 0.15f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 70f), Close);
                });
            });
        }

        // ---------------- small UI helpers ----------------

        private static RectTransform Box(RectTransform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = c.a > 0f;
            return rt;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string text, float size, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = size;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, text, CasinoText.Style.Info, new Color(1f, 0.92f, 0.7f));
            return tmp;
        }

        // gold pill button
        private static Button Pill(RectTransform parent, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var edge = Box(parent, "Btn_" + text, new Color(1f, 0.85f, 0.45f));
            edge.anchorMin = edge.anchorMax = anchor;
            edge.pivot = pivot;
            edge.anchoredPosition = pos;
            edge.sizeDelta = size;
            var face = Box(edge, "Face", new Color(0.9f, 0.5f, 0.08f));
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one; face.offsetMin = new Vector2(4, 4); face.offsetMax = new Vector2(-4, -4);
            face.GetComponent<Image>().raycastTarget = false;
            var label = Label(edge, text, Mathf.Min(40f, size.y * 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            label.color = new Color(0.35f, 0.08f, 0.02f);
            var b = edge.gameObject.AddComponent<Button>();
            b.targetGraphic = edge.GetComponent<Image>();
            b.onClick.AddListener(onClick);
            return b;
        }

        private static TMP_InputField Input(RectTransform parent, Vector2 anchor, Vector2 size)
        {
            var bg = Box(parent, "Input", new Color(1f, 1f, 1f, 0.95f));
            bg.anchorMin = bg.anchorMax = anchor;
            bg.sizeDelta = size;
            var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            var art = (RectTransform)area.transform;
            art.SetParent(bg, false);
            art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = new Vector2(16, 6); art.offsetMax = new Vector2(-16, -6);

            TextMeshProUGUI Make(string n, string t, Color c)
            {
                var go = new GameObject(n, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(art, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.text = t; tmp.fontSize = 34f; tmp.color = c;
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                return tmp;
            }
            var placeholder = Make("Placeholder", "e.g. $YourCashTag", new Color(0.4f, 0.4f, 0.45f));
            var text = Make("Text", "", new Color(0.08f, 0.05f, 0.1f));
            var field = bg.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = art;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = 60;
            return field;
        }
    }
}
