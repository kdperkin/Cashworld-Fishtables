using UnityEngine;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — UIManager.cs
//  Self-drawing HUD (Unity IMGUI) — works with zero scene setup
//  and no TextMeshPro. Layout is authored at 1280×720 and scales
//  to any screen.
//    Top bar     : Gold · Sweep Cash · Jackpot ticker · round info
//    Bottom-left : weapon tiers (1–5)     Bottom-right: bet multiplier
//    Overlays    : boss alerts/HP, jackpot win, banners, score popups,
//                  pay table (all characters), team scores, night mode
//  Replace with a Canvas/TMP HUD later; gameplay code only calls
//  the public methods below.
// ============================================================

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    const float RefH = 720f;
    float S => Screen.height / RefH;
    float W => Screen.width / S;

    // ── State ─────────────────────────────────────────────────
    class Popup_ { public Vector3 world; public string text; public Color color; public float t; }
    readonly List<Popup_> popups = new List<Popup_>();

    string banner; Color bannerColor = Color.white; float bannerUntil;
    string jpTier; int jpAmount; string jpWho; float jpUntil;
    string bossName; int bossHp, bossMax; bool bossVisible;
    float lowFundsUntil;
    bool showPaytable, night;
    int[] teamScores;
    double shownPool;

    readonly List<Rect> hudRects = new List<Rect>(); // for IsOverHud
    GUIStyle sLabel, sBig, sSmall, sButton, sButtonOn, sCenter;
    Texture2D texPanel, texDark, texWhite;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ── Public API used by gameplay ───────────────────────────
    public void ShowBanner(string text, float seconds, Color? color = null)
    {
        banner = text; bannerColor = color ?? new Color(1f, 0.84f, 0f); bannerUntil = Time.time + seconds;
    }
    public void ShowEventBanner(string theme) => ShowBanner(Nice(theme) + " EVENT!", 4f, new Color(0.3f, 0.9f, 1f));
    public void HideEventBanner() => bannerUntil = 0;

    public void ShowBossAlert(string name) { bossName = name; ShowBanner($"!! {name.ToUpper()} INCOMING !!", 2.5f, new Color(1f, 0.25f, 0.25f)); }
    public void ShowBossPhaseAlert(int phase) => ShowBanner($"{bossName?.ToUpper()} IS ENRAGED!", 1.8f, new Color(1f, 0.4f, 0.1f));
    public void UpdateBossHealth(int hp, int max) { bossHp = hp; bossMax = max; bossVisible = true; }
    public void BossGone() => bossVisible = false;
    public void ShowBossDefeatedScreen(string name, int gold, int sc)
    {
        bossVisible = false;
        ShowBanner($"{name.ToUpper()} DEFEATED!  +{gold:N0} GOLD  +{sc:N0} SC", 4f);
    }

    public void ShowJackpotWin(string tier, int amount, int playerIndex)
    {
        jpTier = tier; jpAmount = amount; jpUntil = Time.time + 3.5f;
        var p = PlayerController.GetPlayer(playerIndex);
        jpWho = p != null ? p.playerName : "Player";
    }

    public void ShowInsufficientFundsWarning(int playerIndex) => lowFundsUntil = Time.time + 1.2f;

    public void Popup(Vector3 world, string text, Color color) =>
        popups.Add(new Popup_ { world = world, text = text, color = color, t = 0 });

    public void SetNightMode(bool on) => night = on;
    public void ShowTeamScores(int[] scores) => teamScores = scores;
    public void UpdateTeamScore(int team, int score) { if (teamScores != null && team < teamScores.Length) teamScores[team] = score; }
    public void ShowTeamWin(int team, int score) => ShowBanner($"TEAM {team + 1} WINS! {score:N0}", 4f);
    public void HideTeamScores() => teamScores = null;

    /// <summary>True when a screen point (pixels, bottom-left origin) is on a HUD control.</summary>
    public bool IsOverHud(Vector3 screen)
    {
        Vector2 gui = new Vector2(screen.x / S, (Screen.height - screen.y) / S);
        if (showPaytable) return true;
        foreach (var r in hudRects) if (r.Contains(gui)) return true;
        return false;
    }

    // ── Drawing ───────────────────────────────────────────────
    void Styles()
    {
        if (sLabel != null) return;
        texPanel = Tex(new Color(0.02f, 0.06f, 0.16f, 0.85f));
        texDark  = Tex(new Color(0, 0, 0, 0.6f));
        texWhite = Tex(Color.white);
        sLabel  = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, richText = true };
        sSmall  = new GUIStyle(sLabel) { fontSize = 12 };
        sBig    = new GUIStyle(sLabel) { fontSize = 44, alignment = TextAnchor.MiddleCenter };
        sCenter = new GUIStyle(sLabel) { alignment = TextAnchor.MiddleCenter };
        sButton = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold, richText = true };
        sButtonOn = new GUIStyle(sButton);
        sButtonOn.normal.background = sButtonOn.hover.background = Tex(new Color(1f, 0.75f, 0f, 0.9f));
        sButtonOn.normal.textColor = sButtonOn.hover.textColor = Color.black;
    }

    void OnGUI()
    {
        Styles();
        GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1));
        hudRects.Clear();

        if (night) GUI.DrawTexture(new Rect(0, 0, W, RefH), Tex2(ref nightTex, new Color(0, 0.02f, 0.12f, 0.55f)));

        var me = PlayerController.GetPlayer(0);
        var cm = CurrencyManager.Instance;

        DrawTopBar(cm);
        DrawSeatTags(cm);
        if (me != null && me.cannon != null) DrawControls(me.cannon);
        DrawBossBar();
        DrawPopups();
        DrawBanner();
        DrawJackpot();
        DrawTeams();
        if (showPaytable) DrawPaytable();
    }

    void DrawTopBar(CurrencyManager cm)
    {
        var bar = new Rect(0, 0, W, 54);
        GUI.DrawTexture(bar, texPanel);
        hudRects.Add(bar);

        long gold = cm != null ? cm.GetGold(0) : 0, sc = cm != null ? cm.GetSweep(0) : 0;
        GUI.Label(new Rect(16, 6, 260, 24), $"<color=#FFD700>● GOLD</color>  {gold:N0}", sLabel);
        GUI.Label(new Rect(16, 28, 260, 24), $"<color=#FF5555>● SWEEP</color>  {sc:N0} SC", sLabel);

        var jm = JackpotManager.Instance;
        if (jm != null)
        {
            shownPool = shownPool <= 0 ? jm.Pool : shownPool + (jm.Pool - shownPool) * Mathf.Min(1, Time.deltaTime * 4);
            GUI.Label(new Rect(W / 2 - 200, 2, 400, 18), "<color=#9a8a6a>PROGRESSIVE JACKPOT</color>", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
            GUI.Label(new Rect(W / 2 - 200, 18, 400, 34), $"<color=#FFD700>{shownPool:N0}</color>", new GUIStyle(sCenter) { fontSize = 28 });
            if (jm.BonusActive)
                GUI.Label(new Rect(W / 2 + 150, 16, 160, 24), $"<color=#00FF88>×{jm.bonusMultiplier} BONUS {jm.BonusTimeLeft:0}s</color>", sLabel);
        }

        var gm = GameManager.Instance;
        if (gm != null)
        {
            string state;
            if (gm.State == GameState.BossRound)      state = "<color=#FF4444>BOSS ROUND</color>";
            else if (gm.State == GameState.EventMode) state = "<color=#33DDFF>" + Nice(EventManager.Instance != null ? EventManager.Instance.activeEvent.ToString() : "") + "</color>";
            else                                      state = $"Boss in {Mathf.Max(0, gm.RoundTimeLeft):0}s";
            GUI.Label(new Rect(W - 290, 6, 180, 24), state, sLabel);
            GUI.Label(new Rect(W - 290, 28, 180, 24), $"<color=#88AACC>Caught {gm.TotalCaptures}</color>", sSmall);
        }
        var pt = new Rect(W - 104, 12, 92, 30);
        hudRects.Add(pt);
        if (GUI.Button(pt, showPaytable ? "CLOSE" : "PAY TABLE", sButton)) showPaytable = !showPaytable;
    }

    void DrawSeatTags(CurrencyManager cm)
    {
        for (int i = 1; i < 4; i++)
        {
            var p = PlayerController.GetPlayer(i);
            if (p == null || Camera.main == null) continue;
            Vector3 sp = Camera.main.WorldToScreenPoint(p.transform.position);
            float x = sp.x / S, y = (Screen.height - sp.y) / S;
            y += i == 3 ? 34 : -64;
            GUI.DrawTexture(new Rect(x - 70, y, 140, 30), texDark);
            GUI.Label(new Rect(x - 66, y, 136, 16), p.playerName, new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
            GUI.Label(new Rect(x - 66, y + 14, 136, 16), $"<color=#FFD700>{(cm != null ? cm.GetGold(i) : 0):N0}</color>", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
        }
    }

    void DrawControls(Cannon c)
    {
        // Weapons — bottom-left
        var wp = new Rect(10, RefH - 70, 5 * 66 + 10, 62);
        GUI.DrawTexture(wp, texPanel); hudRects.Add(wp);
        for (int i = 0; i < Cannon.Weapons.Length; i++)
        {
            var w = Cannon.Weapons[i];
            var r = new Rect(16 + i * 66, RefH - 64, 62, 50);
            if (GUI.Button(r, $"{w.label}\n<color=#FFD700>{w.goldCostPerShot}G</color>", c.WeaponIndex == i ? sButtonOn : sButton)) c.SetWeapon(i);
        }

        // Multipliers — bottom-right
        var mp = new Rect(W - (6 * 52 + 20), RefH - 70, 6 * 52 + 10, 62);
        GUI.DrawTexture(mp, texPanel); hudRects.Add(mp);
        for (int i = 0; i < Cannon.Multipliers.Length; i++)
        {
            var r = new Rect(mp.x + 6 + i * 52, RefH - 64, 48, 50);
            if (GUI.Button(r, $"x{Cannon.Multipliers[i]}", c.MultIndex == i ? sButtonOn : sButton)) c.SetMultiplier(i);
        }

        // Shot cost under the cannon
        GUI.Label(new Rect(W / 2 - 120, RefH - 24, 240, 22),
            $"<color=#AACCEE>{c.Weapon.label} · x{c.Multiplier} · </color><color=#FFD700>{c.ShotCost:N0}G / shot</color>",
            new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, fontSize = 13 });

        if (Time.time < lowFundsUntil)
        {
            GUI.DrawTexture(new Rect(0, 0, W, RefH), Tex2(ref redTex, new Color(1, 0, 0, 0.12f)));
            var rb = new Rect(W / 2 - 130, RefH / 2 - 30, 260, 60);
            hudRects.Add(rb);
            if (GUI.Button(rb, "<size=16>Not enough Gold!</size>\nTap to add 10,000 GC (demo)", sButton))
                CurrencyManager.Instance?.ReloadGold(0, 10000);
        }
    }

    void DrawBossBar()
    {
        if (!bossVisible || bossMax <= 0) return;
        var r = new Rect(W / 2 - 220, 62, 440, 26);
        GUI.DrawTexture(r, texDark);
        float pct = Mathf.Clamp01((float)bossHp / bossMax);
        GUI.color = pct > 0.5f ? new Color(1f, 0.6f, 0f) : pct > 0.25f ? new Color(1f, 0.35f, 0f) : Color.red;
        GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, (r.width - 6) * pct, r.height - 6), texWhite);
        GUI.color = Color.white;
        GUI.Label(r, $"{bossName?.ToUpper()}  {bossHp}/{bossMax}", sCenter);
    }

    void DrawPopups()
    {
        if (Camera.main == null) return;
        var style = new GUIStyle(sCenter) { fontSize = 22 };
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var p = popups[i];
            p.t += Time.deltaTime;
            if (p.t > 1f) { popups.RemoveAt(i); continue; }
            Vector3 sp = Camera.main.WorldToScreenPoint(p.world);
            float x = sp.x / S, y = (Screen.height - sp.y) / S - p.t * 60f;
            style.normal.textColor = new Color(p.color.r, p.color.g, p.color.b, 1 - p.t);
            style.fontSize = (int)(22 + p.t * 8);
            GUI.Label(new Rect(x - 120, y - 20, 240, 40), p.text, style);
        }
    }

    void DrawBanner()
    {
        if (Time.time > bannerUntil || string.IsNullOrEmpty(banner)) return;
        float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.04f;
        var r = new Rect(0, RefH * 0.36f, W, 70);
        GUI.DrawTexture(r, texDark);
        var st = new GUIStyle(sBig) { fontSize = (int)(34 * pulse) };
        st.normal.textColor = bannerColor;
        GUI.Label(r, banner, st);
    }

    void DrawJackpot()
    {
        if (Time.time > jpUntil) return;
        GUI.DrawTexture(new Rect(0, 0, W, RefH), texDark);
        var t = new GUIStyle(sBig) { fontSize = 64 };
        t.normal.textColor = new Color(1f, 0.84f, 0f);
        GUI.Label(new Rect(0, RefH / 2 - 110, W, 80), $"{jpTier} JACKPOT!", t);
        GUI.Label(new Rect(0, RefH / 2 - 20, W, 70), $"+{jpAmount:N0} SWEEP CASH", new GUIStyle(sBig) { fontSize = 48 });
        GUI.Label(new Rect(0, RefH / 2 + 50, W, 30), jpWho, new GUIStyle(sCenter) { fontSize = 20 });
    }

    void DrawTeams()
    {
        if (teamScores == null) return;
        var r = new Rect(10, 62, 170, 22 + teamScores.Length * 22);
        GUI.DrawTexture(r, texPanel);
        for (int i = 0; i < teamScores.Length; i++)
            GUI.Label(new Rect(18, 66 + i * 22, 160, 22), $"Team {i + 1}: <color=#FFD700>{teamScores[i]:N0}</color>", sLabel);
    }

    void DrawPaytable()
    {
        var roster = FishRoster.All;
        float cw = 220, chh = 64;
        int cols = 2;
        float pw = cols * cw + 40, ph = Mathf.Ceil(roster.Length / (float)cols) * chh + 70;
        var panel = new Rect(W / 2 - pw / 2, RefH / 2 - ph / 2, pw, ph);
        GUI.DrawTexture(panel, texPanel);
        GUI.Label(new Rect(panel.x, panel.y + 8, pw, 30), "<color=#FFD700>PAY TABLE</color>  <size=12>(value × your multiplier)</size>", sCenter);

        for (int i = 0; i < roster.Length; i++)
        {
            var ch = roster[i];
            float x = panel.x + 20 + (i % cols) * cw, y = panel.y + 48 + (i / cols) * chh;
            var spr = FishSpriteFactory.Get(ch);
            GUI.DrawTexture(new Rect(x, y, 56, 56), spr.texture, ScaleMode.ScaleToFit);
            string tag = ch.isBoss ? " <color=#FF4444>BOSS</color>" : "";
            GUI.Label(new Rect(x + 62, y + 4, cw - 66, 22), ch.displayName + tag, sLabel);
            string jp = ch.jackpotChance > 0 ? $" · {ch.jackpotChance * 100:0}% JP" : "";
            GUI.Label(new Rect(x + 62, y + 28, cw - 66, 20), $"<color=#FFD700>{ch.value:N0}</color> · {ch.hp} HP{jp}", sSmall);
        }
        GUI.Label(new Rect(panel.x, panel.yMax - 22, pw, 20), "<color=#88AACC>Press CLOSE (top right) to return to the game</color>", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
    }

    // ── Utils ─────────────────────────────────────────────────
    Texture2D nightTex, redTex;
    static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
    static Texture2D Tex2(ref Texture2D cache, Color c) => cache != null ? cache : (cache = Tex(c));
    static string Nice(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder();
        foreach (char ch in s) { if (char.IsUpper(ch) && sb.Length > 0) sb.Append(' '); sb.Append(char.ToUpper(ch)); }
        return sb.ToString();
    }
}
