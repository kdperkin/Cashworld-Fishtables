# Connecting your Unity 3D game to the CashWorld backend

The server decides every result. Your Unity game draws the fish, fires the bullets and plays the animations; when a bullet touches a fish it asks the server "this player hit this fish with this bet", and the server answers with the bet taken, whether the fish was caught, the payout and the new balance. Nothing in the app can change a result, so nobody can hack in a win.

```
Unity game                                   Railway backend
──────────                                   ───────────────
Sign in ─────────── POST /api/auth/login ──▶ checks password, returns tokens
Join table ──────── GET  /api/fish/tables/:id ▶ bets allowed, max bet now, fish list
Bullet hits shark ─ POST /api/fish/tables/:id/hit ▶ takes bet, rolls capture, pays, logs
                  ◀─ { captured, payout, balance, dailyAllowance }
Play capture / miss animation, show balance from the server
```

Bullets that miss everything cost nothing. A bet is only taken when a bullet hits a fish.

## 1. Add the scripts

Copy the folder `Assets/Scripts/CashWorldNet/` into your Unity 3D project's `Assets/Scripts/`. It has:

| Script | Goes on | Does |
|---|---|---|
| `CashWorldApi.cs` | an empty GameObject in your first scene | All server calls, sign-in, automatic token refresh |
| `FishTableSession.cs` | an empty GameObject in the table scene | Your seat: chosen weapon and multiplier, points, sends hits |
| `NetFish.cs` | every fish prefab (needs a Collider) | Reports hits; plays capture when the server says so |
| `NetBullet.cs` | the bullet prefab (trigger Collider + kinematic Rigidbody) | Flies, bounces off walls, reports the first fish it touches |
| `NetCannon.cs` | your cannon | Example aiming and firing. Replace the visuals, keep the logic |
| `CashWorldTestHud.cs` | anything | Temporary sign-in box and status text for testing |
| `ApiModels.cs` | — | Data classes matching the server's JSON |

No extra packages are needed. These scripts use only `UnityWebRequest` and `JsonUtility`.

## 2. Set up the scene

1. **Bootstrap object.** Create an empty GameObject named `CashWorld`, add **CashWorldApi**, and set **Base Url** to your backend address (`https://cashworld-backend-production.up.railway.app`). It survives scene loads.
2. **Table session.** In the table scene, create an empty GameObject, add **FishTableSession**, and set **Table Id** to a table you opened in the admin dashboard, such as `launch-1`.
3. **Fish prefabs.** Add a Collider and **NetFish** to each fish model. Set **Fish Id** to one of the server's roster ids:
   `small_fish` (pays 5× bet), `clownfish` (10×), `pufferfish` (20×), `squid` (35×), `turtle` (50×), `shark` (100×), `octopus` (150×), `whale` (300×), `crab_king` (800×, boss), `dragon` (2000×, boss).
   Wire **On Captured** to your explosion or coin effects; it receives the payout. Wire **On Hit Not Captured** to a hit flash.
4. **Bullet prefab.** Add a SphereCollider with **Is Trigger** on, a Rigidbody with **Is Kinematic** on, and **NetBullet**. If your table has walls, tag them `TableWall` and bullets will bounce off them.
5. **Cannon.** Add **NetCannon** and assign the bullet prefab, the muzzle (barrel tip, facing +Z) and the barrel transform. Set **Table Height** to the Y position fish swim at.
6. **Testing.** Add **CashWorldTestHud** to any object, press Play, and sign in with a player account that has points loaded from the admin dashboard.

## 3. How the pieces talk

```csharp
using CashWorld.Net;

// Sign in (your login screen)
CashWorldApi.I.Login(username, password,
    user => SceneManager.LoadScene("Table"),
    err  => errorText.text = err.message);

// HUD: listen to the session
var s = FishTableSession.Current;
s.OnPointsChanged += p => pointsText.text = p.ToString("N0");
s.OnBetChanged    += (w, m) => betText.text = $"Bet {s.Bet}";
s.OnError         += e => ShowToast(e.message);       // messages are written for players
s.OnTableLoaded   += t => BuildBetButtons(t.bets);     // grey out bets where available == false

// Weapon / multiplier buttons
s.SetWeapon(2);        // Rocket
s.SetMultiplier(5);

// Firing (what NetCannon does)
if (s.TryReserveShot()) { /* spawn NetBullet and call Launch(dir, s.WeaponIndex, s.Multiplier) */ }

// Rewards screen
CashWorldApi.I.GetRewards(rewards => Show(rewards), err => ShowToast(err.message));
CashWorldApi.I.Redeem(reward.id, "", r => ShowToast($"Requested {r.rewardName}"), err => ShowToast(err.message));
```

**Always show the balance from the server** (`HitResult.balance`, `OnPointsChanged`). Never calculate it in the app.

## 4. Errors your game should handle

| `error` code | When | What to show / do |
|---|---|---|
| `INSUFFICIENT_POINTS` | Not enough points for the bet | "Not enough points." Offer the rewards or support screen |
| `DAILY_WIN_LIMIT` | Player has won their daily limit | Lock firing until midnight Eastern; `Locked` is set for you |
| `NEAR_DAILY_LIMIT` | The bet could pass the limit | "Lower your bet"; `allowance` says how much is left |
| `TABLE_MAX_BET` / `TABLE_PAUSED` | The table's pool is low | Grey out bigger bets; the session refreshes the table for you |
| `BET_TOO_HIGH` | Bet over this table's max | Shouldn't happen if you only offer `bets` from the table |
| `RATE_LIMIT` | More than 15 hits a second | Keep `fireInterval` at 0.1 s or more |
| `SESSION_EXPIRED` | Sign-in expired (7 days) | Go back to the sign-in screen |
| `NETWORK` | No connection | The session retries the same shot twice automatically; then show "Connection lost" |

## 5. Things to know

- **Retries are safe.** Each hit carries a unique `shotId`. If the connection drops after the server took the bet, resending the same id returns the original result and never charges twice.
- **Fish HP bars are cosmetic.** Capture is decided per hit by the server's odds. If you show HP, never let it reach zero unless the server said `captured`.
- **Two players and one fish.** Each hit is its own bet. If two bullets both capture the same fish, both pay; play one capture animation.
- **Multiplayer.** Every seat's hits go through the same endpoint, so the odds are the same for everyone. For other players' cannons and shared fish positions in real time, the backend already runs Socket.IO (`game:join`, `game:shoot` with the same payload and an acknowledgement). Add a Socket.IO client package when you get there.
- **WebGL builds.** If you host a WebGL build on a website, add that site's address to `CORS_EXTRA_ORIGINS` in Railway's variables, comma-separated. Desktop and mobile builds need nothing.
- **Don't use the old 2D `Fish.cs`, `Bullet.cs` or `CurrencyManager.cs` capture logic for points.** They decide wins on the device. They're only useful as an offline demo.
