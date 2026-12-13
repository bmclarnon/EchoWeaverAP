// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using geode;
using HarmonyLib;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to enable Death Link.
/// </summary>
public class DeathLinkPatcher
{
    /// <summary>
    /// Kills the player when a DeathLink event is received.
    /// </summary>
    // Patching Awake ensures callbacks are registered after initialization is complete.
    [HarmonyPatch(typeof(PlayerController))]
    [HarmonyPatch("Awake")]
    public static class PlayerController_Awake_Patch
    {
        static void Postfix()
        {
            Plugin.Randomizer?.OnDeathLinkReceived += OnDeathLinkReceived;
        }

        private static void OnDeathLinkReceived()
        {
            ThreadingHelper.Instance.StartCoroutine(KillPlayer());
        }

        private static IEnumerator KillPlayer()
        {
            // Wait until the game is in a state to kill the player.
            while (OverlayManager.AnyOverlayOpen ||
                GameplayInputManager.Instance?.IsLocked == true ||
                GameManager.Player?.InWarpSequence == true ||
                GameManager.InstantZoneTransitionLock?.Locked == true)
            {
                // If the loop is restarted at any point, the player has effectively already died
                // and the event can be ignored.
                if (!GameManager.LoopHasStarted) yield break;

                yield return null;
            }
            GameManager.Player?.InstantKill(null, DamageType.ManualReset);
        }
    }

    /// <summary>
    /// Sends a DeathLink event on player death.
    /// </summary>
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
                new CodeMatch(i => i.opcode == OpCodes.Ldfld || i.opcode == OpCodes.Ldflda, name: "ldfld"),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(DamageInfo), nameof(DamageInfo.DamageType))))
                .ThrowIfInvalid("Failed to find _info.DamageType");
            var ldfld = codeMatcher.NamedMatch("ldfld");

            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.IncrementDeathCount))))
            .ThrowIfInvalid("Failed to find PlayerData.IncrementDeathCount()")
            .Advance(1)
            .InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, ldfld.operand),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlayerController_waitForTakeHit_Patch), nameof(OnPlayerDeath))));
            return codeMatcher.Instructions();
        }

        private static void OnPlayerDeath(DamageInfo damageInfo)
        {
            if (Plugin.Randomizer == null) return;

            var info = damageInfo;  // Suppress incorrect Harmony003 warning.
            string? cause;
            switch (info.DamageType)
            {
                case DamageType.LoopEnd:
                case DamageType.ManualReset:
                    // These death types should not send a DeathLink.
                    return;

                case DamageType.Fire:
                    cause = "{Player} was burned alive.";
                    break;

                case DamageType.Poison:
                    cause = "{Player} succumbed to poison.";
                    break;

                case DamageType.Suffocation:
                    cause = "{Player} suffocated.";
                    break;

                case DamageType.InstantKill:
                    if (HasSource(info, "crushbox"))
                    {
                        cause = "{Player} was crushed.";
                    }
                    else if (HasSource(info, "Rizki"))
                    {
                        cause = "{Player} was caught by Verrik.";
                    }
                    else
                    {
                        if (info.Src != null)
                        {
                            Plugin.Logger!.LogDebug($"Saw InstantKill death without a custom description; Src={info.Src}");
                        }
                        cause = "{Player} took overwhelming damage.";
                    }
                    break;

                case DamageType.Explosive:
                    cause = "{Player} was blown up.";
                    break;

                case DamageType.Spikes:
                    cause = "{Player} was impaled on spikes.";
                    break;

                case DamageType.SteamVent:
                    cause = "{Player} was melted by a steam vent.";
                    break;

                case DamageType.Water:
                    cause = "{Player} drowned.";
                    break;

                case DamageType.HomingDrillBeetle:
                    cause = "{Player} was bored by a homing drill beetle.";
                    break;

                case DamageType.Electric:
                    cause = "{Player} was electrocuted.";
                    break;

                case DamageType.Bramble:
                    cause = "{Player} was shredded by brambles.";
                    break;

                case DamageType.Pit:
                    cause = "{Player} fell in a pit.";
                    break;

                case DamageType.SpinningGear:  // Some gears use DamageType.Normal.
                default:
                    if (info.DamageType == DamageType.SpinningGear || HasSource(info, "Gear"))
                    {
                        cause = "{Player} was shredded by a gear.";
                    }
                    else if (HasSource(info, "Grunt Flyer"))
                    {
                        cause = "{Player} was killed by a giant fly.";
                    }
                    else if (HasSource(info, "Grunt Enemy"))
                    {
                        cause = "{Player} was killed by a cute crab.";
                    }
                    else if (HasSource(info, "Remnant"))
                    {
                        cause = "{Player} was mauled by a Remnant.";
                    }
                    else if (HasSource(info, "Puke Ball"))
                    {
                        cause = "{Player} was killed by Remnant vomit.";
                    }
                    else if (HasSource(info, "Cultist"))
                    {
                        cause = "{Player} was killed by a cultist.";
                    }
                    else if (HasSource(info, "charge glow"))
                    {
                        cause = "{Player} was melted by an acid spitter.";
                    }
                    else
                    {
                        if (info.Src != null)
                        {
                            Plugin.Logger!.LogDebug($"Saw {info.DamageType} death without a custom description; Src={info.Src}");
                        }
                        cause = null;
                    }
                    break;
            }
            Plugin.Randomizer.SendDeathLink(cause);
        }

        private static bool HasSource(DamageInfo damageInfo, string substr)
        {
            var info = damageInfo;  // Suppress incorrect Harmony003 warning.
            return info.Src?.name.Contains(substr, StringComparison.OrdinalIgnoreCase) == true ||
                // Also check the parent in case the source is something generic like "hitbox".
                info.Src?.transform.parent?.name.Contains(substr, StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
