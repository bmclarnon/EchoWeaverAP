// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to augment the credits.
/// </summary>
public class CreditsPatcher
{
    internal const string ElapsedTimeKey = $"/{MyPluginInfo.PLUGIN_NAME}/Stats/ElapsedTime";
    private const string EndingLocationsChecked = $"/{MyPluginInfo.PLUGIN_NAME}/Stats/EndingLocationsChecked";

    private static float s_loopStartTime = 0;

    private static readonly HashSet<KeyItem> s_trackedKeyItems = [
        KeyItem.GlaiveRecall,
        KeyItem.RecallImpulse,
        KeyItem.GlaiveWarp,
        KeyItem.LinkingRoom,
        KeyItem.WeaverOverclock,
        KeyItem.GlaiveInfusion,
        KeyItem.MendTime,
        KeyItem.DoubleJump,
        KeyItem.Reach,
        KeyItem.Grapple,
        KeyItem.InPlaceRecall,
        KeyItem.MazeLang,
    ];

    internal static float ElapsedTime => s_loopStartTime + (ScheduleManager.Instance?.UnityTImeSinceLoopStarted ?? 0f);

    private static void Start()
    {
        if (Plugin.Randomizer == null) return;

        PlayerData.OnItemAdded += OnItemAdded;
        Plugin.Randomizer.OnGoalAchieved += OnGoalAchieved;
    }

    private static void OnDestroy()
    {
        PlayerData.OnItemAdded -= OnItemAdded;
        Plugin.Randomizer?.OnGoalAchieved -= OnGoalAchieved;
    }

    internal static void ResetTimer()
    {
        s_loopStartTime = 0;
    }

    // Stores the times at which key items were obtained.
    private static void OnItemAdded(KeyItem keyItem, int count)
    {
        if (s_trackedKeyItems.Contains(keyItem))
        {
            PlayerData.Instance?.VariableSaveData.SetString($"/{MyPluginInfo.PLUGIN_NAME}/Stats/{keyItem}", ElapsedTime.ToString("0.###", CultureInfo.InvariantCulture));
        }
    }

    // Stores the number of checked locations before all locations are unlocked.
    private static void OnGoalAchieved()
    {
        if (PlayerData.Instance?.VariableSaveData.HasKey(EndingLocationsChecked) == false)
        {
            PlayerData.Instance.VariableSaveData.SetInt(EndingLocationsChecked, Plugin.Randomizer!.CheckedLocations);
        }
    }

    /// <summary>
    /// When a loop ends, adds the elapsed time to s_loopStartTime.
    /// </summary>
    [HarmonyPatch(typeof(ScheduleManager))]
    [HarmonyPatch("OnDestroy")]
    public static class ScheduleManager_OnDestroy_Patch
    {
        static void Postfix(ScheduleManager __instance)
        {
            s_loopStartTime += __instance.UnityTImeSinceLoopStarted;
        }
    }

    /// <summary>
    /// Persists elapsed time in the PlayerData.
    /// </summary>
    [HarmonyPatch(typeof(PlayerData))]
    public static class PlayerData_Patch
    {
        [HarmonyPatch(nameof(PlayerData.OnBeforeSerialize))]
        [HarmonyPostfix]
        static void OnBeforeSerializePostfix(PlayerData __instance)
        {
            if (Plugin.Randomizer is not null && ElapsedTime > 0)
            {
                string serialized = ElapsedTime.ToString("0.###", CultureInfo.InvariantCulture);
                __instance.VariableSaveData.SetString(ElapsedTimeKey, serialized);
            }
        }

        [HarmonyPatch(nameof(PlayerData.OnAfterDeserialize))]
        [HarmonyPostfix]
        static void OnAfterDeserializePostfix(PlayerData __instance)
        {
            if (Plugin.Randomizer is not null)
            {
                string serialized = __instance.VariableSaveData.GetString(ElapsedTimeKey, "0");
                if (float.TryParse(serialized, NumberStyles.Float, CultureInfo.InvariantCulture, out float elapsed))
                {
                    s_loopStartTime = elapsed;
                }
                else
                {
                    Plugin.Logger!.LogWarning($"Failed to parse elapsed time: {serialized}");
                    s_loopStartTime = 0;
                }
            }
        }
    }

    /// <summary>
    /// Adds randomizer developers to the credits.
    /// </summary>
    [HarmonyPatch]
    public static class CreditsScene_Start_Patch
    {
        private const string RandomizerCreditsPrefix =
            "credits_h2\tCREDITS_RANDOMIZER\n" +
            "credits\tBrett McLarnon\n" +
            "credits\tTwonky\n" +
            "credits_h2\tCREDITS_TESTERS\n" +
            "credits\tKaiser\n";
        private const string RandomizerCreditsSuffix =
            "space\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\n" +
            "space\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\n" +
            "space\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\nspace\n" +
            "space\n";

