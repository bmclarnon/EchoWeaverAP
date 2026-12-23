// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using HarmonyLib;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to streamline some Intermind interactions.
/// </summary>
public class IntermindPatcher
{
    /// <summary>
    /// Disables introductory and tutorial conversation with Intermind.
    /// </summary>
    [HarmonyPatch(typeof(GameManager))]
    [HarmonyPatch(nameof(GameManager.GiveStartingAbilities))]
    public static class GameManager_GiveStartingAbilities_Patch
    {
        private static readonly string[] s_toDisable = [
            // Intermind intro.
            "/Tutorial - Fire Hallway/Final Gauntlet/stuff to turn off for game ending/Intermind Narrator Dialogue Trigger (3)/bea0e9b9",
            // Heal tutorial.
            "/Tutorial - NW Slide+Jump/Triggers/Intermind Narrator Dialogue Trigger (1)/c6ab7d09",
            // Churn tutorial.
            "hasChurnedOnceEver",
            // Shortcut reminder.
            "/Starting Room/Triggers/shortcut reminder (1)/Intermind Narrator Dialogue Trigger/e9700511",
            // Spillways pit.
            "/Spillways Central Pit/Triggers/Intermind Narrator Dialogue Trigger/224c7946",
            // Lake nudge.
            "hasSeenIntermindReservoirNudge",
        ];

        static void Postfix()
        {
            if (Plugin.Randomizer is not null && PlayerData.LoopCount == 1)
            {
                foreach (string saveId in s_toDisable)
                {
                    PlayerData.Instance?.VariableSaveData.SetBool(saveId, true);
                }
            }
        }
    }
}
