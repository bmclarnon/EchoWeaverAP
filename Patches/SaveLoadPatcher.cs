// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using geode;
using HarmonyLib;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to enable a separate save file for the mod.
/// </summary>
public class SaveLoadPatcher
{
    private static string ConvertSaveFileName(string filename)
    {
        return $"ap-{filename}";
    }

    /// <summary>
    /// Replaces the filename when loading player data.
    /// </summary>
    [HarmonyPatch]
    public static class SaveLoadManager_LoadPlayerData_Patch
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadPlayerData))
                .MakeGenericMethod(typeof(PlayerData));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Ldstr, name: "filename"),
                new CodeMatch(i => i.opcode == OpCodes.Ldc_I4_0 || i.opcode == OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(SaveLoadManager), "readFromFile", generics: [typeof(PlayerData)])))
            .ThrowIfInvalid("Failed to find readFromFile(...)")
            .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldstr, ConvertSaveFileName((string)codeMatcher.NamedMatch("filename").operand)));
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Replaces the filename when saving player data.
    /// </summary>
    [HarmonyPatch]
    public static class SaveLoadManager_SavePlayerData_Patch
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.SavePlayerData))
                .MakeGenericMethod(typeof(PlayerData));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Ldstr, name: "filename"),
                new CodeMatch(i => i.opcode == OpCodes.Ldc_I4_0 || i.opcode == OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(SaveLoadManager), "writeToFile", generics: [typeof(PlayerData)])))
            .ThrowIfInvalid("Failed to find writeToFile(...)")
            .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldstr, ConvertSaveFileName((string)codeMatcher.NamedMatch("filename").operand)));
            return codeMatcher.Instructions();
        }
    }
}
