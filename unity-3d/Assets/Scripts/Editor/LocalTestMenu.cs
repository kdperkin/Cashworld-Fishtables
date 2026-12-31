using UnityEditor;
using UnityEngine;
using FishShooter.Gameplay;

namespace FishShooter.EditorTools
{
    /// <summary>Editor-only menu for local testing. Does nothing in a built game.</summary>
    public static class LocalTestMenu
    {
        [MenuItem("CashWorld/Reset Local Test Totals")]
        private static void ResetTotals()
        {
            PayoutLimits.ResetLocalTestState();
            Debug.Log("CashWorld: local test totals cleared (PlayerPrefs payout totals).");
        }

        // Visual tests in Play mode only. They show effects; they never pay or touch a balance.
        [MenuItem("CashWorld/Test/Treasure Bonus")]
        private static void TestBonus()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            TreasureBonus.Begin(GalaxyFx.ViewportToLane(0.5f, 0.55f), 125000, 1000);   // shows 1,250 points, x125
        }

        [MenuItem("CashWorld/Test/Spawn Poseidon")]
        private static void TestPoseidon()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            Debug.Log(FishSpawner.Instance != null && FishSpawner.Instance.SpawnById("EmperorStarCrab") ? "[Test] Poseidon spawned." : "[Test] Poseidon not in the spawn list.");
        }

        [MenuItem("CashWorld/Test/Gold Flash")]
        private static void TestFlash()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            ArcadeFx.GoldScreenFlash(1f);
        }

        [MenuItem("CashWorld/Test/Jackpot Page")]
        private static void TestJackpot()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            JackpotPopup.Show("GRAND JACKPOT", 125000);   // shows $1,250.00; a picture only, nothing is paid
        }

        [MenuItem("CashWorld/Test/Film Jackpot Scenes")]
        private static void FilmJackpots()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            PreviewKeys.Film();
        }

        [MenuItem("CashWorld/Test/Purchase Panel")]
        private static void TestPurchase()
        {
            if (!Application.isPlaying) { Debug.Log("Press Play first."); return; }
            PurchasePanel.TestOpen();
        }
    
        [MenuItem("CashWorld/Test/Multiplayer Bots")]
        private static void MultiplayerBots()
        {
            if (!Application.isPlaying) { Debug.Log("[Test] Press Play first."); return; }
            var t = FishShooter.Gameplay.MultiplayerTable.Instance;
            if (t == null) { Debug.Log("[Test] Multiplayer is off in this build (GalaxyRaidFeatures.Multiplayer)."); return; }
            t.StartBots();
            Debug.Log("[Test] Multiplayer bots seated.");
        }
}
}
