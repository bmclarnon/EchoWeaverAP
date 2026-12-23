// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to randomize Z's shop.
/// </summary>
public class ZaramondusPatcher
{
    internal static readonly Dictionary<KeyItem, long> LocationIdsByMap = new() {
        {KeyItem.MapOfTunnels, 0x500},
        {KeyItem.SecretsMapOfTunnels, 0x501},
        {KeyItem.MapOfSurface, 0x502},
        {KeyItem.SecretsMapOfSurface, 0x503},
        {KeyItem.MapOfLake, 0x504},
        {KeyItem.SecretsMapOfLake, 0x505},
        {KeyItem.MapOfUpperChurch, 0x506},
        {KeyItem.SecretsMapOfUpperChurch, 0x507},
        {KeyItem.MapOfLowerChurch, 0x508},
        {KeyItem.SecretsMapOfLowerChurch, 0x509},
        {KeyItem.MapOfSky, 0x50a},
        {KeyItem.SecretsMapOfSky, 0x50b},
        {KeyItem.MapOfSpillways, 0x50c},
        {KeyItem.SecretsMapOfSpillways, 0x50d},
    };

    /// <summary>
    /// Disables introductory conversation with Zaramondus.
    /// </summary>
    [HarmonyPatch(typeof(GameManager))]
    [HarmonyPatch(nameof(GameManager.GiveStartingAbilities))]
    public static class GameManager_GiveStartingAbilities_Patch
    {
        static void Postfix()
        {
            if (Plugin.Randomizer != null && PlayerData.LoopCount == 1)
            {
                // Disable some slow dialogue interactions.
                PlayerData.Instance?.VariableSaveData.SetBool("hasMetZaramondus", true);
                PlayerData.Instance?.VariableSaveData.SetBool("intermindIsSadAboutZ", true);
            }
        }
    }

