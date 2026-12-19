// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection.Emit;
using System.Text;
using EchoWeaverAP.Randomizer;
using geode;
using HarmonyLib;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to randomize keypad and frequency puzzles.
/// </summary>
public class PuzzlePatcher
{
    /// <summary>
    /// Updates keypad codes with solutions from the Randomizer.
    /// </summary>
    [HarmonyPatch(typeof(KeypadOverlay))]
    [HarmonyPatch(nameof(KeypadOverlay.Open))]
    public static class KeypadOverlay_Open_Patch
    {
        private static readonly AccessTools.FieldRef<KeypadInjector, List<int>[]> s_passcodesRef =
            AccessTools.FieldRefAccess<KeypadInjector, List<int>[]>("passcodes");

        static void Prefix(KeypadInjector _keypadInjector)
        {
            if (Plugin.Randomizer?.TryGetKeypadInfo(_keypadInjector.InstanceID, out var passcodes, out var buttons) == true)
            {
                s_passcodesRef(_keypadInjector) = passcodes;
            }
        }
    }

    /// <summary>
    /// Updates keypad codes with images from the Randomizer.
    /// </summary>
    [HarmonyPatch(typeof(KeypadOverlay))]
    [HarmonyPatch("Awake")]
    public static class KeypadOverlay_Awake_Patch
    {
        private static readonly AccessTools.FieldRef<KeypadInstance> s_keypadInstanceRef =
            AccessTools.StaticFieldRefAccess<KeypadInstance>(AccessTools.Field(typeof(KeypadOverlay), "instanceID"));
        private static readonly AccessTools.FieldRef<KeypadOverlay, GameObject> s_churchControlsGroupRef =
            AccessTools.FieldRefAccess<KeypadOverlay, GameObject>("churchControlsGroup");

        private delegate GameObject GetSymbolGroupForIdDelegate(KeypadOverlay keypadOverlay);
        private static readonly GetSymbolGroupForIdDelegate s_getSymbolGroupForId =
            AccessTools.MethodDelegate<GetSymbolGroupForIdDelegate>(AccessTools.Method(typeof(KeypadOverlay), "getSymbolGroupForID"));
        private static readonly GetSymbolGroupForIdDelegate s_getBigSymbolGroupForId =
            AccessTools.MethodDelegate<GetSymbolGroupForIdDelegate>(AccessTools.Method(typeof(KeypadOverlay), "getBigSymbolGroupForID"));

        private static Dictionary<Digit, Sprite>? s_digitCache;

