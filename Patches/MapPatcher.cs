// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to show collectables on the map.
/// </summary>
public class MapPatcher
{
    private static readonly Color s_mapMarkerColor = new(0.961f, 0.992f, 0.102f, 0.902f);

    /// <summary>
    /// Adds collectables for a region of the map. (pre 1.1)
    /// </summary>
    private class MapUICollectablesGroup : MonoBehaviour
    {
        private static readonly Dictionary<KeyItem, (long, Vector2)[]> s_collectables = new()
        {
            [KeyItem.SecretsMapOfLake] = [
                (0x100, new Vector2(0.44039f, 0.46389f)),
                (0x101, new Vector2(0.44039f, 0.46389f)),
                (0x102, new Vector2(0.45270f, 0.47540f)),
                (0x103, new Vector2(0.45871f, 0.46977f)),
                (0x104, new Vector2(0.45938f, 0.46004f)),
                (0x105, new Vector2(0.46396f, 0.46076f)),
                (0x106, new Vector2(0.46759f, 0.46655f)),
                (0x107, new Vector2(0.47850f, 0.46528f)),
                (0x108, new Vector2(0.47864f, 0.46970f)),
                (0x109, new Vector2(0.48184f, 0.47633f)),
                (0x10a, new Vector2(0.48445f, 0.46389f)),
                (0x200, new Vector2(0.44535f, 0.47150f)),
                (0x201, new Vector2(0.47029f, 0.46003f)),
                (0x202, new Vector2(0.48397f, 0.47451f)),
                (0x300, new Vector2(0.45185f, 0.46453f)),
                (0x301, new Vector2(0.47961f, 0.46047f)),
            ],
            [KeyItem.SecretsMapOfSurface] = [
                (0x10b, new Vector2(0.48610f, 0.46818f)),
                (0x10c, new Vector2(0.49516f, 0.46910f)),
                (0x10d, new Vector2(0.51632f, 0.48041f)),
                (0x10e, new Vector2(0.51642f, 0.47666f)),
                (0x10f, new Vector2(0.53086f, 0.47456f)),
                (0x110, new Vector2(0.54194f, 0.48477f)),
                (0x203, new Vector2(0.48818f, 0.47651f)),
                (0x204, new Vector2(0.48908f, 0.46744f)),
                (0x205, new Vector2(0.52456f, 0.47108f)),
                (0x206, new Vector2(0.54179f, 0.47659f)),
                (0x302, new Vector2(0.54200f, 0.48185f)),
                (0x400, new Vector2(0.50122f, 0.47531f)),
                (0x401, new Vector2(0.50168f, 0.47141f)),
            ],
            [KeyItem.SecretsMapOfUpperChurch] = [
                (0x111, new Vector2(0.55131f, 0.49218f)),
                (0x112, new Vector2(0.55914f, 0.48641f)),
                (0x113, new Vector2(0.54194f, 0.45502f)),
                (0x207, new Vector2(0.55285f, 0.47300f)),
            ],
            [KeyItem.SecretsMapOfLowerChurch] = [
                (0x114, new Vector2(0.53830f, 0.43705f)),
                (0x115, new Vector2(0.54182f, 0.43894f)),
                (0x116, new Vector2(0.54743f, 0.44337f)),
                (0x117, new Vector2(0.55247f, 0.44235f)),
                (0x118, new Vector2(0.55762f, 0.44115f)),
                (0x119, new Vector2(0.56255f, 0.45694f)),
                // 0x133 is not present before 1.1.
                (0x208, new Vector2(0.53836f, 0.42495f)),
                (0x209, new Vector2(0.56548f, 0.45956f)),
                (0x303, new Vector2(0.54857f, 0.42528f)),
                (0x304, new Vector2(0.55680f, 0.43734f)),
                (0x305, new Vector2(0.56558f, 0.45153f)),
                (0x402, new Vector2(0.54100f, 0.43024f)),
            ],
            [KeyItem.SecretsMapOfSpillways] = [
                (0x11a, new Vector2(0.47882f, 0.45472f)),
                (0x11b, new Vector2(0.47717f, 0.43462f)),
                (0x11c, new Vector2(0.48037f, 0.43430f)),
                (0x11d, new Vector2(0.48188f, 0.43354f)),
                (0x11e, new Vector2(0.47647f, 0.42070f)),
                (0x11f, new Vector2(0.46203f, 0.41427f)),
                (0x120, new Vector2(0.46766f, 0.41171f)),
                (0x121, new Vector2(0.46768f, 0.41178f)),
                (0x122, new Vector2(0.46905f, 0.41171f)),
                (0x20a, new Vector2(0.48235f, 0.42777f)),
                (0x20b, new Vector2(0.47452f, 0.41336f)),
                (0x306, new Vector2(0.47953f, 0.43493f)),
                (0x307, new Vector2(0.48334f, 0.41354f)),
            ],
            [KeyItem.SecretsMapOfTunnels] = [
                (0x123, new Vector2(0.49203f, 0.45040f)),
                (0x124, new Vector2(0.49825f, 0.45200f)),
                (0x125, new Vector2(0.50523f, 0.45666f)),
                (0x126, new Vector2(0.50564f, 0.44431f)),
                (0x127, new Vector2(0.51035f, 0.43766f)),
                (0x128, new Vector2(0.52164f, 0.45088f)),
                (0x129, new Vector2(0.52785f, 0.43637f)),
                (0x12a, new Vector2(0.53376f, 0.44798f)),
                (0x20c, new Vector2(0.49389f, 0.45831f)),
                (0x20d, new Vector2(0.49961f, 0.44020f)),
                (0x20e, new Vector2(0.50925f, 0.45697f)),
                (0x20f, new Vector2(0.52092f, 0.44243f)),
                (0x308, new Vector2(0.49755f, 0.45187f)),
                (0x309, new Vector2(0.51123f, 0.43717f)),
                (0x600, new Vector2(0.50184f, 0.44975f)),
                (0x601, new Vector2(0.49168f, 0.45528f)),
                (0x602, new Vector2(0.52026f, 0.45962f)),
            ],
            [KeyItem.SecretsMapOfSky] = [
                (0x12b, new Vector2(0.48733f, 0.49176f)),
                (0x12c, new Vector2(0.48840f, 0.49122f)),
                (0x12d, new Vector2(0.49412f, 0.50525f)),
                (0x12e, new Vector2(0.50847f, 0.51370f)),
                (0x12f, new Vector2(0.52217f, 0.49747f)),
                (0x130, new Vector2(0.52152f, 0.48512f)),
                (0x131, new Vector2(0.49516f, 0.58700f)),
                (0x132, new Vector2(0.53035f, 0.43561f)),
                (0x210, new Vector2(0.49176f, 0.48320f)),
                (0x211, new Vector2(0.50267f, 0.51350f)),
                (0x212, new Vector2(0.51071f, 0.49866f)),
                (0x213, new Vector2(0.49686f, 0.56989f)),
                (0x30a, new Vector2(0.51422f, 0.50136f)),
                (0x30b, new Vector2(0.50626f, 0.54342f)),
                (0x403, new Vector2(0.50064f, 0.50189f)),
            ],
        };
        private static readonly Color s_uncollectedColor = new(0.965f, 1.054f, 0.148f, 0.902f);

