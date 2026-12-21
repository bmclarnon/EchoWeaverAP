// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements.Collections;

namespace EchoWeaverAP.Randomizer;

class GameData(string roomSeed, int slot, Dictionary<string, object?> slotData, Dictionary<long, (long ItemId, ItemImportance Importance, string? Name, string? Description)> scoutedLocations)
{
    /// <summary>
    /// The Archipelago room seed, for preventing using an existing save with a new seed.
    /// </summary>
    public string RoomSeed = roomSeed;

    /// <summary>
    /// The player slot number, for preventing using an existing save with a new slot.
    /// </summary>
    public int Slot = slot;

    /// <summary>
    /// The slot data received from the server on the first connection.
    /// </summary>
    public ReadOnlyDictionary<string, object?> SlotData = new(slotData);

    /// <summary>
    /// The items in each location.
    /// </summary>
    public ReadOnlyDictionary<long, (long ItemId, ItemImportance Importance, string? Name, string? Description)> ScoutedLocations = new(scoutedLocations);

    /// <summary>
    /// Locations that were first checked locally.
    /// </summary>
    public HashSet<long> LocallyCheckedLocations = [];

    /// <summary>
    /// Locations that were first checked remotely.
    /// </summary>
    public HashSet<long> RemotelyCheckedLocations = [];

    /// <summary>
    /// Whether the game goal has been achieved.
    /// </summary>
    public bool GoalAchieved = false;

    /// <summary>
    /// The game's goal.
    /// </summary>
    [JsonIgnore]
    public Goal Goal { get { return (Goal)GetSetting("goal", (int)Goal.BreakTheCycle); } }

    [JsonIgnore]
    private int? _seedHuntGoal;

    /// <summary>
    /// The number of seeds that must be found to complete the SeedHunt goal, or 0 if disabled.
    /// </summary>
    [JsonIgnore]
    public int SeedHuntGoal
    {
        get
        {
            _seedHuntGoal ??= GetSetting("seedHuntGoal", 0);
            return _seedHuntGoal.Value;
        }
    }

    [JsonIgnore]
    private Dictionary<KeypadInstance, (List<int>[], (Digit, D8Symmetry)[])>? _keypads;

    /// <summary>
    /// Randomized keypad solutions.
    /// </summary>
    [JsonIgnore]
    public Dictionary<KeypadInstance, (List<int>[] Passcodes, (Digit Digit, D8Symmetry Symmetry)[] Buttons)> Keypads
    {
        get
        {
            if (_keypads == null && GetSetting<object>("keypads", null) is JToken t)
            {
                JsonSerializer serializer = new();
                serializer.Converters.Add(new TupleConverter());
                _keypads = t.ToObject<Dictionary<KeypadInstance, (List<int>[], (Digit, D8Symmetry)[])>>(serializer);
            }
            return _keypads ?? [];
        }
    }

    [JsonIgnore]
    private int[][]? _frequencies;

    /// <summary>
    /// Randomized frequency solutions for Tetsa's lab.
    /// </summary>
    [JsonIgnore]
    public int[][] Frequencies
    {
        get
        {
            if (_frequencies == null && GetSetting<object>("frequencies", null) is JToken t)
            {
                _frequencies = t.ToObject<int[][]>();
            }
            return _frequencies ?? [];
        }
    }

    [JsonIgnore]
    private int[]? _pumphouseCode;

    /// <summary>
    /// Randomized pipe solution for the Pumphouse.
    /// </summary>
    [JsonIgnore]
    public int[] PumphouseCode
    {
        get
        {
            if (_pumphouseCode == null && GetSetting<object>("pumphouse", null) is JToken t)
            {
                _pumphouseCode = t.ToObject<int[]>();
            }
            return _pumphouseCode ?? [];
        }
    }

    [JsonIgnore]
    private (WarpBook, WarpDestination)[]? _warpBooks;

    /// <summary>
    /// Randomized destinations for warp books.
    /// </summary>
    [JsonIgnore]
    public (WarpBook book, WarpDestination dest)[] WarpBooks
    {
        get
        {
            if (_warpBooks == null && GetSetting<object>("warpBooks", null) is JToken t)
            {
                JsonSerializer serializer = new();
                serializer.Converters.Add(new TupleConverter());
                _warpBooks = t.ToObject<(WarpBook, WarpDestination)[]>(serializer);
            }
            return _warpBooks ?? [];
        }
    }

    [JsonIgnore]
    private WarpPipe[]? _warpPipes;

    /// <summary>
    /// Randomized pairings of glaive pipe openings.
    /// </summary>
    [JsonIgnore]
    public WarpPipe[] WarpPipes
    {
        get
        {
            if (_warpPipes == null && GetSetting<object>("glaivePipes", null) is JToken t)
            {
                _warpPipes = t.ToObject<WarpPipe[]>();
            }
            return _warpPipes ?? [];
        }
    }

    [JsonIgnore]
    private float? _damageMultiplier;

    /// <summary>
    /// A multiplier for damage received by the player.
    /// </summary>
    [JsonIgnore]
    public float DamageMultiplier
    {
        get
        {
            _damageMultiplier ??= GetSetting("damageMultiplier", 1f);
            return _damageMultiplier.Value;
        }
    }

    private T? GetSetting<T>(string key, T? dflt)
    {
        object? value = SlotData.Get(key);
        if (value is T t) return t;
        if (value is IConvertible)
        {
            try
            {
                return (T)Convert.ChangeType(value, typeof(T));
            }
            catch (Exception) { }
        }
        return dflt;
    }

    private class TupleConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return typeof(ITuple).IsAssignableFrom(objectType);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            JArray array = JArray.Load(reader);
            Type[] genericArgs = objectType.GetGenericArguments();
            if (array.Count != genericArgs.Length)
                throw new JsonSerializationException($"Tuple expects {genericArgs.Length} items, but JSON array contained {array.Count} items");

            object?[] values = new object[genericArgs.Length];
            for (int i = 0; i < genericArgs.Length; ++i)
            {
                values[i] = array[i]?.ToObject(genericArgs[i], serializer);
            }
            return Activator.CreateInstance(objectType, values);
        }

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            throw new NotImplementedException();
        }

        public override bool CanWrite => false;
    }
}
