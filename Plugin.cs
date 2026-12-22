// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using EchoWeaverAP.Randomizer;
using HarmonyLib;
using UnityEngine;
using UnityEngine.CrashReportHandler;

namespace EchoWeaverAP;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInProcess("Echo Weaver.exe")]
public class Plugin : BaseUnityPlugin
{
    internal static readonly Version V1_1 = new(1, 1);

    internal static new ManualLogSource? Logger;
    internal static Version? Version;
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

        if (Version.TryParse(Application.version, out Version v))
        {
            Version = v;
        }
        Randomizer =
#if PLANDOMIZER
            new Plandomizer();
#else
            new ArchipelagoRandomizer();
#endif

        ApplyHarmonyPatches();
        RunHarmonyStart();
    }

    private void OnDestroy()
    {
        RunHarmonyOnDestroy();
    }

    private void ApplyHarmonyPatches()
    {
        Logger?.LogInfo("Applying Harmony patches...");
        Harmony harmony = new(MyPluginInfo.PLUGIN_GUID);
        harmony.PatchAll();
        Logger?.LogInfo("Harmony patches applied.");
    }

    private static void RunHarmonyStart()
    {
        foreach (Type t in Assembly.GetExecutingAssembly().GetTypes().Where(t => t.IsClass && t.Namespace == "EchoWeaverAP.Patches"))
        {
            t.GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }
    }

    private static void RunHarmonyOnDestroy()
    {
        foreach (Type t in Assembly.GetExecutingAssembly().GetTypes().Where(t => t.IsClass && t.Namespace == "EchoWeaverAP.Patches"))
        {
            t.GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }
    }
}