        static void Postfix(KeypadOverlay __instance)
        {
            KeypadInstance keypadInstance = s_keypadInstanceRef();
            if (Plugin.Randomizer?.TryGetKeypadInfo(keypadInstance, out var passcodes, out var buttons) == true)
            {
                s_digitCache ??= PopulateDigitCache();

                int index = -1;
                GameObject symbolGroup = GetActiveSymbolGroup(__instance, keypadInstance);
                foreach (Image image in symbolGroup.GetComponentsInChildren<Image>(true))
                {
                    if (!image.sprite.name.StartsWith("Digit_")) continue;
                    if (image.name != "fake-image" && ++index >= buttons.Length)
                    {
                        throw new InvalidOperationException($"Randomizer provided too few buttons for {keypadInstance}");
                    }

                    // A few buttons have a rotated parent.
                    image.transform.parent.localEulerAngles = Vector3.zero;

                    (Digit digit, D8Symmetry symmetry) = buttons[index];
                    if (keypadInstance != KeypadInstance.ChurchElevator || index != 14)
                    {
                        image.color = image.color.SetAlpha(1f);
                        image.enabled = true;
                    }
                    image.sprite = s_digitCache[digit];
                    switch (symmetry)
                    {
                        case D8Symmetry.Identity:
                            image.transform.localScale = new Vector3(1f, 1f, 1f);
                            image.transform.localEulerAngles = Vector3.zero;
                            break;

                        case D8Symmetry.R90:
                            image.transform.localScale = new Vector3(1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                            break;

                        case D8Symmetry.R180:
                            image.transform.localScale = new Vector3(1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 180f);
                            break;

                        case D8Symmetry.R270:
                            image.transform.localScale = new Vector3(1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 270f);
                            break;

                        case D8Symmetry.S:
                            image.transform.localScale = new Vector3(-1f, 1f, 1f);
                            image.transform.localEulerAngles = Vector3.zero;
                            break;

                        case D8Symmetry.SR90:
                            image.transform.localScale = new Vector3(-1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                            break;

                        case D8Symmetry.SR180:
                            image.transform.localScale = new Vector3(-1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 180f);
                            break;

                        case D8Symmetry.SR270:
                            image.transform.localScale = new Vector3(-1f, 1f, 1f);
                            image.transform.localEulerAngles = new Vector3(0f, 0f, 270f);
                            break;
                    }
                }
                if (index != buttons.Length - 1)
                {
                    throw new InvalidOperationException($"Randomizer provided too many buttons for {keypadInstance}");
                }
            }
        }

        private static Dictionary<Digit, Sprite> PopulateDigitCache()
        {
            SpriteAtlas atlas = Resources.FindObjectsOfTypeAll<SpriteAtlas>().First(a => a.name == "Common UI Atlas");
            return new()
            {
                [Digit.Zero] = atlas.GetSprite("Digit_00"),
                [Digit.One] = atlas.GetSprite("Digit_01"),
                [Digit.Two] = atlas.GetSprite("Digit_02"),
                [Digit.Three] = atlas.GetSprite("Digit_03"),
                [Digit.Four] = atlas.GetSprite("Digit_04"),
                [Digit.Five] = atlas.GetSprite("Digit_05"),
                [Digit.Six] = atlas.GetSprite("Digit_06"),
                [Digit.Seven] = atlas.GetSprite("Digit_07"),
                [Digit.Eight] = atlas.GetSprite("Digit_08"),
                [Digit.Nine] = atlas.GetSprite("Digit_09"),
                [Digit.Ten] = atlas.GetSprite("Digit_10"),
                [Digit.Eleven] = atlas.GetSprite("Digit_11"),
                [Digit.Start] = atlas.GetSprite("Digit_Start"),
                [Digit.NineClosed] = atlas.GetSprite("Digit_09_closed"),
                [Digit.SimpleStraight] = atlas.GetSprite("Digit_Simple_Straight"),
                [Digit.SimpleTurn] = atlas.GetSprite("Digit_Simple_Turn"),
            };
        }

        private static GameObject GetActiveSymbolGroup(KeypadOverlay keypadOverlay, KeypadInstance keypadInstance)
        {
            var instance = keypadInstance;  // Suppress incorrect Harmony003 warning.
            if (instance == KeypadInstance.ChurchElevator)
            {
                return s_churchControlsGroupRef(keypadOverlay);
            }
            else if (instance.ToString().Contains("BigLayout"))
            {
                return s_getBigSymbolGroupForId.Invoke(keypadOverlay);
            }
            else
            {
                return s_getSymbolGroupForId.Invoke(keypadOverlay);
            }
        }
    }

    /// <summary>
    /// Updates the church elevator to use the codes from the Randomizer.
    /// </summary>
    [HarmonyPatch(typeof(ChurchElevatorControlTerminal))]
    [HarmonyPatch("onInteract")]
    public static class ChurchElevatorControlTerminal_onInteract_Patch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(DesignValues.KeypadCodes), nameof(DesignValues.KeypadCodes.ChurchToPosition1))))
                .ThrowIfInvalid("Failed to find DesignValues.KeypadCodes.ChurchToPosition1")
                .SetAndAdvance(OpCodes.Ldc_I4_0, null)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ChurchElevatorControlTerminal_onInteract_Patch), nameof(GetElevatorCode))));
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(DesignValues.KeypadCodes), nameof(DesignValues.KeypadCodes.ChurchToPosition2))))
                .ThrowIfInvalid("Failed to find DesignValues.KeypadCodes.ChurchToPosition2")
                .SetAndAdvance(OpCodes.Ldc_I4_1, null)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ChurchElevatorControlTerminal_onInteract_Patch), nameof(GetElevatorCode))));
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(DesignValues.KeypadCodes), nameof(DesignValues.KeypadCodes.ChurchToPosition3))))
                .ThrowIfInvalid("Failed to find DesignValues.KeypadCodes.ChurchToPosition3")
                .SetAndAdvance(OpCodes.Ldc_I4_2, null)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ChurchElevatorControlTerminal_onInteract_Patch), nameof(GetElevatorCode))));
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(DesignValues.KeypadCodes), nameof(DesignValues.KeypadCodes.ChurchToPosition4))))
                .ThrowIfInvalid("Failed to find DesignValues.KeypadCodes.ChurchToPosition4")
                .SetAndAdvance(OpCodes.Ldc_I4_3, null)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ChurchElevatorControlTerminal_onInteract_Patch), nameof(GetElevatorCode))));
            codeMatcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(DesignValues.KeypadCodes), nameof(DesignValues.KeypadCodes.ChurchSummon))))
                .ThrowIfInvalid("Failed to find DesignValues.KeypadCodes.ChurchSummon")
                .SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(ChurchElevatorControlTerminal_onInteract_Patch), nameof(GetSummonCode)));
            return codeMatcher.Instructions();
        }

        private static List<int> GetElevatorCode(int index)
        {
            if (Plugin.Randomizer?.TryGetKeypadInfo(KeypadInstance.ChurchElevator, out var passcodes, out var buttons) == true && index < passcodes.Length)
            {
                return passcodes[index];
            }
            // Fall back to the vanilla codes.
            return index switch
            {
                0 => DesignValues.KeypadCodes.ChurchToPosition1,
                1 => DesignValues.KeypadCodes.ChurchToPosition2,
                3 => DesignValues.KeypadCodes.ChurchToPosition4,
                _ => DesignValues.KeypadCodes.ChurchToPosition3,
            };
        }

        private static List<int> GetSummonCode()
        {
            if (Plugin.Randomizer?.TryGetKeypadInfo(KeypadInstance.ChurchElevatorSummon, out var passcodes, out var buttons) == true && passcodes.Length > 0)
            {
                return passcodes[0];
            }
            return DesignValues.KeypadCodes.ChurchSummon;
        }
    }

    /// <summary>
    /// Updates Tetsa's Lab frequency codes with codes from the Randomizer.
    /// </summary>
    [HarmonyPatch(typeof(Interactable))]
    [HarmonyPatch("Awake")]
    public static class Interactable_Awake_Patch
    {
        private static readonly AccessTools.FieldRef<RolodexInteractable, int[]> s_codeRef =
            AccessTools.FieldRefAccess<RolodexInteractable, int[]>("code");

        static void Postfix(Interactable __instance)
        {
            if (Plugin.Randomizer != null && __instance is RolodexInteractable r)
            {
                var code = s_codeRef(r);
                if ((code.SequenceEqual([2, 7, 1, 8]) && Plugin.Randomizer.TryGetFrequencyCode(0, out int[] newCode) == true) ||
                    (code.SequenceEqual([5, 8, 4, 2]) && Plugin.Randomizer.TryGetFrequencyCode(1, out newCode) == true) ||
                    (code.SequenceEqual([9, 9, 1, 7]) && Plugin.Randomizer.TryGetFrequencyCode(2, out newCode) == true))
                {
                    s_codeRef(r) = newCode;
                }
            }
        }
    }

    /// <summary>
    /// Updates the Pumphouse pipe puzzle solution with a code from the Randomizer.
    /// </summary>
    [HarmonyPatch(typeof(DesignValues.PipeSolutions))]
    [HarmonyPatch(nameof(DesignValues.PipeSolutions.IsMatch))]
    public static class PipeSolutions_IsMatch_Patch
    {
        static bool Prefix(List<int> _input, out ReadOnlyCollection<int>? _solution, out bool __result, bool __runOriginal)
        {
            _solution = null;
            __result = false;
            int[]? code = Plugin.Randomizer?.PumphouseCode;
            if (code == null || code.Length == 0 || !__runOriginal) return true;

            if (code.SequenceEqual(_input))
            {
                _solution = DesignValues.PipeSolutions.TownPower;
                __result = true;
            }
            return false;
        }
    }

    /// <summary>
    /// Updates the number of X's visible with Twin Sight to match the randomized Pumphouse code.
    /// </summary>
    [HarmonyPatch(typeof(PumphouseChunkManager))]
    [HarmonyPatch("Start")]
    public static class PumphouseChunkManager_Start_Patch
    {
        private static readonly Vector2[][] s_newTags = [
            [new Vector2(-0.74f, 2.04f), new Vector2(0.3f, 1.04f)],
            [new Vector2(1.75f, 0.47f), new Vector2(-0.36f, -2.43f)],
            [new Vector2(1.35f, 1.80f)],
            [],
        ];

        static void Postfix(PumphouseChunkManager __instance)
        {
            int[]? code = Plugin.Randomizer?.PumphouseCode;
            if (code?.Length != 4) return;

            GameObject? prefab = null;
            UpdateTags(__instance.transform.Find("True Sight/1"), (code[0] + 180) / 90 % 4, s_newTags[0], ref prefab);
            UpdateTags(__instance.transform.Find("True Sight/2"), (code[1] + 360) / 90 % 4, s_newTags[1], ref prefab);
            UpdateTags(__instance.transform.Find("True Sight/3"), (code[2] + 360) / 90 % 4, s_newTags[2], ref prefab);
            UpdateTags(__instance.transform.Find("True Sight/4"), (code[3] + 270) / 90 % 4, s_newTags[3], ref prefab);
        }

        private static void UpdateTags(Transform root, int count, Vector2[] newTags, ref GameObject? prefab)
        {
            if (root == null)
            {
                Plugin.Logger!.LogError("Failed to update Pumphouse Twin Sight markings");
                return;
            }
            foreach (Transform t in root)
            {
                if (count > 0)
                {
                    --count;
                    prefab ??= t.gameObject;
                }
                else
                {
                    t.gameObject.SetActive(false);
                }
            }
            while (count > 0)
            {
                --count;
                UnityEngine.Object.Instantiate(prefab!, root).transform.localPosition = newTags[count];
            }
        }
    }

    /// <summary>
    /// Updates codes in game copy obtained via GetDisplayCopy.
    /// </summary>
    [HarmonyPatch(typeof(GameCopy))]
    [HarmonyPatch(nameof(GameCopy.GetDisplayCopy))]
    public static class GameCopy_GetDisplayCopy_Patch
    {
        static void Postfix(string _id, ref string __result)
        {
            if (Plugin.Randomizer != null)
            {
                UpdateGameCopy(_id, ref __result);
            }
        }

        public static void UpdateGameCopy(string id, ref string copy)
        {
            if ((id == "RIFT_INTROELEVATORCODE_6" || id == "LEAD_LOOMELEVATORPASSCODE") &&
                Plugin.Randomizer!.TryGetKeypadInfo(KeypadInstance.GlaiveElevator, out var passcodes, out var buttons) == true)
            {
                copy = copy.Replace("1254", string.Join("", passcodes.First()));
            }
            else if ((id == "NOTE_WESTTOWER_HEADER" || id == "LEAD_LAKEWESTTOWERNOTE" || id == "LEAD_LAKETOWERSCONCLUSION" || id == "LEAD_UNDERLAKEELEVATORUPCODE") &&
                Plugin.Randomizer!.TryGetKeypadInfo(KeypadInstance.UnderlakeElevator, out passcodes, out buttons) == true)
            {
                var passcode = passcodes.First().ToArray();
                copy = copy.Replace("456.3", $"{string.Join("", passcode[..^1])}.{passcode.Last()}").Replace("4563", string.Join("", passcode));
            }
            else if ((id == "LEAD_VOSCOURTYARDKEY" || id == "VOS_LAKEFIXED_6" || id == "VOS_LAKEFIXED_9" || id == "VOS_LAKEFIXED_10") &&
                Plugin.Randomizer!.TryGetKeypadInfo(KeypadInstance.TownVosLocker, out passcodes, out buttons) == true)
            {
                copy = copy.Replace("1", string.Join("", passcodes.First()));
            }
            else if ((id == "LEAD_TETSAPOWERBEACON1" || id == "TERM_TETSABEACON1_BODY") &&
                Plugin.Randomizer!.TryGetFrequencyCode(0, out int[] code) == true)
            {
                copy = copy.Replace("2.718", $"{code[0]}.{string.Join("", code[1..])}");
            }
            else if ((id == "LEAD_TETSAPOWERBEACON2" || id == "TERM_TETSABEACON2_BODY") &&
                Plugin.Randomizer!.TryGetFrequencyCode(1, out code) == true)
            {
                copy = copy.Replace("5.842", $"{code[0]}.{string.Join("", code[1..])}");
            }
            else if ((id == "LEAD_TETSAPOWERBEACON3" || id == "TERM_TETSABEACON3_BODY") &&
                Plugin.Randomizer!.TryGetFrequencyCode(2, out code) == true)
            {
                copy = copy.Replace("9.917", $"{code[0]}.{string.Join("", code[1..])}");
            }
            else if (id == "PUMPHOUSECLUE1_BODY" || id == "LEAD_PUMPHOUSEROTATION1" ||
                id == "PUMPHOUSECLUE2_BODY" || id == "LEAD_PUMPHOUSEROTATION2" ||
                id == "PUMPHOUSECLUE3_BODY" || id == "LEAD_PUMPHOUSEROTATION3" ||
                id == "PUMPHOUSECLUE4_BODY" || id == "LEAD_PUMPHOUSEROTATION4" ||
                id == "LEAD_PUMPHOUSEDONE")
            {
                int[] pumphouseCode = Plugin.Randomizer!.PumphouseCode;
                if (pumphouseCode.Length == 4)
                {
                    copy = GameCopy.GetDisplayCopyEnglish(id);
                    switch (id)
                    {
                        case "PUMPHOUSECLUE1_BODY":
                            if (pumphouseCode[0] == 0 || pumphouseCode[0] == 180) copy = copy.Replace("second", "first");
                            if (pumphouseCode[0] == 0 || pumphouseCode[0] == 90) copy = copy.Replace("look the same", "have one pipe");
                            break;
                        case "LEAD_PUMPHOUSEROTATION1":
                            if (pumphouseCode[0] == 0 || pumphouseCode[0] == 180) copy = copy.Replace("second", "first");
                            if (pumphouseCode[0] == 0 || pumphouseCode[0] == 90) copy = copy.Replace("identical layouts", "layouts with one pipe");
                            break;
                        case "PUMPHOUSECLUE2_BODY":
                            copy = copy.Replace("with the <crit>bottom pipe of intake 1", pumphouseCode[1] switch
                            {
                                -90 => "<crit>right and down",
                                0 => "<crit>up and right",
                                90 => "<crit>up and left",
                                _ => "<crit>down and left",
                            });
                            break;
                        case "LEAD_PUMPHOUSEROTATION2":
                            copy = copy.Replace("with the bottom pipe of \"Intake 1\"", pumphouseCode[1] switch
                            {
                                -90 => "right and down",
                                0 => "up and right",
                                90 => "up and left",
                                _ => "down and left",
                            });
                            break;
                        case "PUMPHOUSECLUE3_BODY":
                        case "LEAD_PUMPHOUSEROTATION3":
                            if (pumphouseCode[2] == -90) copy = copy.Replace("twice", "three times");
                            else if (pumphouseCode[2] == 0) copy = copy.Replace("rotated twice from", "left in");
                            else if (pumphouseCode[2] == 90) copy = copy.Replace("twice", "once");
                            break;
                        case "PUMPHOUSECLUE4_BODY":
                            if (pumphouseCode[3] == -90 || pumphouseCode[3] == 90)
                            {
                                copy = new StringBuilder(copy)
                                    .Replace("floor-to-ceiling", "wall-to-wall")
                                    .Replace("Left", pumphouseCode[3] == -90 ? "Upper" : "Lower")
                                    .Replace("up and down", "left and right")
                                    .Replace("ceiling, hooks to the floor", "walls")
                                    .ToString();
                            }
                            else if (pumphouseCode[3] == 180)
                            {
                                copy = copy.Replace("Left", "Right");
                            }
                            break;
                        case "LEAD_PUMPHOUSEROTATION4":
                            if (pumphouseCode[3] == -90 || pumphouseCode[3] == 90)
                            {
                                copy = copy.Replace("up and down, floor to ceiling", "left and right, wall to wall");
                            }
                            break;
                        case "LEAD_PUMPHOUSEDONE":
                            copy = new StringBuilder(copy, 0, copy.LastIndexOf(':') + 2, copy.Length + 5)
                                .Append("First switch gets hit ")
                                .Append(GetMultiplicativeAdverb((pumphouseCode[0] + 180) / 90 % 4))
                                .Append(", second hit ")
                                .Append(GetMultiplicativeAdverb((pumphouseCode[1] + 360) / 90 % 4))
                                .Append(", third ")
                                .Append(GetMultiplicativeAdverb((pumphouseCode[2] + 360) / 90 % 4))
                                .Append(", fourth ")
                                .Append(GetMultiplicativeAdverb((pumphouseCode[3] + 270) / 90 % 4))
                                .Append(".")
                                .ToString();
                            break;
                    }
                }
            }
        }

        private static string GetMultiplicativeAdverb(int count)
        {
            return count switch
            {
                0 => "never",
                1 => "once",
                2 => "twice",
                _ => "thrice",
            };
        }
    }

    /// <summary>
    /// Updates codes in game copy obtained via TryGetDisplayCopy.
    /// </summary>
    [HarmonyPatch(typeof(GameCopy))]
    [HarmonyPatch(nameof(GameCopy.TryGetDisplayCopy))]
    public static class GameCopy_TryGetDisplayCopy_Patch
    {
        static void Postfix(string _id, ref string _copy, bool __result)
        {
            if (__result && Plugin.Randomizer != null)
            {
                GameCopy_GetDisplayCopy_Patch.UpdateGameCopy(_id, ref _copy);
            }
        }
    }
}
