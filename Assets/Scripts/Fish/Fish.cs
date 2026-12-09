using UnityEngine;
using System.Collections;

// ============================================================
//  CashWorld Fish Table — Fish.cs
//  One swimming character from FishRoster. Movement mirrors the
//  web game: enter from a side edge, cross the table with a
//  sine bob, bounce off top/bottom, despawn off the far side.
//  Bosses (Crab King, Dragon) pulse, enrage at low HP, and pay
//  bonus Sweep Cash + a jackpot roll when captured.
// ============================================================

[RequireComponent(typeof(SpriteRenderer))]
public class Fish : MonoBehaviour
{
    public FishCharacter Character { get; private set; }
    public int  CurrentHp { get; private set; }
    public bool IsBoss => Character != null && Character.isBoss;

    [Header("Odds (Skill × RNG)")]
    [Tooltip("Chance the fish is caught once its HP hits 0. If the roll fails it escapes with 1 HP.")]
    public float captureChance     = 0.90f;
    public float bossCaptureChance = 0.65f;

    // Table bounds (match the orthographic camera, size 5 at 16:9)
    public static float XMin = -9.5f, XMax = 9.5f, YMin = -3.6f, YMax = 4.0f;

    SpriteRenderer sr;
    Transform hpFill;
    Vector2 velocity;
    float phase, baseScale;
    bool enraged, dead;

    // ── Spawning ──────────────────────────────────────────────
    public static Fish Spawn(FishCharacter ch, Transform parent = null)
    {
        bool fromLeft = Random.value > 0.5f;
        float y = Random.Range(YMin + 0.6f, YMax - 0.6f);
        float x = fromLeft ? XMin - ch.WorldSize : XMax + ch.WorldSize;

        var go = new GameObject(ch.displayName);
        go.transform.SetParent(parent);
        go.transform.position = new Vector3(x, y, 0);
        var f = go.AddComponent<Fish>();
        f.Init(ch, fromLeft);
        return f;
    }

