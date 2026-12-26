# Galaxy Raid: fishing grounds, cannon multipliers, skills, and fish behaviour

Spec for the Unity client and the server contract. Written 2026-12-26 from GALAXY_RAID_MECHANICS_HANDOFF.md.
Reference only: the GitHub showcase page (niubideren111/fishing-game-source) is a third-party product that says
its material is for evaluation only. Its code and assets are NOT used here. Gameplay ideas only.

## Status

- Client work lands behind the feature flag `GalaxyRaidFeatures.FishingGrounds` (default OFF). With the flag off, the
  game plays exactly as it does today.
- Anything that changes money (multiplier ladders above 3x, skill costs, the 500-point shot cap, payback 0.92) needs
  owner approval and server work first. It is listed in "Decisions needed" below and is NOT switched on by the client.

## 1. Fishing grounds

Three grounds. Each has its own multiplier ladder, fish mix, and boss list.

| Ground | Multiplier ladder | Bosses |
|---|---|---|
| Newbie Beach | 1, 2, 3, 5x | none |
| Deep Sea Giants | 5, 10, 20, 50x | Galaxy Whale |
| Ghost Captain | 10, 25, 50, 100x | Emperor Star Crab, Thunder Nebula Dragon |

Values come from the existing GalaxyRaidPaytable (point values per character). The ladders above are the handoff's
reference and are not verified against the Unity scripts yet.

Client: `GalaxyRaidGrounds.cs` holds the ground table (id, name, ladder, fish mix ids, boss ids). Read-only data.

## 2. Multiplier control

- The player picks the cannon multiplier from the current ground's ladder.
- If the points balance can't cover the current multiplier's shot cost, the multiplier drops to the highest affordable
  step automatically. The client shows the drop; the server decides the affordable step.
- Today the shot multiplier is 1 to 3 (`GameManager.ShotMultiplier`, clamped). Ladders above 3x need a server change
  (see Decisions).

## 3. Shooting

- Tap fires one shot.
- Hold fires repeatedly, about every 0.15 s.
- Auto-fire fires about every 0.6 s.
- Lock-on aims at the nearest fish.

Client only. Each shot still sends one request to the server; the server rolls and pays.

## 4. Skills (each with a cooldown)

| Skill | Effect | Cost | Cooldown |
|---|---|---|---|
| Freeze | all fish slow to 20% speed for 4 s | free | 20 s |
| Laser | the next shot pierces every fish in its path | 2x the bet | 25 s |
| Bomb | the next shot explodes on contact, hitting everything within 150 px | 3x the bet | 30 s |

- Freeze is visual and timing only on the client. Speed changes do not decide hits.
- Laser and Bomb change what the next shot hits, so the server must know which skill is armed and must charge the cost.
  Until the server supports it, the client does not send the skill flag.

## 5. Fish behaviour

- Schools of 2 to 4 fish spawn every 1.3 to 2.2 s.
- A boss spawns every 45 s on grounds that have one.
- A fish tide sends 12 fish in waves of one every 0.5 s, once every 60 s.

Spawn timing is client-side presentation. Spawn timing never decides a payout.

## 6. Payout math

- Hit chance per fish = PAYBACK / fish value, with PAYBACK = 0.92.
- Win = bet x fish value, capped at 500 points per shot.
- Matches the FISH_TABLE_SYSTEM.md engine.
- The server does the rolling and the cap. Unity is display-only for results: it shows what the server returns
  (captured, payout, balance). It never decides hits or pays out.

## Decisions needed (owner)

1. **Ladders above 3x** (5x to 100x) need the server to accept them, and the server limits must cover them. Today's
   Galaxy limits and PAYBACK tiers in `R.rtpFor` are not the same as the handoff's 0.92. Which one wins?
2. **Skill costs** (Laser 2x, Bomb 3x) and the 500-point shot cap: approve the numbers.
3. **Bomb and Laser on the server**: they change what a shot hits, so they need a server-side rule and a test before
   they go live.
4. **Overlap with existing mechanics**: the game already has Power Up bosses, Lightning and Vortex variants, and
   special crabs. Confirm which of these stay, and where grounds apply to them.

## Acceptance (client)

- Flag off: the game matches the build before this change (no visible or behavioural difference).
- Flag on, no server support yet: grounds show, cooldown HUD shows, shots still use the current 1 to 3x. No skill is sent.
- Every skill has a cooldown timer that matches the table above, verified in play mode.
