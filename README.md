# CashWorld Fish Table — Unity (C#)

![Characters](docs/character-roster.png)

Fish-table arcade shooter for CashWorld Casino. Uses the **same 10 characters, values, HP and spawn odds** as the web game (`crab-king.html`), drawn in code so it runs with **no sprites, prefabs, Canvas or TextMeshPro**.

## Try it in a browser
Open `web-preview.html` — a playable HTML version with the same characters and rules (no Unity needed).

## Run it in Unity (2 minutes)
1. Unity Hub → New Project → **Universal 2D** (Unity 2021.3+ / 2022 LTS / Unity 6).
2. Copy the `Assets/Scripts` folder into your project's `Assets/`.
3. In an empty scene: GameObject → Create Empty → add **PlaceholderSetup**.
4. Press **Play**.

**Controls:** aim with mouse/touch · hold click to fire · `1–5` weapon · `Q`/`E` or scroll = multiplier · **PAY TABLE** button shows every character.

## Characters (from crab-king.html `FISH_TYPES`)
| Character | Value | HP | Spawn weight | Notes |
|---|---|---|---|---|
| Small Fish | 5 | 1 | 30% | |
| Clownfish | 10 | 1 | 20% | |
| Pufferfish | 20 | 2 | 15% | |
| Squid | 35 | 2 | 12% | fast |
| Turtle | 50 | 3 | 9% | slow |
| Shark | 100 | 4 | 6% | fastest |
| Octopus | 150 | 5 | 4% | |
| Whale | 300 | 8 | 2.5% | |
| **Crab King** | 800 | 20 | 0.5% + boss rounds | BOSS · 5% → 50K SC jackpot |
| **Dragon** | 2,000 | 40 | 0.1% + boss rounds | BOSS · 30% → 100K SC jackpot |

Edit them in `Fish/FishCharacter.cs` — one line per character.

## Economy (matches web)
- Weapons: Basic 1G · Power 3G · Rocket 10G · Laser 50G · Nuke 100G (damage 1/2/3/5/8)
- Multiplier: x1 x2 x5 x10 x20 x50 → **cost = tier × mult**, **payout = fish value × mult** (Gold)
- Boss kill: +10% of payout as Sweep Cash, ×2 bonus round for 15s, jackpot roll
- Progressive jackpot pool fed 5% of every shot; tiered MINI→GRAND every 60 captures
- Start: 12,500 GC / 1,200 SC (`CurrencyManager.ReloadGold()` = hook for Stripe/backend)

## Rounds & modes
Normal play → **Boss round** every 75s (Crab King 80% / Dragon 20%) → every 3rd cycle a **themed event**: Golden Hour, Shark Attack, Treasure Hunt, Night Ocean, Storm Surge. Seats 2–4 are **bots** (Shark_Kx23, OceanRider, MantaRay_99) so the table feels multiplayer; team mode lives in `EventManager`.

## Files
```
Assets/Scripts/
├── Core/      PlaceholderSetup (one-click scene) · GameManager (rounds) · OceanBackground · FxManager
├── Fish/      FishCharacter (roster) · FishSpriteFactory (code-drawn art) · Fish · FishSpawner
├── Weapons/   Cannon (tiers, multipliers, bots) · Bullet (ricochet, payouts)
├── Players/   PlayerController (seats)
├── Currency/  CurrencyManager (GC / SC wallets)
├── Events/    JackpotManager · EventManager
└── UI/        UIManager (self-drawing HUD + pay table)
```

## Next steps
- Real art: drop sprites in and return them from `FishSpriteFactory.Get()` per character id.
- Server-side outcomes (FAQ promises server logic): move capture rolls to the Railway backend.
- Real multiplayer: replace bot seats with networked players.

## Connecting to the backend (points, real results)
See **UNITY_3D_CONNECTION.md** and the scripts in `Assets/Scripts/CashWorldNet/`. The server decides every hit; the 2D scripts above are an offline demo only.
