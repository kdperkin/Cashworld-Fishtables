using UnityEngine;

// ============================================================
//  CashWorld Fish Table — Cannon.cs
//  Weapon tiers and bet multipliers match crab-king.html:
//    Basic 1G · Power 3G · Rocket 10G · Laser 50G · Nuke 100G
//    Multiplier x1 x2 x5 x10 x20 x50
//    Cost per shot = tier cost × multiplier
//    Payout        = fish value × multiplier
//  Higher tiers do more damage, so big fish fall in fewer shots.
//
//  Controls (human seat):
//    Aim: mouse / touch      Fire: hold left click / touch
//    Weapon: 1–5 keys        Multiplier: Q / E or scroll wheel
//  Bot seats aim at fish on their own to fill the table.
// ============================================================

[System.Serializable]
public class WeaponLevel
{
    public string label;
    public int    goldCostPerShot;
    public int    damage;
    public float  bulletSpeed;
    public float  fireRate;
    public float  bulletSize;
    public Color  bulletColor;

    public WeaponLevel(string l, int cost, int dmg, float spd, float rate, float size, string hex)
    {
        label = l; goldCostPerShot = cost; damage = dmg; bulletSpeed = spd;
        fireRate = rate; bulletSize = size;
        ColorUtility.TryParseHtmlString(hex, out bulletColor);
    }
}

public class Cannon : MonoBehaviour
{
    public static readonly WeaponLevel[] Weapons =
    {
        new WeaponLevel("Basic",  1,   1, 11f, 0.28f, 0.30f, "#FFFF00"),
        new WeaponLevel("Power",  3,   2, 12f, 0.26f, 0.38f, "#FF8800"),
        new WeaponLevel("Rocket", 10,  3, 13f, 0.24f, 0.46f, "#FF4400"),
        new WeaponLevel("Laser",  50,  5, 16f, 0.20f, 0.52f, "#00FFFF"),
        new WeaponLevel("Nuke",   100, 8, 14f, 0.30f, 0.62f, "#FF00FF"),
    };
    public static readonly int[] Multipliers = { 1, 2, 5, 10, 20, 50 };

    [Header("Seat")]
    public int   playerIndex;
    public bool  isBot;
    public Color seatColor = new Color(0.2f, 0.5f, 1f);

    public int WeaponIndex { get; private set; }
    public int MultIndex   { get; private set; }
    public WeaponLevel Weapon => Weapons[WeaponIndex];
    public int Multiplier    => Multipliers[MultIndex];
    public int ShotCost      => Weapon.goldCostPerShot * Multiplier;

    Transform barrel;
    Vector3 aim;
    float lastShot = -99f, botRetarget;
    Fish botTarget;

    // ── Build visuals (no art needed) ─────────────────────────
    void Start()
    {
        var baseGo = Part("Base", transform, new Vector3(1.3f, 0.7f, 1),
            new Color(seatColor.r * 0.7f, seatColor.g * 0.7f, seatColor.b * 0.7f, 1f), 10);
        baseGo.localPosition = Vector3.zero;
        var ring = Part("Ring", transform, new Vector3(0.9f, 0.9f, 1), seatColor, 11);
        ring.GetComponent<SpriteRenderer>().sprite = CircleSprite;

        barrel = new GameObject("Barrel").transform;
        barrel.SetParent(transform, false);
        var tube = Part("Tube", barrel, new Vector3(1.1f, 0.32f, 1), Color.Lerp(seatColor, Color.white, 0.35f), 12);
        tube.localPosition = new Vector3(0.55f, 0, 0);
        var tip = Part("Tip", barrel, new Vector3(0.22f, 0.42f, 1), new Color(1f, 0.84f, 0f), 13);
        tip.localPosition = new Vector3(1.1f, 0, 0);

        aim = transform.position + Vector3.up * 3f;
        if (isBot) { WeaponIndex = Random.Range(0, 3); MultIndex = Random.Range(0, 3); }
    }

    void Update()
    {
        if (isBot) BotThink(); else HumanInput();

        Vector2 d = aim - transform.position;
        if (d.sqrMagnitude > 0.01f)
            barrel.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    // ── Human ─────────────────────────────────────────────────
    void HumanInput()
    {
        bool firing = false;
        Vector3 screen = Input.mousePosition;
        if (Input.touchCount > 0) { screen = Input.GetTouch(0).position; firing = true; }
        else firing = Input.GetMouseButton(0);

        if (UIManager.Instance != null && UIManager.Instance.IsOverHud(screen)) firing = false;

        Vector3 w = Camera.main.ScreenToWorldPoint(screen);
        w.z = 0;
        aim = w;

        for (int i = 0; i < Weapons.Length; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SetWeapon(i);
        if (Input.GetKeyDown(KeyCode.E) || Input.mouseScrollDelta.y > 0) SetMultiplier(MultIndex + 1);
        if (Input.GetKeyDown(KeyCode.Q) || Input.mouseScrollDelta.y < 0) SetMultiplier(MultIndex - 1);

        if (firing) TryFire();
    }

    // ── Bot ───────────────────────────────────────────────────
    void BotThink()
    {
        botRetarget -= Time.deltaTime;
        if (botTarget == null || botRetarget <= 0)
        {
            botTarget = null;
            var all = FindObjectsByType<Fish>(FindObjectsSortMode.None);
            if (all.Length > 0) botTarget = all[Random.Range(0, all.Length)];
            botRetarget = Random.Range(1.5f, 4f);
        }
        if (botTarget == null) return;

        // Lead the target slightly, with human-like wobble
        aim = Vector3.Lerp(aim, botTarget.transform.position + (Vector3)Random.insideUnitCircle * 0.3f, 8f * Time.deltaTime);
        if (Random.value < 0.6f) TryFire(botRate: 0.45f);
    }

    // ── Fire ──────────────────────────────────────────────────
    public void TryFire(float botRate = 0f)
    {
        float rate = Mathf.Max(Weapon.fireRate, botRate);
        if (Time.time - lastShot < rate) return;

        var cm = CurrencyManager.Instance;
        if (cm == null || !cm.SpendGold(playerIndex, ShotCost))
        {
            if (!isBot) UIManager.Instance?.ShowInsufficientFundsWarning(playerIndex);
            return;
        }
        lastShot = Time.time;
        JackpotManager.Instance?.ContributeToPool(ShotCost);

        Vector3 muzzle = barrel.position + barrel.right * 1.15f;
        Bullet.Fire(muzzle, barrel.right, Weapon, Multiplier, playerIndex, Weapon.bulletColor);
        FxManager.Burst(muzzle, Weapon.bulletColor, 4, 0.08f);
    }

    public void SetWeapon(int i)     => WeaponIndex = Mathf.Clamp(i, 0, Weapons.Length - 1);
    public void SetMultiplier(int i) => MultIndex = Mathf.Clamp(i, 0, Multipliers.Length - 1);

    // ── Helpers ───────────────────────────────────────────────
    Transform Part(string n, Transform parent, Vector3 scale, Color c, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(parent, false);
        go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Fish.WhiteSprite;
        sr.color = c;
        sr.sortingOrder = order;
        return go.transform;
    }

    static Sprite circle;
    static Sprite CircleSprite
    {
        get
        {
            if (circle != null) return circle;
            const int n = 64;
            var t = new Texture2D(n, n) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                t.SetPixel(x, y, d <= n / 2f - 1 ? Color.white : Color.clear);
            }
            t.Apply();
            circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return circle;
        }
    }
}
