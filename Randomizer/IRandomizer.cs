// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections.Generic;

namespace EchoWeaverAP.Randomizer;

/// <summary>
/// Interface for item randomization.
/// </summary>
public interface IRandomizer
{
    /// <summary>
    /// Value to pass to `TryReceiveItem` the first time it's called.
    /// </summary>
    const int InitialReceiveItemToken = 0;

    /// <summary>
    /// Whether the Randomizer instance is initialized and ready for the game to start.
    /// </summary>
    bool Initialized { get; }

    /// <summary>
    /// Fires when the Randomizer is initialized.
    /// </summary>
    event Action? OnInitialized;

    /// <summary>
    /// Fires when a location has been checked remotely (e.g. due to `!collect` being run on the server). Duplicate events are possible.
    /// </summary>
    event Action<long>? OnLocationCheckedRemotely;

    /// <summary>
    /// Fires when the goal has been achieved and the game is over.
    /// </summary>
    event Action? OnGoalAchieved;

    /// <summary>
    /// Fires when a DeathLink event has been received and the player should be killed.
    /// </summary>
    event Action? OnDeathLinkReceived;

    /// <summary>
    /// The number of seeds that must be found to complete the SeedHunt goal, or 0 if disabled.
    /// </summary>
    int SeedHuntGoal { get; }

    /// <summary>
    /// The number of locations checked by the player so far.
    /// </summary>
    int CheckedLocations { get; }

    /// <summary>
    /// The total number of randomized locations.
    /// </summary>
    int TotalLocations { get; }

    /// <summary>
    /// A multiplier for damage received by the player.
    /// </summary>
    float DamageMultiplier { get; }

    /// <summary>
    /// The randomized code for the Pumphouse, or empty if not randomized.
    /// </summary>
    int[] PumphouseCode { get; }

    /// <summary>
    /// The randomized pairings of glaive pipe openings (successive pairs), or empty if not shuffled.
    /// </summary>
    WarpPipe[] WarpPipes { get; }

    /// <summary>
    /// Records that a location has been checked.
    /// </summary>
    void MarkLocationChecked(long locationId);

    /// <summary>
    /// Receives the next pending item from the Archipelago server.
    /// </summary>
    bool TryReceiveItem(ref int token, out long itemId, out long? locationId);

    /// <summary>
    /// Populates the item found at a location (if randomized).
    /// </summary>
    bool TryPeekLocation(long locationId, out long itemId, out ItemImportance importance, out string? name, out string? description);

    /// <summary>
    /// Populates the randomized passcodes and buttons for a keypad.
    /// </summary>
    bool TryGetKeypadInfo(KeypadInstance instance, out List<int>[] passcodes, out (Digit Digit, D8Symmetry Symmetry)[] buttons);

    /// <summary>
    /// Populates the randomized frequency code for Tetsa's lab. index should be 0 (101), 1 (102), or 2 (103).
    /// </summary>
    bool TryGetFrequencyCode(int index, out int[] code);

    /// <summary>
    /// Populates the randomized destination for a WarpBook.
    /// </summary>
    bool TryGetWarpDestination(WarpBook book, out WarpDestination dest);

    /// <summary>
    /// Marks a goal as complete.
    /// </summary>
    void SetGoalAchieved(Goal goal);

    /// <summary>
    /// Sends a DeathLink event to other players.
    /// </summary>
    /// <param name="cause">Optional cause of the death. "{Player}" will be replaced with the player name.</param>
    void SendDeathLink(string? cause);

    /// <summary>
    /// Disconnects from the server and resets all persisted state.
    /// </summary>
    void Reset();
}