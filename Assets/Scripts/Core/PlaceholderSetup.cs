using UnityEngine;

// ============================================================
//  CashWorld Fish Table — PlaceholderSetup.cs
//  ONE-CLICK SCENE BUILDER.
//  Attach to an empty GameObject in an empty scene and press
//  Play. Builds the camera, ocean table, all managers, the HUD,
//  your cannon + bot seats, and starts the fish rounds.
//  Nothing else needs to be set up — no prefabs, sprites,
//  Canvas or TextMeshPro.
// ============================================================

public class PlaceholderSetup : MonoBehaviour
{
    [Header("Table")]
    [Range(1, 4)] public int seats = 4;          // seat 0 = you, others = bots
    public bool  botsFillEmptySeats = true;

    [Header("Rounds")]
    public float bossEverySeconds = 75f;

    void Awake()
    {
        Application.targetFrameRate = 60;
        var cam = SetupCamera();

        // Table bounds follow the camera so any aspect ratio works
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Fish.XMin = -halfW + 0.3f; Fish.XMax = halfW - 0.3f;
        Fish.YMin = -halfH + 1.4f; Fish.YMax = halfH - 1.0f;

        new GameObject("Ocean").AddComponent<OceanBackground>();

        var root = new GameObject("Managers").transform;
        Add<CurrencyManager>("CurrencyManager", root);
        Add<JackpotManager>("JackpotManager", root);
        var events  = Add<EventManager>("EventManager", root);
        Add<UIManager>("UIManager", root);
        var spawner = Add<FishSpawner>("FishSpawner", root);

        var gm = Add<GameManager>("GameManager", root);
        gm.fishSpawner  = spawner;
        gm.eventManager = events;
        gm.bossEvery    = bossEverySeconds;

        var seatRoot = new GameObject("Seats").transform;
        for (int i = 0; i < seats; i++)
        {
            if (i > 0 && !botsFillEmptySeats) break;
            gm.players.Add(PlayerController.CreateSeat(i, i > 0, seatRoot));
        }

        Debug.Log("[CashWorld] Fish table ready — " + FishRoster.All.Length + " characters loaded. " +
                  "Aim with the mouse, hold click to fire, 1–5 = weapon, Q/E = multiplier.");
    }

    Camera SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.03f, 0.1f);
        cam.transform.position = new Vector3(0, 0, -10);
        return cam;
    }

    static T Add<T>(string name, Transform parent) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        return go.AddComponent<T>();
    }
}
