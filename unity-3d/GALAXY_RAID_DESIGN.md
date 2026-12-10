# CashWorld: Galaxy Raid — Game Design

Galaxy Raid plays like the *Ocean King 3: Monster Awaken* cabinet (pay table, special crabs, lightning/vortex fish, bonus games, Power Up bosses), re-themed as a space game with CashWorld's own characters and art.

All values are **points × bet**. Code: `Assets/Scripts/Gameplay/GalaxyRaidPaytable.cs` (characters) and `GalaxyRaidRules.cs` (odds and features).

## Pay table

| # | Galaxy Raid character | Cabinet equivalent | Odds LOW | Odds HIGH | Extra |
|---|---|---|---|---|---|
| 1 | Rocket Fish | flying fish | 2 | 2 | Vortex |
| 2 | Meteor Fish | clown fish | 3 | 3 | Lightning, Vortex |
| 3 | Star Jelly | butterfly fish | 4 | 4 | Lightning, Vortex |
| 4 | Moon Puffer | fugu | 5 | 5 | Lightning, Vortex |
| 5 | Cosmic Seahorse | lionfish | 6 | 6 | Lightning, Vortex |
| 6 | Purple Starfish | flatfish | 7 | 7 | Lightning, Vortex |
| 7 | Comet Lobster *(new model)* | lobster | 8 | 8 | Lightning, Vortex |
| 8 | Constellation Fish | spearfish | 9 | 9 | Vortex |
| 9 | Nebula Octopus *(new model)* | octopus | 10 | 10 | Lightning, Vortex |
| 10 | Pulsar Lanternfish *(new model)* | lantern fish | 12 | 12 | Vortex |
| 11 | Nebula Turtle | sea turtle | 15 | 15 | Vortex |
| 12 | Space Flamingo | saw shark | 18 | 18 | |
| 13 | Lunar Ray | devilfish | 20 | 20 | |
| 14 | Jumbo Astronaut | jumbo fish | 10–30 | 20–60 | |
| 15 | Star Shark | shark | 20–60 | 30–100 | |
| 16 | Cosmic Orca | killer whale | 30–100 | 60–200 | |
| 17 | Galaxy Whale | imperial whale | 100 | 350 | |
| 18 | Supernova Bomb Crab *(new model)* | super bomb crab | special | special | chained bomb blasts |
| 19 | Laser Crab *(new model)* | laser crab | special | special | one laser shot |
| 20 | Drill Crab *(new model)* | drill crab | special | special | bouncing drill, explodes |
| 21 | Jackpot Roulette Crab *(new model)* | roulette crab | special | special | roulette up to x800 |
| 22 | Flaming Star Dragon | flaming dragon | 100–250 | 100–800 | POWER UP |
| 23 | Fire Star Cruiser | fire dragon turtle | 100–250 | 100–800 | POWER UP |
| 24 | Almighty Cosmic Kraken *(new model)* | almighty octopus | 100–500 | 100–1000 | POWER UP |
| 25 | Emperor Star Crab *(new model)* | emperor crab | 100–500 | 100–1000 | POWER UP |
| 26 | Void Monster *(new model)* | darkness monster | 100–500 | 100–1000 | POWER UP |
| 27 | Ancient Astro-Croc *(new model)* | ancient crocodile | 100–500 | 100–1000 | POWER UP |
| 28 | Thunder Nebula Dragon *(new model)* | thunder dragon | special | special | strikes every fish, x1–x3 |

Characters marked *new model* currently use a tinted stand-in model so the game runs today.

## Features

| Galaxy Raid | Cabinet | What happens |
|---|---|---|
| Supernova Bomb | Super Bomb Crab | Big blast + 4 chained blasts; catches what's inside |
| Laser Beam | Laser Crab | Next tap fires a free laser (8 s, then auto-fires) |
| Breaking Drill | Drill Crab | Drill bounces around 5 s, then self-explodes |
| Jackpot Roulette | Roulette Crab | 3 rings, tap to stop; inner ring pays most (max x800) |
| Lightning Chain | Lightning fish | Chains 4–10 catches until it runs out |
| Vortex | Vortex fish | Pulls every fish of the same kind into a whirlpool |
| Meteor Blitz | Fast Bombs | 10 s of free rapid fire |
| Solar Storm | Fire Storm | 12 s free fire; catches add time and raise a multiplier (to x5) applied at the end |
| Thunder Dragon | Thunder Dragon | Lightning strikes every fish on screen, win x1–x3 |
| Awaken Attack | POWER UP | Boss catch has a 25% chance of x2–x5 |
| Rockets | Rocket | 1.5% of shots also launch 3 free rockets |
| Weapons | Switch weapon | CANNON (tap), MACHINE GUN (hold), LOCK-ON (tap a target) |

Not built yet: **Golden Treasures** (the multi-player searchlight bonus) — needs online multiplayer first.

## Operator settings (GameManager in the scene)

| Setting | Range | Default |
|---|---|---|
| Odds Level | LOW / HIGH | LOW |
| Chance Level | 1–26 (higher = harder) | 4 (= 97% return) |
| Min bet / Max bet | ladder 1 … 1000 | 1 / 1000 |

Catch math: each net rolls `RTP ÷ (expected points)` per character, divided by the number of characters the net touched, so a shot returns RTP on average. When the game is connected to the CashWorld server, the server's pay templates and daily limits are the final word.

## New characters to make in Meshy

Space theme, glowing, stylized, side view. After generating, put the folder in `Assets/characters`, set `Model = …` for that character in `GalaxyRaidPaytable.cs`, and run **CashWorld > Rebuild Character Prefabs**.

1. **Comet Lobster** – a cosmic lobster with a comet-fire tail, red and orange, glowing claws.
2. **Nebula Octopus** – a pink-purple octopus with nebula swirls on its skin and starry tentacles.
3. **Pulsar Lanternfish** – a deep-space anglerfish whose lure is a pulsing star; teal glow.
4. **Supernova Bomb Crab** – a crab carrying three round black cosmic bombs with lit fuses on its back.
5. **Laser Crab** – a mechanical crab with a laser cannon mounted on its shell, red lens.
6. **Drill Crab** – a metal crab with a giant spinning drill for one claw, blue steel.
7. **Jackpot Roulette Crab** – a green crab whose shell is a golden roulette wheel.
8. **Almighty Cosmic Kraken** – a huge purple space kraken with galaxy-patterned tentacles (boss).
9. **Emperor Star Crab** – a giant golden armored crab with a crown of stars (boss).
10. **Void Monster** – a dark purple shadow sea-beast with glowing eyes and black-hole aura (boss).
11. **Ancient Astro-Croc** – an armored crocodile made of moon rock with green crystal spikes (boss).
12. **Thunder Nebula Dragon** – a long Eastern dragon of blue lightning and nebula clouds (top boss).
