// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections;
using System.Collections.Generic;
using EchoWeaverAP.Randomizer;
using HarmonyLib;
using UnityEngine;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to randomize warp book and glaive pipe shortcuts.
/// </summary>
public class ShortcutPatcher
{
    private const string EntranceField = "Entrance";
    private const string ExitField = "Exit";

    private static readonly Type s_glaivePipeLinkType =
        AccessTools.Inner(typeof(GlaivePipe), "GlaivePipeLink");
    private static readonly AccessTools.FieldRef<GlaivePipe, SubZone> s_shortcutLocationRef =
        AccessTools.FieldRefAccess<GlaivePipe, SubZone>("shortcutLocation");
    private static readonly AccessTools.FieldRef<GlaivePipe, List<GlaivePipeOpening>> s_openingsRef =
        AccessTools.FieldRefAccess<GlaivePipe, List<GlaivePipeOpening>>("openings");
    private static readonly AccessTools.FieldRef<GlaivePipe, IList> s_linksRef =
        AccessTools.FieldRefAccess<GlaivePipe, IList>("links");
    private static readonly AccessTools.FieldRef<GlaivePipeOpening, GlaivePipe> s_glaivePipeRef =
        AccessTools.FieldRefAccess<GlaivePipeOpening, GlaivePipe>("glaivePipe");

    private static void Start()
    {
        if (Plugin.Randomizer == null) return;

        GameManager.OnAfterInitialized += new Action(OnAfterInitialized);
    }

    private static void OnDestroy()
    {
        GameManager.OnAfterInitialized -= new Action(OnAfterInitialized);
    }

    /// <summary>
    /// Updates GlaivePipe connections.
    /// </summary>
    private static void OnAfterInitialized()
    {
        WarpPipe[] pipes = Plugin.Randomizer!.WarpPipes;
        if (pipes.Length == 0) return;
        if (pipes.Length != 6)
        {
            Plugin.Logger!.LogError($"Unsupported number of warp pipes ({pipes.Length})");
            return;
        }

        // Find the existing GlaivePipe shortcuts.
        var entranceField = AccessTools.Field(s_glaivePipeLinkType, EntranceField);
        var exitField = AccessTools.Field(s_glaivePipeLinkType, ExitField);
        Dictionary<WarpPipe, GlaivePipeOpening> glaivePipeOpenings = [];
        GlaivePipe? accessElevatorPipe = null;
        GlaivePipe? lakePipe = null;
        GlaivePipe? spillwaysPipe = null;
        foreach (var pipe in UnityEngine.Object.FindObjectsByType<GlaivePipe>(FindObjectsSortMode.None))
        {
            var links = s_linksRef(pipe);
            if (links.Count != 1) continue;
            switch (s_shortcutLocationRef(pipe))
            {
                case SubZone.SpillwaysElevator:
                    accessElevatorPipe = pipe;
                    glaivePipeOpenings[WarpPipe.AccessElevator] = (GlaivePipeOpening)entranceField.GetValue(links[0]);
                    glaivePipeOpenings[WarpPipe.SpillwaysAccess2] = (GlaivePipeOpening)exitField.GetValue(links[0]);
                    break;
                case SubZone.Lake:
                    lakePipe = pipe;
                    glaivePipeOpenings[WarpPipe.Lake] = (GlaivePipeOpening)entranceField.GetValue(links[0]);
                    glaivePipeOpenings[WarpPipe.Start] = (GlaivePipeOpening)exitField.GetValue(links[0]);
                    break;
                case SubZone.Spillways:
                    spillwaysPipe = pipe;
                    glaivePipeOpenings[WarpPipe.Spillways1] = (GlaivePipeOpening)entranceField.GetValue(links[0]);
                    glaivePipeOpenings[WarpPipe.SpillwaysAccess3] = (GlaivePipeOpening)exitField.GetValue(links[0]);
                    break;
            }
        }
        if (accessElevatorPipe == null || lakePipe == null || spillwaysPipe == null)
        {
            Plugin.Logger!.LogError("Failed to find all GlaivePipes; the seed may not be completable.");
            return;
        }

        // Update the GlaivePipe objects.
        var link = Activator.CreateInstance(s_glaivePipeLinkType);
        int index = 0;
        foreach (var pipe in (ReadOnlySpan<GlaivePipe>)[accessElevatorPipe, lakePipe, spillwaysPipe])
        {
            GlaivePipeOpening entrance = glaivePipeOpenings[pipes[index++]];
            GlaivePipeOpening exit = glaivePipeOpenings[pipes[index++]];
            s_glaivePipeRef(entrance) = pipe;
            s_glaivePipeRef(exit) = pipe;
            entranceField.SetValue(link, entrance);
            exitField.SetValue(link, exit);
            s_linksRef(pipe)[0] = link;
            s_openingsRef(pipe) = [entrance, exit];
        }
    }