        private static Sprite? s_sprite;
        private static Vector2 s_spriteScale = new(0.2f, 0.2f);

        public MapUI? Parent;
        public KeyItem KeyItem = KeyItem.None;

        public GameObject? SpriteGroup;

        void Start()
        {
            if (!s_collectables.TryGetValue(KeyItem, out (long, Vector2)[] collectables)) return;

            s_sprite ??= Parent!.transform.Find("pins/close")?.GetComponent<Image>()?.sprite;

            var mapRoomCorners = new Vector3[4];
            Parent!.GetContainerParent().GetWorldCorners(mapRoomCorners);
            foreach (var (locationId, position) in collectables)
            {
                // 0x500+ locations may not be used.
                if ((locationId >= 0x500 && !Plugin.Randomizer!.TryPeekLocation(locationId, out var itemId, out var importance, out var name, out var desc)) ||
                    !CollectablePatcher.LocationSaveIdsByLocationId.TryGetValue(locationId, out string saveId))
                {
                    continue;
                }

                GameObject collectable = new("collectable", typeof(Image));
                collectable.transform.SetParent(SpriteGroup!.transform);
                collectable.transform.position = new Vector3(
                    Mathf.Lerp(mapRoomCorners[0].x, mapRoomCorners[2].x, position.x),
                    Mathf.Lerp(mapRoomCorners[0].y, mapRoomCorners[1].y, position.y),
                    0f);

                var image = collectable.GetComponent<Image>();
                image.sprite = s_sprite;
                image.rectTransform.localScale = s_spriteScale;
                image.color = s_uncollectedColor;
                image.enabled = PlayerData.Instance?.VariableSaveData.HasKey(saveId) != true;
            }
        }
    }

