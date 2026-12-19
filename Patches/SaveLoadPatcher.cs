// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using geode;
using HarmonyLib;
using UnityEngine;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to enable a separate save file for the mod.
/// </summary>
public class SaveLoadPatcher
{
    private static string ConvertSaveFileName(string filename)
    {
        return Plugin.Randomizer != null ? $"ap-{filename}" : filename;
    }

    /// <summary>
    /// Modifies the filename used for player data (post 1.1).
    /// </summary>
    [HarmonyPatch(typeof(SaveLoadManager))]
    [HarmonyPatch("playerDataFileForSlot")]
    public static class SaveLoadManager_playerDataFileForSlot_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version version) && version >= new Version(1, 1);
        }

        static void Postfix(ref string __result)
        {
            __result = ConvertSaveFileName(__result);
        }
    }

    /// <summary>
    /// Replaces the filename when loading player data (pre 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class SaveLoadManager_LoadPlayerData_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version version) && version < new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadPlayerData))
                .MakeGenericMethod(typeof(PlayerData));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Ldstr),
                new CodeMatch(i => i.opcode == OpCodes.Ldc_I4_0 || i.opcode == OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(SaveLoadManager), "readFromFile", generics: [typeof(PlayerData)])))
            .ThrowIfInvalid("Failed to find readFromFile(...)")
            .Advance(1)
            .InsertAndAdvance(CodeInstruction.Call(typeof(SaveLoadPatcher), nameof(ConvertSaveFileName)));
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Replaces the filename when saving player data (pre 1.1).
    /// </summary>
    [HarmonyPatch]
    public static class SaveLoadManager_SavePlayerData_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version version) && version < new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.SavePlayerData))
                .MakeGenericMethod(typeof(PlayerData));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Ldstr),
                new CodeMatch(i => i.opcode == OpCodes.Ldc_I4_0 || i.opcode == OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(SaveLoadManager), "writeToFile", generics: [typeof(PlayerData)])))
            .ThrowIfInvalid("Failed to find writeToFile(...)")
            .Advance(1)
            .InsertAndAdvance(CodeInstruction.Call(typeof(SaveLoadPatcher), nameof(ConvertSaveFileName)));
            return codeMatcher.Instructions();
        }
    }
}
