// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using BepInEx;
using BepInEx.Logging;
using EchoWeaverAP.Randomizer;
using HarmonyLib;
using UnityEngine.CrashReportHandler;

namespace EchoWeaverAP;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInProcess("Echo Weaver.exe")]
public class Plugin : BaseUnityPlugin
{
    internal static new ManualLogSource? Logger;
    internal static IRandomizer? Randomizer { get; private set; }

    private void Awake()
    {
        Logger = base.Logger;
        Logger.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
    }

    private void Start()
    {
        CrashReportHandler.enableCaptureExceptions = false;
        CrashReportHandler.logBufferSize = 0;
        Logger?.LogInfo("Unity Cloud Diagnostics exception capture disabled");

        Randomizer =
#if PLANDOMIZER
            new Plandomizer();
#else
            new ArchipelagoRandomizer();
#endif

        ApplyHarmonyPatches();
    }

    private void ApplyHarmonyPatches()
    {
        Logger?.LogInfo("Applying Harmony patches...");
        Harmony harmony = new(MyPluginInfo.PLUGIN_GUID);
        harmony.PatchAll();
        Logger?.LogInfo("Harmony patches applied.");
    }
}