    /// <summary>
    /// Updates the basic map to show all rooms and the secrets map to show collectables.
    /// </summary>
    [HarmonyPatch(typeof(MapUILocationGroup))]
    [HarmonyPatch(nameof(MapUILocationGroup.PopulateRoomInfo))]
    public static class MapUILocationGroup_PopulateRoomInfo_Patch
    {
        private const string CollectablesGroup = $"{MyPluginInfo.PLUGIN_NAME} Collectables";

        private static readonly Dictionary<KeyItem, (string, KeyItem[], Color)> s_zMapInfo = new()
        {
            [KeyItem.SecretsMapOfTunnels] = (
                "Z's Tunnels Cave/Z Map Marker",
                [KeyItem.MapOfTunnels, KeyItem.SecretsMapOfTunnels],
                new Color(0.718f, 0.529f, 0.443f, 0.902f)
            ),
            [KeyItem.SecretsMapOfUpperChurch] = (
                "Deck 2 - Z Cave Secret (1)/Z Map Marker",
                [KeyItem.MapOfUpperChurch, KeyItem.SecretsMapOfUpperChurch],
                new Color(0.584f, 0.604f, 0.796f, 0.902f)
            ),
            [KeyItem.SecretsMapOfSurface] = (
                "Z Cave 3/Z Map Marker",
                [KeyItem.MapOfSurface, KeyItem.SecretsMapOfSurface],
                new Color(0.286f, 0.498f, 0.341f, 0.902f)
            ),
            [KeyItem.SecretsMapOfLake] = (
                "Z Cave/Z Map Marker",
                [KeyItem.MapOfLake, KeyItem.SecretsMapOfLake],
                new Color(0.624f, 0.702f, 0.816f, 0.902f)
            ),
            [KeyItem.SecretsMapOfSky] = (
                "Z Cave/Z Map Marker",
                [KeyItem.MapOfSky, KeyItem.SecretsMapOfSky],
                new Color(0.741f, 0.741f, 0.741f, 0.902f)
            ),
            [KeyItem.SecretsMapOfSpillways] = (
                "Z Cave 3/Z Map Marker",
                [KeyItem.MapOfSpillways, KeyItem.SecretsMapOfSpillways],
                new Color(0.549f, 0.545f, 0.251f, 0.902f)
            ),
            [KeyItem.SecretsMapOfLowerChurch] = (
                "Z Cave Lower Church (1)/Z Map Marker",
                [KeyItem.MapOfLowerChurch, KeyItem.SecretsMapOfLowerChurch],
                new Color(0.682f, 0.376f, 0.376f, 0.902f)
            ),
        };

