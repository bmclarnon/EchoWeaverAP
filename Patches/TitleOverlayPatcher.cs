// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using EchoWeaverAP.Randomizer;
using geode;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to enable Randomized configuration on the title screen.
/// </summary>
public class TitleOverlayPatcher
{
    private static readonly AccessTools.FieldRef<OverlayManager> s_overlayManagerRef =
        AccessTools.StaticFieldRefAccess<OverlayManager>(AccessTools.Field(typeof(OverlayManager), "instance"));
    private static readonly AccessTools.FieldRef<OverlayManager, List<BaseOverlay>> s_activeOverlaysRef =
        AccessTools.FieldRefAccess<OverlayManager, List<BaseOverlay>>("activeOverlays");
    private static readonly AccessTools.FieldRef<TitleOverlay, RectTransform> s_buttonBackingRef =
        AccessTools.FieldRefAccess<TitleOverlay, RectTransform>("buttonBacking");

    private static void Start()
    {
        Plugin.Randomizer?.OnInitialized += ResetPlayColor;
    }

    private static void OnDestroy()
    {
        Plugin.Randomizer?.OnInitialized -= ResetPlayColor;
    }

    /// <summary>
    /// Restores the color of the "Play" option when the Randomizer is initialized.
    /// </summary>
    private static void ResetPlayColor()
    {
        OverlayManager overlayManager = s_overlayManagerRef();
        if (overlayManager != null)
        {
            foreach (BaseOverlay baseOverlay in s_activeOverlaysRef(overlayManager))
            {
                if (baseOverlay is TitleOverlay overlay)
                {
                    if (Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1))
                    {
                        ResetFileSelectPanelColor(overlay);
                    }
                    else
                    {
                        s_buttonBackingRef(overlay)?.GetComponent<CanvasRenderer>()?.SetColor(Color.white);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Restores the color of the FileSelectPanel. This is a separate function because it uses types that weren't defined until 1.1.
    /// </summary>
    private static void ResetFileSelectPanelColor(TitleOverlay overlay)
    {
        // Call SetHighlighted to refresh the color.
        var panel = Traverse.Create(overlay).Field("fileSelectPanel").GetValue<FileSelectPanel>();
        panel.GetSlot(0).SetHighlighted(panel.CurrentSlot == 0);
    }

    /// <summary>
    /// Hide slots after the first. (post 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class FileSelectPanel_RefreshSlots_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectPanel)), nameof(FileSelectPanel.RefreshSlots));
        }

        static void Postfix(object __instance, object[] ___slots)
        {
            if (Plugin.Randomizer == null) return;

            ((FileSelectPanel)__instance).SelectSlot(0);
            for (int i = 1; i < ___slots.Length; ++i)
            {
                ((FileSelectSlot)___slots[i]).transform.localScale = Vector3.zero;
            }
        }
    }

    /// <summary>
    /// Prevents other slots from being selected. (post 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class FileSelectPanel_slotIndexOf_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectPanel)), "slotIndexOf");
        }

        static void SlotIndexOfPostfix(ref int __result)
        {
            if (Plugin.Randomizer != null && __result > 0)
            {
                __result = 0;
            }
        }
    }

    /// <summary>
    /// Prevents selecting the slot until the Randomizer is initialized. (post 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class FileSelectPanel_onSlotClicked_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectPanel)), "onSlotClicked");
        }

        static bool Prefix()
        {
            return Plugin.Randomizer == null || Plugin.Randomizer.Initialized;
        }
    }

    /// <summary>
    /// Greys out the "Play" option when the Randomizer isn't initialized. (post 1.1)
    /// </summary>
    [HarmonyPatch]
    public static class FileSelectSlot_SetHighlighted_Patch
    {
        private static Color s_default = new(1f, 0.047f, 0.310f);
        private static Color s_disabled = new(0.5f, 0.5f, 0.5f);

        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectSlot)), nameof(FileSelectSlot.SetHighlighted));
        }

        static void Prefix(Image ___backing)
        {
            if (Plugin.Randomizer == null) return;

            ___backing.color = Plugin.Randomizer.Initialized ? s_default : s_disabled;
        }
    }

    /// <summary>
    /// Prevents the game from starting until the Randomizer is ready. (pre 1.1)
    /// </summary>
    [HarmonyPatch(typeof(TitleOverlay))]
    [HarmonyPatch(nameof(TitleOverlay.PlayGame))]
    public static class TitleOverlay_PlayGame_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v < new Version(1, 1);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codeMatcher = new CodeMatcher(instructions);
            Label skip = generator.DefineLabel();
            Label end = generator.DefineLabel();
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Ldarg_0, name: "0"),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(BaseOverlay), "allowedToClick")),
                new CodeMatch(OpCodes.Brfalse, name: "branch"))
            .ThrowIfInvalid("Failed to find `!this.allowedToClick`")
            .InsertAndAdvance(
                new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(Plugin), nameof(Plugin.Randomizer)))
                    .WithBlocksAndLabelsFrom(codeMatcher.NamedMatch("0")),
                new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Brfalse, skip),
                new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(IRandomizer), nameof(IRandomizer.Initialized))),
                new CodeInstruction(OpCodes.Brfalse, codeMatcher.NamedMatch("branch").operand),
                new CodeInstruction(OpCodes.Br, end),
                new CodeInstruction(OpCodes.Pop).WithLabels([skip]))
            .AddLabels([end]);
            return codeMatcher.Instructions();
        }
    }

    /// <summary>
    /// Grays out the "Play" option when the Randomizer isn't initialized. (pre 1.1)
    /// </summary>
    [HarmonyPatch(typeof(TitleOverlay))]
    [HarmonyPatch("updateButtonVisualForSelectionChange")]
    public static class TitleOverlay_updateButtonVisualForSelectionChange_Patch
    {
        private static readonly AccessTools.FieldRef<TitleOverlay, RectTransform> s_buttonBackingRef =
            AccessTools.FieldRefAccess<TitleOverlay, RectTransform>("buttonBacking");

        private static readonly Color Disabled = new(127f / 255, 127f / 12, 127f / 78);

        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v < new Version(1, 1);
        }

        static void Postfix(TitleOverlay __instance, GameObject _newSelection)
        {
            if (Plugin.Randomizer == null) return;
            s_buttonBackingRef(__instance)?.GetComponent<CanvasRenderer>()?.SetColor(
                _newSelection.name == "play" && !Plugin.Randomizer.Initialized ? Disabled : Color.white);
        }
    }
}
