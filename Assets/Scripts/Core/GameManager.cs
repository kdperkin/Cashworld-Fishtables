using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — GameManager.cs
//  Round flow:  Normal play ─(timer)→ Boss round ─→ Normal play
//               every Nth normal round → random themed event
//               every N captures → tiered jackpot for that shooter
// ============================================================

public enum GameState { Idle, Playing, BossRound, EventMode }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Managers")]
    public FishSpawner  fishSpawner;
    public EventManager eventManager;

    [Header("Players")]
    public List<PlayerController> players = new List<PlayerController>();

    [Header("Timing")]
    public float bossEvery        = 75f;  // seconds of normal play before a boss round
    public float bossRoundLength  = 40f;
    public int   eventEveryRounds = 3;    // themed event after every N boss rounds
    public int   jackpotEveryCaptures = 60;

    public GameState State { get; private set; } = GameState.Idle;
    public float RoundTimeLeft { get; private set; }
    public int   TotalCaptures { get; private set; }

    int bossRounds;
    static readonly string[] Themes = { "GoldenHour", "SharkAttack", "TreasureHunt", "NightOcean", "StormSurge" };

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start() => StartNormalPlay();

    void Update()
    {
        if (State != GameState.Playing) return;
        RoundTimeLeft -= Time.deltaTime;
        if (RoundTimeLeft <= 0)
        {
            if (bossRounds > 0 && bossRounds % eventEveryRounds == 0 && eventManager != null)
                StartThemedEvent(Themes[Random.Range(0, Themes.Length)]);
            else
                StartCoroutine(BossRound());
        }
    }

    public void StartNormalPlay()
    {
        State = GameState.Playing;
        RoundTimeLeft = bossEvery;
        fishSpawner.StartNormalWaves();
    }

    IEnumerator BossRound()
    {
        State = GameState.BossRound;
        bossRounds++;
        UIManager.Instance?.ShowBanner("!! BOSS ROUND !!", 2.5f, new Color(1f, 0.2f, 0.2f));
        fishSpawner.StopWaves();
        yield return new WaitForSeconds(2f);
        fishSpawner.SpawnBoss();
        fishSpawner.StartThemedEvent("Escort"); // light escort school while the boss is out

        RoundTimeLeft = bossRoundLength;
        while (RoundTimeLeft > 0) { RoundTimeLeft -= Time.deltaTime; yield return null; }
        StartNormalPlay();
    }

    public void StartThemedEvent(string theme)
    {
        State = GameState.EventMode;
        bossRounds++; // so the next timer goes back to a boss round
        eventManager.StartTheme(theme); // EventManager calls StartNormalPlay() when it ends
    }

    /// <summary>Called by Bullet after every capture.</summary>
    public void RegisterFishCapture(int gold, int playerIndex)
    {
        TotalCaptures++;
        if (TotalCaptures % jackpotEveryCaptures == 0)
            JackpotManager.Instance?.TriggerJackpot(playerIndex);
    }
}
