# CashWorld: Galaxy Raid — Unity 3D

The live 3D game from the Unity project on the Mac (`/Users/hpg/Cashworld`, Unity 6, URP).
This folder holds its C# scripts. Art (the Meshy character models in `Assets/characters`, GalaxyBox2) stays in the Unity project.

## How it plays
- Characters swim across a slowly drifting galaxy.
- **Tap** a character to fire one plasma net at it (one tap = one shot; the shot follows the character you tapped).
- Tapping empty space fires a net at that spot.
- Each shot costs the current bet in points. Catching a character pays **bet x its point value**.
- Bet buttons and AUTO fire stay on the HUD; taps on buttons never shoot.

## Pay table, features and new characters
See [GALAXY_RAID_DESIGN.md](GALAXY_RAID_DESIGN.md).

Change values in `Assets/Scripts/Gameplay/GalaxyRaidPaytable.cs`, then in Unity choose **CashWorld > Rebuild Character Prefabs**.
