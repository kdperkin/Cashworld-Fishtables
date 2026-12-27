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
    }
}
