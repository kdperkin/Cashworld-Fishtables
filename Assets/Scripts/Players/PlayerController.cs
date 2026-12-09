using UnityEngine;
using System.Collections.Generic;

// ============================================================
//  CashWorld Fish Table — PlayerController.cs
//  One seat at the table. Seat 0 is the human player (bottom
//  centre); seats 1–3 are filled by bots for the multiplayer
//  feel until real networked players replace them.
// ============================================================

public class PlayerController : MonoBehaviour
{
    static readonly Dictionary<int, PlayerController> registry = new Dictionary<int, PlayerController>();
    public static PlayerController GetPlayer(int i) => registry.TryGetValue(i, out var p) ? p : null;

    public int    playerIndex;
    public string playerName = "You";
    public int    teamIndex;
    public Cannon cannon;
    public int    score;

    // Bottom-centre for the human, then bottom-left, bottom-right, top-centre (facing down)
    public static readonly Vector3[] Seats =
    {
        new Vector3(0f,   -4.55f, 0),
        new Vector3(-6.2f,-4.55f, 0),
        new Vector3(6.2f, -4.55f, 0),
        new Vector3(0f,    4.85f, 0),
    };
    public static readonly Color[] SeatColors =
    {
        new Color(0.2f, 0.55f, 1f), new Color(1f, 0.3f, 0.3f), new Color(0.2f, 0.85f, 0.4f), new Color(0.85f, 0.35f, 1f),
    };
    public static readonly string[] BotNames = { "You", "Shark_Kx23", "OceanRider", "MantaRay_99" };

    public static PlayerController CreateSeat(int index, bool bot, Transform parent = null)
    {
        var go = new GameObject($"Seat_{index}_{BotNames[index]}");
        go.transform.SetParent(parent);
        go.transform.position = Seats[index];

        var pc = go.AddComponent<PlayerController>();
        pc.playerIndex = index;
        pc.playerName = BotNames[index];
        pc.teamIndex = index % 2;

        var cannon = go.AddComponent<Cannon>();
        cannon.playerIndex = index;
        cannon.isBot = bot;
        cannon.seatColor = SeatColors[index];
        pc.cannon = cannon;

        registry[index] = pc;
        return pc;
    }

    void OnDestroy() { if (GetPlayer(playerIndex) == this) registry.Remove(playerIndex); }

    public void AddScore(int points)
    {
        score += points;
        if (EventManager.Instance != null && EventManager.Instance.teamModeActive)
            EventManager.Instance.AddTeamScore(teamIndex, points);
    }
}
