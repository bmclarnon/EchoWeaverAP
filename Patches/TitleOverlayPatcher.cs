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
                    if (Plugin.Version >= Plugin.V1_1)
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
            return Plugin.Version >= Plugin.V1_1;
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
            return Plugin.Version >= Plugin.V1_1;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectPanel)), "slotIndexOf");
        }

        static void Postfix(ref int __result)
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
            return Plugin.Version >= Plugin.V1_1;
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
            return Plugin.Version >= Plugin.V1_1;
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
            return Plugin.Version < Plugin.V1_1;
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
            return Plugin.Version < Plugin.V1_1;
        }

        static void Postfix(TitleOverlay __instance, GameObject _newSelection)
        {
            if (Plugin.Randomizer == null) return;
            s_buttonBackingRef(__instance)?.GetComponent<CanvasRenderer>()?.SetColor(
                _newSelection.name == "play" && !Plugin.Randomizer.Initialized ? Disabled : Color.white);
        }
    }

    /// <summary>
    /// Encodes collected key items in SaveSlotSummary.PercentComplete.
    /// </summary>
    [HarmonyPatch(typeof(PlayerData))]
    [HarmonyPatch(nameof(PlayerData.BuildSlotSummary))]
    public static class PlayerData_BuildSlotSummary_Patch
    {
        static bool Prepare()
        {
            return Plugin.Version >= Plugin.V1_1;
        }

        static void Postfix(PlayerData __instance, Dictionary<KeyItem, int>? ___keyItems, ref object __result)
        {
            if (Plugin.Randomizer is null || __instance.VariableSaveData is null || ___keyItems is null) return;

            // The PercentComplete field is not used by FileSelectSlot or the randomizer-modified CompletionBreakdownUI;
            // we can therefore reuse it to pass 32 bits of item collection stats to RandomizerSaveSlotDecorator.
            var result = (SaveSlotSummary)__result;
            if (__instance.VariableSaveData.HasKey(CreditsPatcher.ElapsedTimeKey))
            {
                result.PercentComplete = (int)RandomizerSaveSlotDecorator.BuildCollectedItems(___keyItems);
                __result = result;
            }
        }
    }

    /// <summary>
    /// Adds a RandomizerSaveSlotDecorator to randomizer save slots.
    /// </summary>
    [HarmonyPatch]
    public static class FileSelectSlot_Bind_Patch
    {
        static bool Prepare()
        {
            return Plugin.Version >= Plugin.V1_1;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(FileSelectSlot)), nameof(FileSelectSlot.Bind));
        }

        static void Postfix(object __instance, object _summary)
        {
            var instance = (FileSelectSlot)__instance;
            if (!instance.TryGetComponent(out RandomizerSaveSlotDecorator decorator))
            {
                decorator = instance.gameObject.AddComponent<RandomizerSaveSlotDecorator>();
            }
            decorator.Items = (RandomizerSaveSlotDecorator.CollectedItems)((SaveSlotSummary)_summary).PercentComplete;
        }
    }

    /// <summary>
    /// Adds randomizer info to a FileSelectSlot.
    /// </summary>
    private class RandomizerSaveSlotDecorator : MonoBehaviour
    {
        [Flags]
        public enum CollectedItems : int
        {
            None = 0,
            Glaive = 1 << 0,
            Rupture = 1 << 1,
            RevelationOfFolding = 1 << 2,
            RevelationOfNexus = 1 << 3,
            RevelationOfAmplification = 1 << 4,
            RevelationOfTwinSight = 1 << 5,
            RevelationOfUnbinding = 1 << 6,
            DoubleJump = 1 << 7,
            WallJump = 1 << 8,
            Grapple = 1 << 9,
            Glide = 1 << 10,
            ThePath = 1 << 12,
            Plandomizer = 1 << 30,  // Indicates this is a Plandomizer seed.
            Randomized = 1 << 31,  // Indicates this is a randomized save slot.
        }

        private static readonly (KeyItem, CollectedItems)[] s_collectedItems = [
            (KeyItem.DoubleJump, CollectedItems.DoubleJump),
            (KeyItem.Reach, CollectedItems.WallJump),
            (KeyItem.Grapple, CollectedItems.Grapple),
            (KeyItem.GlaiveRecall, CollectedItems.Glaive),
            (KeyItem.RecallImpulse, CollectedItems.Rupture),
            (KeyItem.GlaiveWarp, CollectedItems.RevelationOfFolding),
            (KeyItem.LinkingRoom, CollectedItems.RevelationOfNexus),
            (KeyItem.WeaverOverclock, CollectedItems.RevelationOfAmplification),
            (KeyItem.GlaiveInfusion, CollectedItems.RevelationOfTwinSight),
            (KeyItem.MendTime, CollectedItems.RevelationOfUnbinding),
            (KeyItem.MazeLang, CollectedItems.ThePath),
            (KeyItem.InPlaceRecall, CollectedItems.Glide),
        ];

        public static CollectedItems BuildCollectedItems(Dictionary<KeyItem, int> keyItems)
        {
            var collectedItems = CollectedItems.Randomized;
            if (Plugin.Randomizer is Plandomizer) collectedItems |= CollectedItems.Plandomizer;
            foreach ((KeyItem ki, CollectedItems ci) in s_collectedItems)
            {
                if (keyItems.TryGetValue(ki, out var count) && count > 0)
                {
                    collectedItems |= ci;
                }
            }
            return collectedItems;
        }

        private static readonly Color s_collectedColor = new(1f, 1f, 1f, 1f);
        private static readonly Color s_uncollectedColor = new(0.5f, 0.5f, 0.5f, 0.4f);

        private readonly Dictionary<CollectedItems, Image> _images = [];
        private GameObject? _archipelago;
        private GameObject? _plandomizer;
        private GameObject? _collectedItems;

        public CollectedItems Items
        {
            get; set
            {
                field = value;
                UpdateImages();
            }
        } = CollectedItems.None;

        void Start()
        {
            // Add indicator for game type (none, Archipelago, or Plandomizer).
            GameObject gameType = new("Game Type", typeof(RectTransform));
            gameType.transform.SetParent(transform, false);
            var rectTransform = gameType.GetComponent<RectTransform>();
            rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(0f, 0.5f);
            rectTransform.anchoredPosition = new Vector2(15f, 53f);
            rectTransform.localScale = new Vector3(0.45f, 0.45f, 0.45f);

            _archipelago = new("Archipelago", typeof(Image));
            _archipelago.transform.SetParent(gameType.transform, false);
            _archipelago.GetComponent<Image>().sprite = CollectablePatcher.GetArchipelagoSprite(true);

            _plandomizer = new("Plandomizer", typeof(Image));
            _plandomizer.transform.SetParent(gameType.transform, false);
            _plandomizer.GetComponent<Image>().sprite = CollectablePatcher.GetArchipelagoSprite(false);

            // Add indicator for collected items.
            _collectedItems = new("Collected Items", typeof(CanvasGroup), typeof(ContentSizeFitter), typeof(HorizontalLayoutGroup));
            _collectedItems.transform.SetParent(transform, false);
            var fitter = _collectedItems.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            rectTransform = _collectedItems.GetComponent<RectTransform>();
            rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(0f, 0.5f);
            rectTransform.anchoredPosition = new Vector2(292f, -65f);

            var layoutGroup = _collectedItems.GetComponent<HorizontalLayoutGroup>();
            layoutGroup.spacing = -3f;
            layoutGroup.childAlignment = TextAnchor.MiddleLeft;
            layoutGroup.childForceExpandHeight = false;

            AddImages(rectTransform);
        }

        private void AddImages(RectTransform parent)
        {
            foreach ((KeyItem ki, CollectedItems ci) in s_collectedItems)
            {
                GameObject obj = new(ki.ToString(), typeof(LayoutElement));
                obj.transform.SetParent(parent, false);
                var layoutElement = obj.GetComponent<LayoutElement>();
                layoutElement.preferredHeight = 50f;
                layoutElement.preferredWidth = 40f;

                GameObject spriteObj = new("sprite", typeof(Image), typeof(AspectRatioFitter));
                spriteObj.transform.SetParent(obj.transform, false);
                var rectTransform = spriteObj.GetComponent<RectTransform>();
                rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rectTransform.anchoredPosition = Vector2.zero;
                var image = spriteObj.GetComponent<Image>();
                image.sprite = EchoWeaverAssetManager.GetKeyItemSprite(ki);
                var aspectRatioFitter = spriteObj.GetComponent<AspectRatioFitter>();
                aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspectRatioFitter.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;

                _images.Add(ci, image);
            }

            UpdateImages();
        }

        private void UpdateImages()
        {
            if ((Items & CollectedItems.Randomized) == 0)
            {
                _archipelago?.SetActive(false);
                _plandomizer?.SetActive(false);
                _collectedItems?.SetActive(false);
                return;
            }

            bool plandomizer = (Items & CollectedItems.Plandomizer) != 0;
            _archipelago?.SetActive(!plandomizer);
            _plandomizer?.SetActive(plandomizer);

            _collectedItems?.SetActive(true);
            foreach ((CollectedItems ci, Image image) in _images)
            {
                image.color = (Items & ci) == 0 ? s_uncollectedColor : s_collectedColor;
            }
        }
    }
}
