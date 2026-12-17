using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Shows a soft "turn your phone sideways" hint when the screen is portrait.
// It never blocks play: the player can tap "Keep playing" and the game still works.
// Works in Unity builds and in phone browser (WebGL) builds, where the page can't lock rotation.
public class OrientationHint : MonoBehaviour
{
    Canvas _canvas;
    GameObject _panel;
    bool _dismissed;

    void Awake()
    {
        var go = new GameObject("OrientationHint_Canvas");
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 900;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        _panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(go.transform, false);
        var pr = (RectTransform)_panel.transform;
        pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one;
        pr.offsetMin = pr.offsetMax = Vector2.zero;
        _panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.82f);

        var msgGo = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgGo.transform.SetParent(_panel.transform, false);
        var mr = (RectTransform)msgGo.transform;
        mr.anchorMin = new Vector2(0.1f, 0.5f); mr.anchorMax = new Vector2(0.9f, 0.8f);
        mr.offsetMin = mr.offsetMax = Vector2.zero;
        var msg = msgGo.GetComponent<TextMeshProUGUI>();
        msg.text = "TURN YOUR PHONE SIDEWAYS\nfor the best view";
        msg.alignment = TextAlignmentOptions.Center;
        msg.fontStyle = FontStyles.Bold;
        msg.color = new Color(1f, 0.85f, 0.3f);
        msg.fontSize = 64;

        var btnGo = new GameObject("KeepPlaying", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(_panel.transform, false);
        var br = (RectTransform)btnGo.transform;
        br.anchorMin = new Vector2(0.35f, 0.3f); br.anchorMax = new Vector2(0.65f, 0.42f);
        br.offsetMin = br.offsetMax = Vector2.zero;
        btnGo.GetComponent<Image>().color = new Color(1f, 0.75f, 0.1f);
        btnGo.GetComponent<Button>().onClick.AddListener(() => { _dismissed = true; _panel.SetActive(false); });

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(btnGo.transform, false);
        var lr = (RectTransform)labelGo.transform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        var label = labelGo.GetComponent<TextMeshProUGUI>();
        label.text = "KEEP PLAYING";
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.black;
        label.fontSize = 44;

        _panel.SetActive(false);
    }

    void Update()
    {
        bool portrait = Screen.height > Screen.width;
        // Once the player taps "Keep playing", stay dismissed until they turn the phone sideways and back.
        if (!portrait) _dismissed = false;
        _panel.SetActive(portrait && !_dismissed);
    }
}