    /// <summary>
    /// Updates GameManager.Buy*Map to call wrapper methods.
    /// </summary>
    [HarmonyPatch]
    public static class GameManager_BuyMap_Patch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.BuyAreaMap));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.BuySecretsMap));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.HasItem))))
                .ThrowIfInvalid("Failed to find PlayerData.HasItem")
                .SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(ZaramondusPatcher), nameof(HasItem)));
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.AddItemToPlayerOnce))))
                .ThrowIfInvalid("Failed to find PlayerData.AddItemToPlayerOnce")
                .SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(ZaramondusPatcher), nameof(AddItemToPlayer)));
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Updates GameManager.Show*MapPopup to call wrapper methods.
    /// </summary>
    [HarmonyPatch]
    public static class GameManager_ShowMapPopup_Patch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.ShowAreaMapPopup));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.ShowSecretsMapPopup));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(Collectable), nameof(Collectable.OpenPopupOverlay), [typeof(KeyItem), typeof(bool)])))
                .ThrowIfInvalid("Failed to find Collectable.OpenPopupOverlay")
                .Repeat(matcher => matcher.SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(ZaramondusPatcher), nameof(OpenPopupOverlay))));
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Updates CheckHasAreaMap to call wrapper methods.
    /// </summary>
    [HarmonyPatch(typeof(CheckHasAreaMap))]
    [HarmonyPatch("OnCheck")]
    public static class CheckHasAreaMap_OnCheck_Patch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.HasItem))))
                .Repeat(matcher => matcher.SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(ZaramondusPatcher), nameof(HasItem))));
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Ensures Z's shop remains accessible even if all maps are collected. This prevents Z's final dialogue, but that isn't
    /// necessary to get the Spindle.
    /// </summary>
    [HarmonyPatch(typeof(PlayerData))]
    [HarmonyPatch(nameof(PlayerData.HasAllMaps))]
    public static class PlayerData_HasAllMaps_Patch
    {
        static void Postfix(ref bool __result)
        {
            if (Plugin.Randomizer != null)
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Updates item names in Z's shop.
    /// </summary>
    [HarmonyPatch(typeof(GameCopy))]
    public static class GameCopy_Patch
    {
        [HarmonyPatch(nameof(GameCopy.GetDisplayCopy))]
        [HarmonyPostfix]
        static void GetDisplayCopyPostfix(string _id, ref string __result)
        {
            if (Plugin.Randomizer != null)
            {
                UpdateGameCopy(_id, ref __result);
            }
        }

        [HarmonyPatch(nameof(GameCopy.TryGetDisplayCopy))]
        [HarmonyPostfix]
        static void TryGetDisplayCopyPostfix(string _id, ref string _copy, bool __result)
        {
            if (__result && Plugin.Randomizer != null)
            {
                UpdateGameCopy(_id, ref _copy);
            }
        }

        private static void UpdateGameCopy(string id, ref string copy)
        {
            if (id == "ZARAMONDUS_MAP_2" || id == "ZARAMONDUS_MAP_3")
            {
                bool secrets = id[^1] == '3';
                if (LocationIdsByMap.TryGetValue(secrets ? GameManager.GetSecretsMapForCurrentLocation() : GameManager.GetMapForCurrentLocation(), out long locationId) &&
                    Plugin.Randomizer!.TryPeekLocation(locationId, out long itemId, out var importance, out string? name, out var desc) &&
                    CollectablePatcher.KeyItemsByItemId.TryGetValue(itemId, out KeyItem keyItem))
                {
                    if (keyItem == KeyItem.IntermindSeparation || name == null)
                    {
                        name = keyItem switch
                        {
                            KeyItem.MapOfTunnels => "Assembly Map",
                            KeyItem.MapOfSurface => "The Wash Map",
                            KeyItem.MapOfLake => "Lake Elymere Map",
                            KeyItem.MapOfUpperChurch => "Cathedral of the Loom Map",
                            KeyItem.MapOfLowerChurch => "Cathedral Depths Map",
                            KeyItem.MapOfSky => "The Drifting Quarry Map",
                            KeyItem.MapOfSpillways => "Spillways Map",
                            KeyItem.MapOfGreatLoom => "Provenance Map",
                            _ => GameCopy.GetDisplayCopyEnglish($"UI_{keyItem.ToString().ToUpper()}_NAME"),
                        };
                    }

                    int cost = secrets ? 5 : 1;
                    copy = $"Buy {name} ({cost}min)";
                }
            }
            else if (id == "ZARAMONDUS_REPEAT_3")
            {
                copy = "Got any items?";
            }
        }
    }

    private static bool HasItem(KeyItem keyItem)
    {
        if (Plugin.Randomizer == null) return PlayerData.HasItem(keyItem);
        return LocationIdsByMap.TryGetValue(keyItem, out long locationId) &&
            CollectablePatcher.LocationSaveIdsByLocationId.TryGetValue(locationId, out string saveId) &&
            PlayerData.Instance?.VariableSaveData.GetBool(saveId, false) == true;
    }

    private static bool AddItemToPlayer(KeyItem keyItem)
    {
        if (Plugin.Randomizer != null &&
            LocationIdsByMap.TryGetValue(keyItem, out long locationId) &&
            CollectablePatcher.LocationSaveIdsByLocationId.TryGetValue(locationId, out string saveId))
        {
            if (PlayerData.Instance?.VariableSaveData.GetBool(saveId, false) == true) return false;

            Plugin.Randomizer.MarkLocationChecked(locationId);
            PlayerData.Instance?.VariableSaveData.SetBool(saveId, true);
            if (Plugin.Randomizer.TryPeekLocation(locationId, out long itemId, out var importance, out var name, out var desc) == true &&
                CollectablePatcher.KeyItemsByItemId.TryGetValue(itemId, out KeyItem ki))
            {
                ki = CollectablePatcher.ConvertProgressiveItems(ki);
                if (ki == KeyItem.None) return false;
                return PlayerData.AddItemToPlayer(ki).success;
            }
        }
        return PlayerData.AddItemToPlayerOnce(keyItem);
    }

    private static void OpenPopupOverlay(KeyItem keyItem, bool firstTime)
    {
        if (Plugin.Randomizer != null &&
            LocationIdsByMap.TryGetValue(keyItem, out long locationId) &&
            Plugin.Randomizer.TryPeekLocation(locationId, out long itemId, out var importance, out string? name, out var desc) &&
            CollectablePatcher.KeyItemsByItemId.TryGetValue(itemId, out KeyItem ki))
        {
            keyItem = CollectablePatcher.ConvertProgressiveItems(ki);
            CollectablePatcher.CurrentItemDescriptionOverride = desc;
        }
        Collectable.OpenPopupOverlay(keyItem, firstTime);
        CollectablePatcher.CurrentItemDescriptionOverride = null;
    }
}
