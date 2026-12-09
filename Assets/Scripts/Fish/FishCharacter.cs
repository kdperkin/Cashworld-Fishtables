using UnityEngine;

// ============================================================
//  CashWorld Fish Table — FishCharacter.cs
//  The full character roster, ported 1:1 from the FISH_TYPES
//  table in cashworld-vercel/crab-king.html so the Unity game
//  and the web game share the same fish, values and odds.
// ============================================================

public enum FishShape { Fish, Puffer, Squid, Turtle, Shark, Octopus, Whale, Crab, Dragon }

[System.Serializable]
public class FishCharacter
{
    public string    id;            // matches crab-king.html "name"
    public string    displayName;
    public FishShape shape;
    public int       value;         // Gold payout per capture (× bet)
    public float     speed;         // web px/frame → converted below
    public float     size;          // web px → converted below
    public int       hp;            // hits required
    public Color     color;
    public float     rarity;        // spawn weight
    public bool      isBoss;
    public float     jackpotChance; // chance a kill triggers a jackpot
    public int       jackpotAmount;

    // Web game runs at ~60px per world unit / 60fps → Unity units/sec
    public float WorldSize  => size / 40f;
    public float WorldSpeed => speed * 0.9f;

    public FishCharacter(string id, string name, FishShape shape, int value, float speed,
                         float size, int hp, string hex, float rarity,
                         bool boss = false, float jpChance = 0f, int jpAmount = 0)
    {
        this.id = id; displayName = name; this.shape = shape; this.value = value;
        this.speed = speed; this.size = size; this.hp = hp; this.rarity = rarity;
        isBoss = boss; jackpotChance = jpChance; jackpotAmount = jpAmount;
        ColorUtility.TryParseHtmlString(hex, out color);
    }
}

public static class FishRoster
{
    // id, name, shape, value, speed, size, hp, color, rarity, boss, jackpot%, jackpot amount
    public static readonly FishCharacter[] All =
    {
        new FishCharacter("small_fish", "Small Fish", FishShape.Fish,    5,    2.5f, 28,  1,  "#44BBFF", 0.300f),
        new FishCharacter("clownfish",  "Clownfish",  FishShape.Fish,    10,   2.0f, 32,  1,  "#FF6622", 0.200f),
        new FishCharacter("pufferfish", "Pufferfish", FishShape.Puffer,  20,   1.5f, 36,  2,  "#FFAA00", 0.150f),
        new FishCharacter("squid",      "Squid",      FishShape.Squid,   35,   3.0f, 34,  2,  "#AA44FF", 0.120f),
        new FishCharacter("turtle",     "Turtle",     FishShape.Turtle,  50,   1.0f, 42,  3,  "#44CC44", 0.090f),
        new FishCharacter("shark",      "Shark",      FishShape.Shark,   100,  3.5f, 52,  4,  "#2266AA", 0.060f),
        new FishCharacter("octopus",    "Octopus",    FishShape.Octopus, 150,  1.8f, 48,  5,  "#FF2277", 0.040f),
        new FishCharacter("whale",      "Whale",      FishShape.Whale,   300,  0.8f, 72,  8,  "#4488FF", 0.025f),
        new FishCharacter("crab_king",  "Crab King",  FishShape.Crab,    800,  1.2f, 88,  20, "#FF2200", 0.005f, true, 0.05f, 50000),
        new FishCharacter("dragon",     "Dragon",     FishShape.Dragon,  2000, 2.0f, 100, 40, "#FFDD00", 0.001f, true, 0.30f, 100000),
    };

    public static FishCharacter Get(string id) => System.Array.Find(All, c => c.id == id);

    /// <summary>Weighted random pick, same algorithm as pickFishType() on the web.</summary>
    public static FishCharacter PickRandom(bool includeBosses = true)
    {
        float total = 0;
        foreach (var c in All) if (includeBosses || !c.isBoss) total += c.rarity;
        float r = Random.value * total, cum = 0;
        foreach (var c in All)
        {
            if (!includeBosses && c.isBoss) continue;
            cum += c.rarity;
            if (r < cum) return c;
        }
        return All[0];
    }

    public static FishCharacter PickBoss() =>
        Random.value < 0.8f ? Get("crab_king") : Get("dragon");
}