    public void Init(FishCharacter ch, bool fromLeft)
    {
        Character = ch;
        CurrentHp = ch.hp;
        sr = GetComponent<SpriteRenderer>();
        sr.sprite = FishSpriteFactory.Get(ch);
        sr.sortingOrder = ch.isBoss ? 4 : 2;

        baseScale = ch.WorldSize;
        transform.localScale = new Vector3(fromLeft ? baseScale : -baseScale, baseScale, 1);

        velocity = new Vector2((fromLeft ? 1 : -1) * ch.WorldSpeed, Random.Range(-0.25f, 0.25f));
        phase = Random.value * Mathf.PI * 2f;

        // Hitbox: body is ~80% wide, ~55% tall of the sprite square
        var col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.8f, ch.shape == FishShape.Puffer || ch.shape == FishShape.Crab ? 0.7f : 0.55f);
        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        if (ch.hp > 1) BuildHpBar();
        BuildValueLabel();
    }

    // ── Update ────────────────────────────────────────────────
    void Update()
    {
        if (Character == null || dead) return;

        phase += Time.deltaTime * 3f;
        Vector3 p = transform.position;
        p.x += velocity.x * Time.deltaTime;
        p.y += (velocity.y + Mathf.Sin(phase) * 0.35f) * Time.deltaTime;

        if (p.y < YMin || p.y > YMax) velocity.y = -velocity.y;
        transform.position = p;

        if (IsBoss) // breathing pulse, like the web boss
        {
            float s = baseScale * (1f + Mathf.Sin(phase * 1.5f) * 0.04f);
            transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x) * s, s, 1);
        }

        float margin = Character.WorldSize + 1f;
        if (p.x < XMin - margin || p.x > XMax + margin) Destroy(gameObject); // swam away
    }

    void OnDestroy()
    {
        if (IsBoss && UIManager.Instance != null) UIManager.Instance.BossGone();
    }

    // ── Hit resolution ────────────────────────────────────────
    /// <summary>Apply bullet damage. Returns true if the fish is captured.</summary>
    public bool TakeHit(int damage)
    {
        if (dead) return false;
        CurrentHp -= damage;
        StartCoroutine(Flash(Color.white, 0.06f));
        UpdateHpBar();

        if (IsBoss)
        {
            UIManager.Instance?.UpdateBossHealth(Mathf.Max(CurrentHp, 0), Character.hp);
            if (!enraged && CurrentHp <= Character.hp / 3) Enrage();
        }

        if (CurrentHp > 0) return false;

        float chance = IsBoss ? bossCaptureChance : captureChance;
        if (Random.value <= chance)
        {
            dead = true;
            StartCoroutine(CaptureAndDie());
            return true;
        }
        CurrentHp = 1; // escaped this time
        UpdateHpBar();
        StartCoroutine(Flash(Color.red, 0.12f));
        return false;
    }

    void Enrage()
    {
        enraged = true;
        velocity *= 1.6f;
        sr.color = new Color(1f, 0.7f, 0.7f);
        UIManager.Instance?.ShowBossPhaseAlert(2);
    }

    IEnumerator CaptureAndDie()
    {
        GetComponent<Collider2D>().enabled = false;
        float t = 0, dur = IsBoss ? 0.8f : 0.35f;
        Vector3 s0 = transform.localScale;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = t / dur;
            transform.Rotate(0, 0, 720f * Time.deltaTime);
            transform.localScale = s0 * (1f + k * 0.4f);
            sr.color = new Color(1, 1, 0.4f, 1 - k);
            yield return null;
        }
        Destroy(gameObject);
    }

    IEnumerator Flash(Color c, float d)
    {
        Color baseCol = enraged ? new Color(1f, 0.7f, 0.7f) : Color.white;
        sr.color = c;
        yield return new WaitForSeconds(d);
        if (!dead) sr.color = baseCol;
    }

    // ── HP bar & label (child objects, kept upright) ──────────
    void BuildHpBar()
    {
        var bg = MakeQuad("HpBg", new Color(0.27f, 0, 0, 0.8f), 5);
        bg.localPosition = new Vector3(0, 0.55f, 0);
        bg.localScale = new Vector3(0.8f, 0.05f, 1);
        hpFill = MakeQuad("HpFill", new Color(0, 1, 0.27f), 6);
        hpFill.SetParent(bg, false);
        hpFill.localScale = Vector3.one;
    }

    void UpdateHpBar()
    {
        if (hpFill == null) return;
        float pct = Mathf.Clamp01((float)CurrentHp / Character.hp);
        hpFill.localScale = new Vector3(pct, 1, 1);
        hpFill.localPosition = new Vector3(-(1 - pct) / 2f, 0, 0);
        hpFill.GetComponent<SpriteRenderer>().color =
            pct > 0.5f ? new Color(0, 1, 0.27f) : pct > 0.25f ? new Color(1, 0.67f, 0) : new Color(1, 0.13f, 0);
    }

    void BuildValueLabel()
    {
        var go = new GameObject("Value");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0, -0.55f, 0);
        var tm = go.AddComponent<TextMesh>();
        tm.text = "+" + (Character.value >= 1000 ? (Character.value / 1000) + "K" : Character.value.ToString());
        tm.anchor = TextAnchor.MiddleCenter;
        tm.characterSize = 0.06f / Mathf.Max(Character.WorldSize, 0.5f) * 1.2f;
        tm.fontSize = 48;
        tm.color = IsBoss ? new Color(1f, 0.84f, 0f) : Color.white;
        go.GetComponent<MeshRenderer>().sortingOrder = 7;
    }

    void LateUpdate()
    {
        // Keep child UI readable when the fish sprite is mirrored
        foreach (Transform child in transform)
        {
            var s = child.localScale;
            s.x = Mathf.Abs(s.x) * Mathf.Sign(transform.localScale.x);
            child.localScale = s;
            if (!dead) child.rotation = Quaternion.identity;
        }
    }

    Transform MakeQuad(string n, Color c, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = WhiteSprite;
        r.color = c;
        r.sortingOrder = order;
        return go.transform;
    }

    static Sprite white;
    public static Sprite WhiteSprite
    {
        get
        {
            if (white != null) return white;
            var t = new Texture2D(4, 4);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            t.SetPixels(px); t.Apply();
            white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            return white;
        }
    }
}
