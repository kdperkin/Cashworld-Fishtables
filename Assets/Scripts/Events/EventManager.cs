using UnityEngine;
using System.Collections;

// ============================================================
//  CashWorld Fish Table — EventManager.cs
//  Controls themed events, team-based modes, and special rounds.
//  Coordinates between GameManager, FishSpawner, and UIManager.
// ============================================================

public enum EventTheme
{
    None,
    GoldenHour,      // All fish give 2x points for 60s
    SharkAttack,     // Shark enemies that destroy fish (competition)
    TreasureHunt,    // Bonus treasure chest fish appear
    NightOcean,      // Visibility reduced, high-value rare fish only
    StormSurge       // Fish move faster, higher rewards
}

public class EventManager : MonoBehaviour
{
    public static EventManager Instance { get; private set; }

    // ── Inspector ─────────────────────────────────────────────
    [Header("Event Settings")]
    public EventTheme activeEvent  = EventTheme.None;
    public float pointMultiplier   = 1f;
    public bool  teamModeActive    = false;
    public int   numberOfTeams     = 2;

    [Header("Team Score Targets")]
    public int teamWinScore = 500;

    // ── State ─────────────────────────────────────────────────
    private int[] teamScores;
    private Coroutine activeEventCoroutine;

    // ── Events ────────────────────────────────────────────────
    public event System.Action<EventTheme>   OnEventStarted;
    public event System.Action               OnEventEnded;
    public event System.Action<int, int>     OnTeamScoreUpdated;  // (teamIdx, score)
    public event System.Action<int>          OnTeamWon;           // (teamIdx)

    // ─────────────────────────────────────────────────────────
    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ── Theme Dispatch ────────────────────────────────────────
    public void StartTheme(string themeName)
    {
        if (!System.Enum.TryParse(themeName, true, out EventTheme theme))
        {
            Debug.LogWarning($"[EventManager] Unknown theme: {themeName}");
            return;
        }
        StartTheme(theme);
    }

    public void StartTheme(EventTheme theme)
    {
        if (activeEventCoroutine != null) StopCoroutine(activeEventCoroutine);

        activeEvent = theme;
        OnEventStarted?.Invoke(theme);
        UIManager.Instance?.ShowEventBanner(theme.ToString());

        switch (theme)
        {
            case EventTheme.GoldenHour:    activeEventCoroutine = StartCoroutine(GoldenHourEvent());  break;
            case EventTheme.SharkAttack:   activeEventCoroutine = StartCoroutine(SharkAttackEvent()); break;
            case EventTheme.TreasureHunt:  activeEventCoroutine = StartCoroutine(TreasureHuntEvent());break;
            case EventTheme.NightOcean:    activeEventCoroutine = StartCoroutine(NightOceanEvent());  break;
            case EventTheme.StormSurge:    activeEventCoroutine = StartCoroutine(StormSurgeEvent());  break;
        }
    }

    // ── Themed Events ─────────────────────────────────────────

    IEnumerator GoldenHourEvent()
    {
        pointMultiplier = 2f;
        Debug.Log("[Event] GOLDEN HOUR — 2x points for 60s!");
        yield return new WaitForSeconds(60f);
        pointMultiplier = 1f;
        EndEvent();
    }

    IEnumerator SharkAttackEvent()
    {
        // In a full build: spawn shark enemy that eats fish near it
        // Placeholder: just announce and increase spawn density
        Debug.Log("[Event] SHARK ATTACK — Protect your fish!");
        GameManager.Instance?.fishSpawner.StartThemedEvent("SharkAttack");
        yield return new WaitForSeconds(45f);
        EndEvent();
    }

    IEnumerator TreasureHuntEvent()
    {
        // Spawns rare "treasure chest" fish with massive point values
        Debug.Log("[Event] TREASURE HUNT — Bonus fish incoming!");
        GameManager.Instance?.fishSpawner.StartThemedEvent("TreasureHunt");
        yield return new WaitForSeconds(30f);
        EndEvent();
    }

    IEnumerator NightOceanEvent()
    {
        // Reduce ambient light; spawn only rare/boss-tier fish
        Debug.Log("[Event] NIGHT OCEAN — Rare fish only!");
        UIManager.Instance?.SetNightMode(true);
        GameManager.Instance?.fishSpawner.StartThemedEvent("NightOcean");
        yield return new WaitForSeconds(50f);
        UIManager.Instance?.SetNightMode(false);
        EndEvent();
    }

    IEnumerator StormSurgeEvent()
    {
        // All fish speed boosted; higher rewards
        Debug.Log("[Event] STORM SURGE — Fast fish, big rewards!");
        pointMultiplier = 1.5f;
        GameManager.Instance?.fishSpawner.StartThemedEvent("StormSurge");
        yield return new WaitForSeconds(40f);
        pointMultiplier = 1f;
        EndEvent();
    }

    void EndEvent()
    {
        activeEvent = EventTheme.None;
        OnEventEnded?.Invoke();
        UIManager.Instance?.HideEventBanner();
        GameManager.Instance?.StartNormalPlay();
    }

    // ── Team Mode ─────────────────────────────────────────────
    public void InitTeamMode(int teams)
    {
        teamModeActive = true;
        numberOfTeams  = teams;
        teamScores     = new int[teams];
        UIManager.Instance?.ShowTeamScores(teamScores);
        Debug.Log($"[Event] Team Mode started — {teams} teams");
    }

    public void AddTeamScore(int teamIndex, int points)
    {
        if (!teamModeActive || teamScores == null) return;
        if (teamIndex < 0 || teamIndex >= teamScores.Length) return;

        teamScores[teamIndex] += points;
        OnTeamScoreUpdated?.Invoke(teamIndex, teamScores[teamIndex]);
        UIManager.Instance?.UpdateTeamScore(teamIndex, teamScores[teamIndex]);

        if (teamScores[teamIndex] >= teamWinScore)
        {
            OnTeamWon?.Invoke(teamIndex);
            UIManager.Instance?.ShowTeamWin(teamIndex, teamScores[teamIndex]);
            teamModeActive = false;
        }
    }

    public void EndTeamMode()
    {
        teamModeActive = false;
        UIManager.Instance?.HideTeamScores();
    }

    // ── Getter ────────────────────────────────────────────────
    public float GetPointMultiplier() => pointMultiplier;
}