        // Whether collectable markers should be added to the map (pre 1.1).
        private static bool s_addCollectables = false;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            s_addCollectables = Version.TryParse(Application.version, out Version v) && v < new Version(1, 1);

            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.HasItem))))
                .ThrowIfInvalid("Failed to find PlayerData.HasItem(...)")
                .SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(MapUILocationGroup_PopulateRoomInfo_Patch), nameof(HasMap)));
            return codeMatcher.Instructions();
        }

        static void Postfix(MapUILocationGroup __instance, MapUI _parent)
        {
            if (Plugin.Randomizer is null) return;

            // Collectables should only be shown if the secrets map has been acquired.
            // MapOfChurchElevator shows all collectables.
            KeyItem secretsMap = MapUI.GetMapFromSubZone(__instance.SubZone) switch
            {
                KeyItem.MapOfTunnels => KeyItem.SecretsMapOfTunnels,
                KeyItem.MapOfSurface => KeyItem.SecretsMapOfSurface,
                KeyItem.MapOfLake => KeyItem.SecretsMapOfLake,
                KeyItem.MapOfUpperChurch => KeyItem.SecretsMapOfUpperChurch,
                KeyItem.MapOfLowerChurch => KeyItem.SecretsMapOfLowerChurch,
                KeyItem.MapOfSky => KeyItem.SecretsMapOfSky,
                KeyItem.MapOfSpillways => KeyItem.SecretsMapOfSpillways,
                _ => KeyItem.MapOfChurchElevator,
            };
            bool active = PlayerData.HasItem(secretsMap) || PlayerData.HasItem(KeyItem.MapOfChurchElevator);

            if (s_addCollectables)
            {
                var group = __instance.GetComponent<MapUICollectablesGroup>();
                if (group != null)
                {
                    group.SpriteGroup!.SetActive(active);
                }
                else if (active)
                {
                    GameObject groupObj = new(CollectablesGroup, typeof(RectTransform));
                    groupObj.transform.SetParent(__instance.transform);

                    group = __instance.gameObject.AddComponent<MapUICollectablesGroup>();
                    group.Parent = _parent;
                    group.KeyItem = secretsMap;
                    group.SpriteGroup = groupObj;
                }
            }

            // If the secrets map is enabled, recolor Z's map marker based on whether there are uncollected items.
            if (s_zMapInfo.TryGetValue(secretsMap, out var value))
            {
                (string mapMarkerPath, KeyItem[] keyItems, Color defaultColor) = value;
                var mapMarker = __instance.transform.Find(mapMarkerPath)?.GetComponent<Image>();
                if (mapMarker is null)
                {
                    Plugin.Logger!.LogWarning($"Failed to find Z Map Marker for {secretsMap}");
                }
                else if (active)
                {
                    KeyItem[] randomizedLocations = [.. keyItems.Where(
                        ki => ZaramondusPatcher.LocationIdsByMap.TryGetValue(ki, out long locationId) &&
                            Plugin.Randomizer.TryPeekLocation(locationId, out var itemId, out var importance, out var name, out var desc)
                    )];
                    if (randomizedLocations.Length == 0 || randomizedLocations.All(
                            ki => ZaramondusPatcher.LocationIdsByMap.TryGetValue(ki, out long locationId) &&
                                CollectablePatcher.LocationSaveIdsByLocationId.TryGetValue(locationId, out string saveId) &&
                                PlayerData.Instance?.VariableSaveData.HasKey(saveId) == true))
                    {
                        mapMarker.color = defaultColor;
                    }
                    else
                    {
                        mapMarker.color = s_mapMarkerColor;
                    }
                }
                else
                {
                    mapMarker.color = defaultColor;
                }
            }
        }

        private static bool HasMap(KeyItem keyItem)
        {
            if (Plugin.Randomizer is null) return PlayerData.HasItem(keyItem);

            // With the randomizer, the base map is sufficient to show secret rooms as well.
            // MapOfGreatLoom is sufficient to show all rooms.
            var baseMap = keyItem switch
            {
                KeyItem.SecretsMapOfTunnels => KeyItem.MapOfTunnels,
                KeyItem.SecretsMapOfSurface => KeyItem.MapOfSurface,
                KeyItem.SecretsMapOfLake => KeyItem.MapOfLake,
                KeyItem.SecretsMapOfUpperChurch => KeyItem.MapOfUpperChurch,
                KeyItem.SecretsMapOfLowerChurch => KeyItem.MapOfLowerChurch,
                KeyItem.SecretsMapOfSky => KeyItem.MapOfSky,
                KeyItem.SecretsMapOfSpillways => KeyItem.MapOfSpillways,
                _ => keyItem,
            };
            return PlayerData.HasItem(baseMap) || PlayerData.HasItem(KeyItem.MapOfGreatLoom);
        }
    }

    /// <summary>
    /// Updates TryGetMapForType to succeed for all KeyItem types supported by the randomizer.
    /// </summary>
    [HarmonyPatch]
    public static class MapCollectableMarker_TryGetMapForType_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(MapCollectableMarker)), nameof(MapCollectableMarker.TryGetMapForType));
        }

        static bool Prefix(KeyItem _type, ref KeyItem _map, ref bool __result)
        {
            if (Plugin.Randomizer is null) return true;

            if (CollectablePatcher.AllKeyItems.Contains(_type))
            {
                _map = KeyItem.MapOfChurchElevator;
                __result = true;
            }
            else
            {
                _map = KeyItem.None;
                __result = false;
            }
            return false;
        }
    }

    /// <summary>
    /// Shows collectable map markers when the region's secrets map is obtained.
    /// </summary>
    [HarmonyPatch]
    public static class MapCollectableMarker_shouldShow_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(MapCollectableMarker)), "shouldShow");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(true,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(PlayerData), nameof(PlayerData.HasItem))),
                new CodeMatch(OpCodes.Brtrue, name: "brtrue"),
                new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldfld))
                .ThrowIfInvalid("Failed to find PlayerData.HasItem(...)")
                .InsertAndAdvance(
                    CodeInstruction.Call(typeof(MapCollectableMarker_shouldShow_Patch), nameof(HasSecretsMap)),
                    new CodeInstruction(OpCodes.Brtrue, codeMatcher.NamedMatch("brtrue").operand),
                    new CodeInstruction(OpCodes.Ldarg_0));
            return codeMatcher.Instructions();
        }

        private static bool HasSecretsMap(Component marker)
        {
            if (Plugin.Randomizer is null) return false;

            KeyItem keyItem = marker.name switch
            {
                var n when n.Contains(" tunnels/") => KeyItem.SecretsMapOfTunnels,
                var n when n.Contains(" church/Church Main Entrance") => KeyItem.SecretsMapOfSurface,
                var n when n.Contains(" town/Town TopRight Goodie") => KeyItem.SecretsMapOfSky,
                var n when n.Contains(" town/") => KeyItem.SecretsMapOfSurface,
                var n when n.Contains(" lake/") => KeyItem.SecretsMapOfLake,
                var n when n.Contains(" sky/") => KeyItem.SecretsMapOfSky,
                var n when n.Contains(" under-lake/") => KeyItem.SecretsMapOfSpillways,
                var n when n.Contains(" church/Deck 1") => KeyItem.SecretsMapOfUpperChurch,
                var n when n.Contains(" church/Lower Chapel") => KeyItem.SecretsMapOfUpperChurch,
                var n when n.Contains(" church/Main Floor") => KeyItem.SecretsMapOfUpperChurch,
                var n when n.Contains(" church/Deck 5") => KeyItem.SecretsMapOfLowerChurch,
                var n when n.Contains(" church/Depths Anchor Node") => KeyItem.SecretsMapOfLowerChurch,
                var n when n.Contains(" church/Marrow Access") => KeyItem.SecretsMapOfLowerChurch,
                var n when n.Contains(" church/Prison Block") => KeyItem.SecretsMapOfLowerChurch,
                var n when n.Contains(" church/Very Bottom") => KeyItem.SecretsMapOfLowerChurch,
                _ => KeyItem.None,
            };
            if (keyItem == KeyItem.None)
            {
                Plugin.Logger!.LogWarning($"Failed to determine zone for {marker.name}");
            }
            return keyItem != KeyItem.None && PlayerData.HasItem(keyItem);
        }
    }

    /// <summary>
    /// Adds map markers for additional collectables.
    /// </summary>
    [HarmonyPatch(typeof(MapUI))]
    [HarmonyPatch("onBeforeEnter")]
    public static class MapUI_onBeforeEnter_Patch
    {
        private static readonly (string, long, Vector2)[] s_extraMarkers = [
            ("CalcifiedEnth lake/Nova", 0x104, new Vector2(0.45938f, 0.46004f)),
            ("CalcifiedEnth tunnels/Prototype Node", 0x132, new Vector2(0.53035f, 0.43561f)),
            ("DriedTear town/Hermit", 0x400, new Vector2(0.50122f, 0.47531f)),
            ("DriedTear town/Vos", 0x401, new Vector2(0.50168f, 0.47141f)),
            ("DriedTear church/Marrow Access", 0x402, new Vector2(0.54100f, 0.43024f)),
            ("DriedTear sky/Tetsa", 0x403, new Vector2(0.50064f, 0.50189f)),
            ($"{MyPluginInfo.PLUGIN_NAME} tunnels/Start Room", 0x600, new Vector2(0.50184f, 0.44975f)),
            ($"{MyPluginInfo.PLUGIN_NAME} tunnels/Slide Tutorial", 0x601, new Vector2(0.49168f, 0.45528f)),
            ($"{MyPluginInfo.PLUGIN_NAME} tunnels/Advanced Research", 0x602, new Vector2(0.52026f, 0.45962f)),
        ];

        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static void Prefix(RectTransform ___container, bool ___hasPopulatedMap)
        {
            if (Plugin.Randomizer is null || ___hasPopulatedMap) return;

            var prefab = ___container.GetComponentInChildren<MapCollectableMarker>();
            if (prefab == null)
            {
                Plugin.Logger!.LogWarning("Failed to find an example map marker");
                return;
            }

            // Create an inactive parent so that properties can be modified before OnEnable runs.
            GameObject inactiveParent = new();
            inactiveParent.SetActive(false);

            var mapRoomCorners = new Vector3[4];
            ___container.GetWorldCorners(mapRoomCorners);
            foreach (var (name, locationId, pos) in s_extraMarkers)
            {
                // 0x500+ locations may not be used.
                if ((locationId >= 0x500 && !Plugin.Randomizer!.TryPeekLocation(locationId, out var itemId, out var importance, out var n, out var desc)) ||
                    !CollectablePatcher.LocationSaveIdsByLocationId.TryGetValue(locationId, out string saveId))
                {
                    continue;
                }

                GameObject obj = UnityEngine.Object.Instantiate(prefab.gameObject, inactiveParent.transform);
                obj.name = $"collectable map marker ({name})";
                obj.transform.position = new Vector3(
                    Mathf.Lerp(mapRoomCorners[0].x, mapRoomCorners[2].x, pos.x),
                    Mathf.Lerp(mapRoomCorners[0].y, mapRoomCorners[1].y, pos.y),
                    0f);
                obj.GetComponent<MapCollectableMarker>().CollectableFullSaveID = saveId;
                obj.transform.SetParent(prefab.transform.parent, true);
                obj.transform.localScale = new Vector3(1f, 1f, 1f);
            }

            UnityEngine.Object.Destroy(inactiveParent);
        }
    }

    /// <summary>
    /// Shows plinth markers until collected.
    /// </summary>
    [HarmonyPatch]
    public static class MapPlinthMarker_OnEnable_Patch
    {
        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName(nameof(MapPlinthMarker)), "OnEnable");
        }

        static bool Prefix(string ___PlinthFullSaveID, Image ___image, Image ___silverImage, Image ___goldImage)
        {
            if (Plugin.Randomizer is null) return true;

            ___image.enabled = PlayerData.Instance?.VariableSaveData.GetBool(___PlinthFullSaveID, false) == false && (
                PlayerData.HasItem(KeyItem.MapOfChurchElevator) ||
                (TryGetSecretsMap(___PlinthFullSaveID, out KeyItem map) && PlayerData.HasItem(map)) ||
                MapCollectableMarker.HasBeenSeen(___PlinthFullSaveID));
            ___image.color = s_mapMarkerColor;
            ___silverImage.enabled = false;
            ___goldImage.enabled = false;
            return false;
        }

        private static bool TryGetSecretsMap(string saveId, out KeyItem keyItem)
        {
            keyItem = saveId switch
            {
                var s when s.StartsWith("/Blue Platforming Section") => KeyItem.SecretsMapOfTunnels,
                var s when s.StartsWith("/No-Glaive-To-Warp Path") => KeyItem.SecretsMapOfTunnels,
                var s when s.StartsWith("/Vault Entrance") => KeyItem.SecretsMapOfTunnels,
                var s when s.StartsWith("/Lake") => KeyItem.SecretsMapOfLake,
                var s when s.StartsWith("/Outskirts") => KeyItem.SecretsMapOfSurface,
                var s when s.StartsWith("/Deck 1") => KeyItem.SecretsMapOfUpperChurch,
                var s when s.StartsWith("/Deck 5") => KeyItem.SecretsMapOfLowerChurch,
                var s when s.StartsWith("/Marrow Access") => KeyItem.SecretsMapOfLowerChurch,
                var s when s.StartsWith("/Prison Block") => KeyItem.SecretsMapOfLowerChurch,
                var s when s.StartsWith("/Old Start") => KeyItem.SecretsMapOfSpillways,
                var s when s.StartsWith("/Underlake") => KeyItem.SecretsMapOfSpillways,
                var s when s.StartsWith("/Approach Timed Branch") => KeyItem.SecretsMapOfSky,
                var s when s.StartsWith("/Sky") => KeyItem.SecretsMapOfSky,
                var s when s.StartsWith("/Tree Hopping") => KeyItem.SecretsMapOfSky,
                _ => KeyItem.None,
            };
            return keyItem != KeyItem.None;
        }
    }

    /// <summary>
    /// Records when a TimeTrialPlinth has been seen.
    /// </summary>
    // Heavily based on the implementation for Collectables.
    [HarmonyPatch(typeof(TimeTrialPlinth))]
    [HarmonyPatch("OnEnable")]
    public class TimeTrialPlinth_OnEnable_Patch
    {
        private static readonly WaitForSeconds s_wait = new(0.25f);
        private static readonly AccessTools.FieldRef<TimeTrialPlinth, Transform> s_plinthToSlamRef =
            AccessTools.FieldRefAccess<TimeTrialPlinth, Transform>("plinthToSlam");

        static bool Prepare()
        {
            return Version.TryParse(Application.version, out Version v) && v >= new Version(1, 1);
        }

        static void Postfix(TimeTrialPlinth __instance)
        {
            if (Plugin.Randomizer is null) return;
            __instance.StartCoroutine(WaitToBeSeen(__instance));
        }

        private static IEnumerator WaitToBeSeen(TimeTrialPlinth plinth)
        {
            if (!SimpleSaveable.TryGetSaveID(plinth.gameObject, out string saveId)) yield break;
            while (!GameManager.LoopHasStarted) yield return s_wait;
            if (MapCollectableMarker.HasBeenSeen(saveId)) yield break;
            Vector3 position = s_plinthToSlamRef(plinth).position;
            for (int checksInARow = 0; checksInARow < 2; checksInARow = IsVisibleToPlayer(position) ? (checksInARow + 1) : 0)
            {
                yield return s_wait;
            }
            MapCollectableMarker.SetSeen(saveId);
        }

        private static bool IsVisibleToPlayer(Vector3 pos)
        {
            if (!GameManager.LoopHasStarted || geode.BScreenFade.ScreenCovered || pos == null) return false;
            Vector3 viewportPoint = CameraManager.Main.WorldToViewportPoint(pos);
            if (0.02f <= viewportPoint.x && viewportPoint.x <= 0.98f &&
                0.02f <= viewportPoint.y && viewportPoint.y <= 0.98f)
            {
                return !SecretAreaTrigger.IsPositionHidden(pos);
            }
            return false;
        }
    }
}
