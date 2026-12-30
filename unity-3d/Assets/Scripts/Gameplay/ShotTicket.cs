using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// One paid shot sent to the server. The projectile and its net carry the ticket,
    /// and the net waits until the server's answer arrives before it shows a catch.
    /// </summary>
    [System.Serializable]
    public class ShotTicket
    {
        public readonly string ShotId = System.Guid.NewGuid().ToString("N");
        public readonly int BetCents;
        public bool Done;
        public bool Failed;
        public string Error;
        public CharacterDef Prize;      // character won, or null
        public FishCreature Target;     // the character this shot was fired at (target-based catch), or null
        public string TargetId;         // its character id, sent to the server
        public bool Targeted;           // true when the server rolled this shot against Target's character
        public long WinCents;           // total win from the server
        public int Awaken = 1;
        public long BalanceCents;       // server balance after this shot
        public bool DailyCapReached;
        public long JackpotCents;       // jackpot pots won by this shot (already inside the balance)
        public string JackpotTier;      // the biggest pot won, e.g. "grand"

        public ShotTicket(int betCents) { BetCents = betCents; }

        public void Apply(CashWorldServer.ShotResult r)
        {
            Done = true;
            if (r == null || !string.IsNullOrEmpty(r.error))
            {
                Failed = true;
                Error = r != null ? r.error : "No response.";
                if (Error != null && Error.Contains("Not enough points")) PurchasePanel.OutOfFunds();   // can't afford the bet: offer to add money
                return;
            }
            Prize = string.IsNullOrEmpty(r.prizeId) ? null : GalaxyRaidPaytable.Get(r.prizeId);
            Targeted = !string.IsNullOrEmpty(TargetId) && r.targetId == TargetId;
            WinCents = (long)System.Math.Round(r.points * 100.0);
            Awaken = Mathf.Max(1, (int)r.awaken);
            BalanceCents = (long)System.Math.Round(r.balance * 100.0);
            DailyCapReached = r.playerDailyCap > 0 && r.playerWonToday >= r.playerDailyCap;
            if (r.jackpots != null)
            {
                double top = 0;
                foreach (var j in r.jackpots)
                {
                    if (j == null || j.amount <= 0) continue;
                    JackpotCents += (long)System.Math.Round(j.amount * 100.0);
                    if (j.amount > top) { top = j.amount; JackpotTier = j.tier; }
                }
            }
        }
    }
}
