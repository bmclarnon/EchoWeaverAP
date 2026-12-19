// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using EchoWeaverAP.Randomizer;
using HarmonyLib;
using UnityEngine;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to reset Archipelago data when save data is reset.
/// </summary>
public class ResetDataPatcher
{
    /// <summary>
    /// Resets the Randomizer when save slot 0 is deleted. (post 1.1)
    /// </summary>
    [HarmonyPatch(typeof(geode.SaveLoadManager))]
    [HarmonyPatch(nameof(geode.SaveLoadManager.DeleteSlot))]
    public static class SaveLoadManager_DeleteSlot_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version version) && version >= new Version(1, 1);
        }

        static void Postfix(int _slot)
        {
            if (_slot == 0)
            {
                Plugin.Randomizer?.Reset();
            }
        }
    }

    /// <summary>
    /// Resets the Randomizer when player is reset. (pre 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class SettingsOverlay_moveToSubLevel_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version version) && version < new Version(1, 1);
        }

        static IEnumerable<MethodBase> TargetMethods()
        {
            return typeof(SettingsOverlay)
                .GetNestedTypes(AccessTools.all)
                .Where(t => t.Name.Contains("<>c"))
                .SelectMany(t => t.GetMethods(AccessTools.all))
                .Where(m => m.Name.StartsWith("<moveToSubLevel>b__"));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(true,
                new CodeMatch(OpCodes.Newobj, AccessTools.Constructor(typeof(PlayerData))),
                new CodeMatch(OpCodes.Call, AccessTools.PropertySetter(typeof(PlayerData), nameof(PlayerData.Instance))));
            if (codeMatcher.IsValid)
            {
                Label skip = generator.DefineLabel();
                Label end = generator.DefineLabel();
                codeMatcher.Advance(1)
                    .InsertAndAdvance(
                        new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(Plugin), nameof(Plugin.Randomizer))),
                        new CodeInstruction(OpCodes.Dup),
                        new CodeInstruction(OpCodes.Brfalse, skip),
                        new CodeInstruction(OpCodes.Callvirt, AccessTools.Method(typeof(IRandomizer), nameof(IRandomizer.Reset))),
                        new CodeInstruction(OpCodes.Br, end),
                        new CodeInstruction(OpCodes.Pop).WithLabels([skip]))
                    .AddLabels([end]);
            }
            return codeMatcher.Instructions();
        }
    }
}
