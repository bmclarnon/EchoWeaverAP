// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to modify damage received.
/// </summary>
public class DamagePatcher
{
    [HarmonyPatch]
    public static class PlayerController_waitForTakeHit_Patch
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(PlayerController), "waitForTakeHit"));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(true,
                new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldflda),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(DamageInfo), nameof(DamageInfo.Damage))),
                new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(GameManager), nameof(GameManager.PlayerHasTouchedGlaiveOnce))),
                new CodeMatch(OpCodes.Brtrue),
                new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldflda),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(DamageInfo), nameof(DamageInfo.DamageType))),
                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Beq),
                new CodeMatch(OpCodes.Ldc_I4_2),
                new CodeMatch(OpCodes.Br),
                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Mul),
                new CodeMatch(i => i.IsStloc()))
                .ThrowIfInvalid("Failed to find dmg = _info.Damage * (...)")
                .InsertAndAdvance(CodeInstruction.Call(typeof(PlayerController_waitForTakeHit_Patch), nameof(AdjustDamage)));
            return codeMatcher.Instructions();
        }

        private static int AdjustDamage(int damage)
        {
            float multiplier = Plugin.Randomizer?.DamageMultiplier ?? 1f;
            if (multiplier == 1f || damage <= 0) return damage;
            return (int)Math.Clamp(damage * multiplier, 1, int.MaxValue);
        }
    }

    /// <summary>
    /// Disables damage boxes that only do damage when at full health (e.g. heal tutorial). These can be impossible to
    /// avoid and are therefore problematic for high damage multipliers.
    /// </summary>
    [HarmonyPatch(typeof(DeffoDamageBox))]
    [HarmonyPatch("onHit")]
    public static class DeffoDamageBox_onHit_Patch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(true,
                new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(GameManager), nameof(GameManager.Player))),
                new CodeMatch(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(PlayerController), nameof(PlayerController.Health))),
                new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(GameManager), nameof(GameManager.Player))),
                new CodeMatch(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(PlayerController), nameof(PlayerController.MaxHealth))),
                new CodeMatch(OpCodes.Bge))
                .ThrowIfInvalid("Failed to find Player.Health < Player.MaxHealth")
                .InsertAndAdvance(CodeInstruction.Call(typeof(DeffoDamageBox_onHit_Patch), nameof(ShouldDamage)))
                .SetOpcodeAndAdvance(OpCodes.Brtrue);
            return codeMatcher.Instructions();
        }

        private static bool ShouldDamage(int health, int maxHealth)
        {
            return Plugin.Randomizer is null && health >= maxHealth;
        }
    }
}
