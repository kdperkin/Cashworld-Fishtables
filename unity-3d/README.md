# CashWorld Fish Tables — Unity 3D (galaxy edition)

The live 3D game from the Unity project on the Mac (`/Users/hpg/Cashworld`, Unity 6, URP).
This folder holds its C# scripts. Art (the Meshy character models in `Assets/characters`, GalaxyBox2) stays in the Unity project.

## How it plays
- Characters swim across a slowly drifting galaxy.
- **Tap** a character to fire one plasma net at it (one tap = one shot; the shot follows the character you tapped).
- Tapping empty space fires a net at that spot.
- Each shot costs the current bet in points. Catching a character pays **bet x its point value**.
- Bet buttons and AUTO fire stay on the HUD; taps on buttons never shoot.

## Character point values (bet x value)
| Character | Value | | Character | Value |
|---|---|---|---|---|
| Cosmic Spaceship (boss) | 75 | | Nebula Turtle | 15 |
| Star Dragon (boss) | 50 | | Constellation Fish | 12 |
| Galaxy Whale (boss) | 40 | | Purple Starfish | 10 |
| Astronaut (boss) | 35 | | Moon Puffer | 8 |
| Star Shark (boss) | 30 | | Cosmic Seahorse | 6 |
| Cosmic Orca | 25 | | Meteor Fish | 5 |
| Lunar Ray | 20 | | Star Jelly | 4 |
| Space Flamingo | 18 | | Rocket Fish | 2 |

Change values, size, speed or spawn chance in `Assets/Scripts/Editor/CharacterPrefabBuilder.cs`, then in Unity choose **CashWorld > Rebuild Character Prefabs**.