        static MethodBase TargetMethod()
        {
            return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(CreditsScene), "Start"));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(true,
                new CodeMatch(i => i.IsLdloc()),
                new CodeMatch(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(TextAsset), nameof(TextAsset.text))))
                .ThrowIfInvalid("Failed to find textAsset.text")
                .Advance(1)
                .InsertAndAdvance(CodeInstruction.Call(typeof(CreditsScene_Start_Patch), nameof(UpdateCredits)));
            return codeMatcher.Instructions();
        }

        static string UpdateCredits(string credits)
        {
            if (Plugin.Randomizer is null) return credits;

            int insertPosition = credits.LastIndexOf("credits_h1\tTHE END");
            if (insertPosition == -1)
            {
                Plugin.Logger!.LogWarning("Failed to find end of credits");
                return credits;
            }

            if (!CreditsScene.FromGameEnd || Plugin.Version >= Plugin.V1_1)
            {
                return credits.Insert(insertPosition, RandomizerCreditsPrefix + RandomizerCreditsSuffix);
            }

            // Versions before 1.1 don't have a separate completion breakdown so we add the info here.
            string result;
            using (UnsafeGenericPool<StringBuilder>.Get(out StringBuilder sb))
            {
                sb.Clear();
                sb.Append(credits[..insertPosition]);
                sb.Append(RandomizerCreditsPrefix);
                sb.Append("space\nspace\nspace\nspace\nspace\n");

                int checkedLocations = PlayerData.Instance?.VariableSaveData.GetInt(EndingLocationsChecked, 0) ?? 0;
                sb.Append($"credits_h2\tCollection Rate       {checkedLocations} / {Plugin.Randomizer.TotalLocations}\n");
                sb.Append($"credits_h2\tTotal Time            {FormatTime(ElapsedTime, true)}\n");
                sb.Append($"credits_h2\tCycles                    {PlayerData.LoopCount.ToString(CultureInfo.InvariantCulture)}\n");
                sb.Append($"credits_h2\tDeaths                    {PlayerData.DeathCount.ToString(CultureInfo.InvariantCulture)}\n");
                sb.Append($"credits_h2\tJumps                  {PlayerData.JumpCount.ToString(CultureInfo.InvariantCulture)}\n");

                List<(KeyItem, float)> items = [];
                foreach (KeyItem keyItem in s_trackedKeyItems)
                {
                    string? serialized = PlayerData.Instance?.VariableSaveData.GetString($"/{MyPluginInfo.PLUGIN_NAME}/Stats/{keyItem}", string.Empty);
                    if (serialized?.Length > 0 && float.TryParse(serialized, NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
                    {
                        items.Add((keyItem, time));
                    }
                }
                items.Sort((a, b) => a.Item2.CompareTo(b.Item2));
                if (items.Count > 0)
                {
                    sb.Append("space\nspace\n");
                    foreach (var (item, time) in items)
                    {
                        string prefix = item switch
                        {
                            KeyItem.GlaiveRecall => "Glaive                                     \u2009\u200a",
                            KeyItem.RecallImpulse => "Rupture                                  \u2009",
                            KeyItem.GlaiveWarp => "Revelation of Folding                \u2009",
                            KeyItem.LinkingRoom => "Revelation of Nexus                  \u200a",
                            KeyItem.WeaverOverclock => "Revelation of Amplification         ",  // Reference width.
                            KeyItem.GlaiveInfusion => "Revelation of Twin Sight            \u2009",
                            KeyItem.MendTime => "Revelation of Unbinding             \u2009",
                            KeyItem.DoubleJump => "Double Jump                             \u2009",
                            KeyItem.Reach => "Wall Jump                                 \u2009",
                            KeyItem.Grapple => "Grapple                                   \u200a",
                            KeyItem.InPlaceRecall => "Glide                                       \u2009",
                            KeyItem.MazeLang => "The Path                                 \u2009",
                            _ => "Unknown                                  \u2009",
                        };
                        sb.Append($"credits\t{prefix}{FormatTime(time, true)}\n");
                    }
                }

                sb.Append(RandomizerCreditsSuffix);
                sb.Append(credits[insertPosition..]);
                result = sb.ToString();
                sb.Clear();
            }
            return result;
        }
    }

    /// <summary>
    /// Adds localized strings for the credits.
    /// </summary>
    [HarmonyPatch(typeof(GameCopy))]
    [HarmonyPatch("loadCopyForLanguage")]
    public static class GameCopy_loadCopyForLanguage_Patch
    {
        static void Postfix(Dictionary<string, (string copy, string speaker, string agent)> _mapping)
        {
            if (Plugin.Randomizer is null) return;

            _mapping["CREDITS_RANDOMIZER"] = ("Randomizer", string.Empty, string.Empty);
        }
    }

    /// <summary>
    /// Replaces the completion breakdown with randomizer-specific stats.
    /// </summary>
    [HarmonyPatch]
    public static class CompletionBreakdownUI_buildText_Patch
    {
        static bool Prepare()
        {
            return Plugin.Version >= Plugin.V1_1;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(CompletionBreakdownUI)), "buildText");
        }

        static bool Prefix(object __instance, ref string __result, ref float ___printedCharWidth, TextMeshProUGUI ___cursor)
        {
            if (Plugin.Randomizer is null) return true;

            var type = AccessTools.TypeByName(nameof(CompletionBreakdownUI));
            var appendLine = AccessTools.Method(type, "appendLine", [typeof(StringBuilder), typeof(int), typeof(string), typeof(string)]);
            var label = AccessTools.Method(type, "label", [typeof(string), typeof(string)]);

            var traverse = Traverse.Create(__instance);
            ___printedCharWidth = traverse.Method("characterWidth").GetValue<float>();
            int lineWidth = traverse.Method("lineWidthInCharacters", ___printedCharWidth).GetValue<int>();
            string charWidth = ___printedCharWidth.ToString("0.##", CultureInfo.InvariantCulture);
            ___cursor?.text = $"<mspace={charWidth}>█";

            int checkedLocations = PlayerData.Instance?.VariableSaveData.GetInt(EndingLocationsChecked, 0) ?? 0;
            using (UnsafeGenericPool<StringBuilder>.Get(out StringBuilder sb))
            {
                sb.Clear();
                sb.Append("<mspace=").Append(charWidth).Append('>');
                sb.Append("<color=#2CEBB5>");
                appendLine.Invoke(__instance, [
                    sb,
                    lineWidth,
                    label.Invoke(null, ["SYS_STATUS_COLLECTION_RATE", "Collection Rate"]),
                    $"{checkedLocations}/{Plugin.Randomizer.TotalLocations}"
                ]);
                sb.Append("</color>");
                appendLine.Invoke(__instance, [sb, lineWidth, label.Invoke(null, ["SYS_STATUS_TOTAL_TIME", "Total Time"]), FormatTime(ElapsedTime)]);
                appendLine.Invoke(__instance, [sb, lineWidth, label.Invoke(null, ["SYS_STATUS_LOOPS", "Cycles"]), PlayerData.LoopCount.ToString(CultureInfo.InvariantCulture)]);
                appendLine.Invoke(__instance, [sb, lineWidth, label.Invoke(null, ["SYS_STATUS_DEATH", "Deaths"]), PlayerData.DeathCount.ToString(CultureInfo.InvariantCulture)]);
                appendLine.Invoke(__instance, [sb, lineWidth, label.Invoke(null, ["SYS_STATUS_JUMPS", "Jumps"]), PlayerData.JumpCount.ToString(CultureInfo.InvariantCulture)]);

                List<(KeyItem, float)> items = [];
                foreach (KeyItem keyItem in s_trackedKeyItems)
                {
                    string? serialized = PlayerData.Instance?.VariableSaveData.GetString($"/{MyPluginInfo.PLUGIN_NAME}/Stats/{keyItem}", string.Empty);
                    if (serialized?.Length > 0 && float.TryParse(serialized, NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
                    {
                        items.Add((keyItem, time));
                    }
                }
                items.Sort((a, b) => a.Item2.CompareTo(b.Item2));
                if (items.Count > 0)
                {
                    sb.Append('\n');
                    foreach (var (item, time) in items)
                    {
                        appendLine.Invoke(__instance, [sb, lineWidth, label.Invoke(null, [$"UI_{item.ToString().ToUpperInvariant()}_NAME", "Unknown"]), FormatTime(time)]);
                    }
                }

                __result = sb.ToString();
                sb.Clear();
            }
            return false;
        }
    }

    private static string FormatTime(float time, bool pad = false)
    {
        var t = (int)time;
        t = Math.DivRem(t, 60, out int seconds);
        var hours = Math.DivRem(t, 60, out var minutes);
        return pad ? $"{hours,2}:{minutes:D2}:{seconds:D2}" : $"{hours}:{minutes:D2}:{seconds:D2}";
    }

    /// <summary>
    /// Updates completion percentage to be based on locations checked.
    /// </summary>
    [HarmonyPatch(typeof(PlayerData))]
    [HarmonyPatch(nameof(PlayerData.CalculateCompletionBreakdown))]
    public static class PlayerData_CalculateCompletionBreakdown_Patch
    {
        static bool Prepare()
        {
            return Plugin.Version >= Plugin.V1_1;
        }

        static void Postfix(ref object __result)
        {
            if (Plugin.Randomizer is null) return;

            var breakdown = (PlayerData.CompletionBreakdown)__result;
            breakdown.GrandTotal = 100f * Plugin.Randomizer.CheckedLocations / Math.Max(Plugin.Randomizer.TotalLocations, 1);
            __result = breakdown;
        }
    }
}
