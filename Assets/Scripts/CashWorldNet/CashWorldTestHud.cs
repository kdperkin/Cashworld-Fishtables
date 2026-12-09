using UnityEngine;

// ============================================================
//  CashWorld — CashWorldTestHud.cs
//  Bare-bones sign-in box and status readout so you can play
//  against the real server before your own UI exists.
//  Add it to any GameObject; delete it when your UI is ready.
// ============================================================

namespace CashWorld.Net
{
    public class CashWorldTestHud : MonoBehaviour
    {
        string user = "", pass = "", lastMessage = "", lastResult = "";

        void Start()
        {
            // Sign back in silently if a session was saved
            if (CashWorldApi.I != null) CashWorldApi.I.ResumeSession(() => lastMessage = "Signed in.", e => { });
        }

        void OnEnable()  { Invoke(nameof(Hook), 0.1f); }
        void Hook()
        {
            var s = FishTableSession.Current;
            if (s == null) return;
            s.OnError += e => lastMessage = e.message;
            s.OnHitResolved += r => lastResult = r.captured ? $"Captured {r.fishId}: +{r.payout}" : $"Hit {r.fishId}: -{r.bet}";
        }

        void OnGUI()
        {
            var api = CashWorldApi.I;
            GUILayout.BeginArea(new Rect(10, 10, 320, 400), GUI.skin.box);
            if (api == null) { GUILayout.Label("Add CashWorldApi to the scene."); GUILayout.EndArea(); return; }

            if (!api.IsLoggedIn)
            {
                GUILayout.Label("Sign in");
                user = GUILayout.TextField(user);
                pass = GUILayout.PasswordField(pass, '*');
                if (GUILayout.Button("Sign in"))
                    api.Login(user, pass, u => lastMessage = $"Welcome {u.username}", e => lastMessage = e.message);
            }
            else
            {
                var s = FishTableSession.Current;
                GUILayout.Label($"Player: {api.User?.username}");
                if (s != null && s.Table != null)
                {
                    GUILayout.Label($"Table: {s.Table.name}  (payback {s.Table.rtp * 100:0.#}%)");
                    GUILayout.Label($"Points: {s.Points:N0}");
                    GUILayout.Label($"Bet: {s.Bet}  (weapon {s.WeaponIndex + 1}, x{s.Multiplier})   max now {s.Table.tableMaxBet}");
                    if (s.Summary?.limits != null) GUILayout.Label($"Can still win today: {s.Summary.limits.winAllowanceLeft:N0}");
                    if (s.Locked) GUILayout.Label("Daily win limit reached");
                }
                else GUILayout.Label("Joining table…");
                if (GUILayout.Button("Sign out")) api.Logout();
            }
            GUILayout.Space(6);
            GUILayout.Label(lastResult);
            GUILayout.Label(lastMessage);
            GUILayout.EndArea();
        }
    }
}
