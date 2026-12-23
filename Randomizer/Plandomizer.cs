// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace EchoWeaverAP.Randomizer;

public class Plandomizer : IRandomizer
{
    private const string CheckedLocationsKey = $"{MyPluginInfo.PLUGIN_NAME}/Stats/CheckedLocations";

    public bool Initialized => _gameData != null && _starterItems != null;
    public event Action? OnInitialized { add { } remove { } }
    public event Action<long>? OnLocationCheckedRemotely { add { } remove { } }
    public event Action? OnGoalAchieved;
    public event Action? OnDeathLinkReceived { add { } remove { } }
    public int SeedHuntGoal => _gameData?.Goal == Goal.SeedHunt ? _gameData?.SeedHuntGoal ?? 0 : 0;
    public int CheckedLocations => PlayerData.Instance?.VariableSaveData.GetInt(CheckedLocationsKey, 0) ?? 0;
    public int TotalLocations => _gameData?.ScoutedLocations.Count ?? 0;
    public float DamageMultiplier => _gameData?.DamageMultiplier ?? 1f;
    public int[] PumphouseCode => _gameData?.PumphouseCode ?? [];
    public WarpPipe[] WarpPipes => _gameData?.WarpPipes ?? [];

    public string Seed { get; private set; } = string.Empty;
    private readonly GameData? _gameData;
    private readonly long[] _starterItems = [];

    public Plandomizer()
    {
        try
        {
            string json = Assembly.GetExecutingAssembly()
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "PlandomizerData")?.Value
                ?? throw new InvalidOperationException("Could not find PlandomizerData");
            var data = JsonConvert.DeserializeObject<Dictionary<string, JToken>>(json)
                ?? throw new InvalidOperationException("Plandomizer data is invalid");
            Seed = data["Seed"].ToObject<string>()
                ?? throw new InvalidOperationException("Seed is invalid");
            var slotData = data["SlotData"].ToObject<Dictionary<string, object?>>()
                ?? throw new InvalidOperationException("SlotData is invalid");
            var scoutedLocations = data["Locations"].ToObject<Dictionary<long, long>>()?.ToDictionary(
                e => e.Key,
                e => (ItemId: e.Value, Importance: ItemImportance.Useful, Name: (string?)null, Description: (string?)null)
            )
                ?? throw new InvalidOperationException("Locations is invalid");
            _gameData = new GameData(string.Empty, 0, slotData, scoutedLocations);
            _starterItems = data["StarterItems"].ToObject<long[]>()
                ?? throw new InvalidOperationException("StarterItems is invalid");

            UnityEngine.Object.FindAnyObjectByType<Plugin>()?.gameObject.AddComponent<PlandomizerOverlay>().Randomizer = this;
        }
        catch (Exception e)
        {
            Plugin.Logger!.LogError($"Failed to load Plandomizer data: {e}");
        }
    }

    public void MarkLocationChecked(long locationId)
    {
        if (_gameData?.ScoutedLocations.ContainsKey(locationId) == true)
        {
            PlayerData.Instance?.VariableSaveData.SetInt(
                CheckedLocationsKey, PlayerData.Instance.VariableSaveData.GetInt(CheckedLocationsKey, 0) + 1);
        }
    }

    public bool TryReceiveItem(ref int token, out long itemId, out long? locationId)
    {
        if (token < _starterItems?.Length)
        {
            itemId = _starterItems[token];
            locationId = null;
            ++token;
            return true;
        }

        itemId = default;
        locationId = default;
        return false;
    }

    public bool TryPeekLocation(long locationId, out long itemId, out ItemImportance importance, out string? name, out string? description)
    {
        if (_gameData?.ScoutedLocations.TryGetValue(locationId, out var result) == true)
        {
            itemId = result.ItemId;
            importance = result.Importance;
            name = result.Name;
            description = result.Description;
            return true;
        }

        itemId = default;
        importance = default;
        name = default;
        description = default;
        return false;
    }

    public bool TryGetKeypadInfo(KeypadInstance instance, out List<int>[] passcodes, out (Digit Digit, D8Symmetry Symmetry)[] buttons)
    {
        if (_gameData?.Keypads.TryGetValue(instance, out var result) == true)
        {
            passcodes = result.Passcodes;
            buttons = result.Buttons;
            return true;
        }

        passcodes = [];
        buttons = [];
        return false;
    }

    public bool TryGetFrequencyCode(int index, out int[] code)
    {
        if (index < _gameData?.Frequencies.Length)
        {
            code = _gameData.Frequencies[index];
            return true;
        }

        code = [];
        return false;
    }

    public bool TryGetWarpDestination(WarpBook book, out WarpDestination dest)
    {
        foreach ((WarpBook b, WarpDestination d) in _gameData?.WarpBooks ?? [])
        {
            if (b == book)
            {
                dest = d;
                return true;
            }
        }
        dest = default;
        return false;
    }

    public void SetGoalAchieved(Goal goal)
    {
        if (goal == _gameData?.Goal)
        {
            Plugin.Logger!.LogInfo("Game goal completed!");
            OnGoalAchieved?.Invoke();
        }
    }

    public void SendDeathLink(string? cause) { }

    public void Reset() { }

    /// <summary>
    /// Displays the randomizer seed on the Title screen.
    /// </summary>
    class PlandomizerOverlay : MonoBehaviour
    {
        internal Plandomizer? Randomizer { get; set; }

        private void OnGUI()
        {
            if (geode.OverlayManager.TopOverlay is TitleOverlay && Randomizer != null)
            {
                GUI.Label(new Rect(10, Screen.height - 25, 300, 20), $"Randomizer Seed: {Randomizer.Seed}");
            }
        }
    }
}
