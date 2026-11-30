// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EchoWeaverAP.Randomizer;

public class Plandomizer : IRandomizer
{
    public bool Initialized => _gameData != null;
    public event Action OnInitialized { add { } remove { } }
    public event Action<long> OnLocationCheckedRemotely { add { } remove { } }

    private readonly GameData _gameData;

    public Plandomizer()
    {
        try
        {
            string json = Assembly.GetExecutingAssembly()
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "PlandomizerData")?.Value
                ?? throw new InvalidOperationException("Could not find PlandomizerData");
            var data = JsonConvert.DeserializeObject<Dictionary<string, JToken>>(json);
            var slotData = data["SlotData"].ToObject<Dictionary<string, object>>();
            var scoutedLocations = data["Locations"].ToObject<Dictionary<long, long>>().ToDictionary(
                e => e.Key,
                e => (ItemId: e.Value, Importance: ItemImportance.Useful, Description: (string)null)
            );
            _gameData = new GameData(string.Empty, 0, slotData, scoutedLocations);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Failed to load Plandomizer data: {e}");
            _gameData = null;
        }
    }

    public void MarkLocationChecked(long locationId) { }

    public bool TryReceiveItem(ref int token, out long itemId, out long? locationId)
    {
        itemId = default;
        locationId = default;
        return false;
    }

    public bool TryPeekLocation(long locationId, out long itemId, out ItemImportance importance, out string description)
    {
        if (_gameData?.ScoutedLocations.TryGetValue(locationId, out var result) == true)
        {
            itemId = result.ItemId;
            importance = result.Importance;
            description = result.Description;
            return true;
        }

        itemId = default;
        importance = default;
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

        passcodes = default;
        buttons = default;
        return false;
    }

    public bool TryGetFrequencyCode(int index, out int[] code)
    {
        if (index < _gameData?.Frequencies.Length)
        {
            code = _gameData.Frequencies[index];
            return true;
        }

        code = default;
        return false;
    }

    public void SetGoalAchieved(Goal goal)
    {
        if (goal == _gameData?.Goal)
        {
            Plugin.Logger.LogInfo("Game goal completed!");
        }
    }

    public void Reset() { }
}