    /// <summary>
    /// Modifies the destination of warp books.
    /// </summary>
    [HarmonyPatch(typeof(TomeTrapWarper))]
    [HarmonyPatch(nameof(TomeTrapWarper.WarpPC))]
    public static class TomeTrapWarper_WarpPC_Patch
    {
        static void Prefix(TomeTrapWarper __instance, ref Vector2? _warpPosOverride)
        {
            if (_warpPosOverride == null &&
                TryGetWarpBook(__instance, out WarpBook wb) &&
                Plugin.Randomizer?.TryGetWarpDestination(wb, out WarpDestination wd) == true)
            {
                _warpPosOverride = GetCoordinates(wd);
            }
        }

        private static bool TryGetWarpBook(TomeTrapWarper w, out WarpBook warpBook)
        {
            Transform t;
            for (t = w.transform; t.parent != null; t = t.parent) ;
            switch (t.name)
            {
                case "Starting Room(Clone)":
                    warpBook = WarpBook.Start;
                    return true;
                case "Start West - Glaive Access(Clone)":
                    warpBook = WarpBook.SpillwaysAccess;
                    return true;
                case "Main Floor (Deck 2)(Clone)":
                    warpBook = WarpBook.CathedralBack;
                    return true;
                case "Prison Block - Cell 1(Clone)":
                    warpBook = WarpBook.PrisonCell1;
                    return true;
                case "Beacon Branch 1 Part2(Clone)":
                    warpBook = WarpBook.Windmill101;
                    return true;
                case "Sky Debris Field(Clone)":
                    warpBook = WarpBook.Windmill102;
                    return true;
                case "Tree Hopping Lower Area 3(Clone)":
                    warpBook = WarpBook.Windmill103;
                    return true;
                case "Sky Tippy Top(Clone)":
                    warpBook = WarpBook.InitiationSite;
                    return true;
                case "Marrow Access(Clone)":
                    warpBook = WarpBook.ForgottenAnnex;
                    return true;
                default:
                    Plugin.Logger!.LogDebug($"Unsupported warp book: {t.name}");
                    warpBook = default;
                    return false;
            }
        }

        private static Vector2 GetCoordinates(WarpDestination wd)
        {
            return wd switch
            {
                WarpDestination.Start => new Vector2(-53.48f, -160.60f),
                WarpDestination.CathedralBack => new Vector2(1548.46f, 118.46f),
                WarpDestination.CathedralUpper => new Vector2(1162.81f, 205.38f),
                WarpDestination.PrisonCell3 => new Vector2(1564.04f, -162.94f),
                WarpDestination.SkyLab => new Vector2(16.68f, 380.27f),
                WarpDestination.ForgottenAnnex => new Vector2(1033.31f, -326.51f),
                _ => new Vector2(-6.61f, -185.12f),  // Start
            };
        }
    }

    /// <summary>
    /// Updates shortcut reminder trails for glaive pipes to reflect randomization.
    /// </summary>
    [HarmonyPatch(typeof(ShortcutReminderTrail))]
    [HarmonyPatch("Awake")]
    public static class ShortcutReminderTrail_Awake_Patch
    {
        private static readonly AccessTools.FieldRef<ShortcutReminderTrail, string> s_saveVariableRef =
            AccessTools.FieldRefAccess<ShortcutReminderTrail, string>("saveVariable");

        static void Postfix(ShortcutReminderTrail __instance)
        {
            WarpPipe[]? openings = Plugin.Randomizer?.WarpPipes;
            if (openings == null || openings.Length != 6) return;

            // Each GlaivePipe still sets the same save variable, even if it has completely different entrances and
            // exits. We need update the ShortcutReminderTrail's save variable to reflect which GlaivePipe now owns the
            // intended opening.
            int index = s_saveVariableRef(__instance) switch
            {
                SaveVariableKeys.OverallProgress.StartToUpperSpillwaysShortcutRevealed => Array.IndexOf(openings, WarpPipe.SpillwaysAccess2),
                SaveVariableKeys.OverallProgress.StartToLakeShortcutRevealed => Array.IndexOf(openings, WarpPipe.Start),
                SaveVariableKeys.OverallProgress.StartToLowerSpillwaysShortcutRevealed => Array.IndexOf(openings, WarpPipe.SpillwaysAccess3),
                _ => -1,
            };
            if (index >= 0)
            {
                // Index ranges are determined by the GlaivePipe ordering in GameManager_Awake_Patch.OnAfterInitialize.
                if (index < 2)
                {
                    s_saveVariableRef(__instance) = SaveVariableKeys.OverallProgress.StartToUpperSpillwaysShortcutRevealed;
                }
                else if (index < 4)
                {
                    s_saveVariableRef(__instance) = SaveVariableKeys.OverallProgress.StartToLakeShortcutRevealed;
                }
                else
                {
                    s_saveVariableRef(__instance) = SaveVariableKeys.OverallProgress.StartToLowerSpillwaysShortcutRevealed;
                }
            }
        }
    }
}
