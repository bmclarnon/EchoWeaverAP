// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.MessageLog.Parts;
using Archipelago.MultiClient.Net.Packets;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace EchoWeaverAP.Randomizer;

public class ArchipelagoRandomizer : IRandomizer
{
    public bool Initialized { get { return _gameData != null; } }
    public event Action? OnInitialized;
    public event Action<long>? OnLocationCheckedRemotely;
    public event Action? OnGoalAchieved;
    public event Action? OnDeathLinkReceived;
    public int SeedHuntGoal => _gameData?.Goal == Goal.SeedHunt ? _gameData?.SeedHuntGoal ?? 0 : 0;
    public int CheckedLocations => _gameData?.LocallyCheckedLocations.Union(_gameData.RemotelyCheckedLocations).Count(_gameData.ScoutedLocations.ContainsKey) ?? 0;
    public int TotalLocations => _gameData?.ScoutedLocations.Count ?? 0;
    public float DamageMultiplier => _gameData?.DamageMultiplier ?? 1f;
    public int[] PumphouseCode => _gameData?.PumphouseCode ?? [];
    public WarpPipe[] WarpPipes => _gameData?.WarpPipes ?? [];

    public bool Connected { get { return _session?.Socket.Connected == true; } }
    public bool EnableDeathLink
    {
        get; internal set
        {
            field = value;
            if (value)
            {
                _deathLinkService?.EnableDeathLink();
            }
            else
            {
                _deathLinkService?.DisableDeathLink();
            }
        }
    }

    private readonly string _savePath;
    private readonly Plugin? _plugin;
    private ArchipelagoSession? _session;
    private DeathLinkService? _deathLinkService;
    private GameData? _gameData;
    private string _server = string.Empty;
    private string _user = string.Empty;
    private string? _password;
    private bool _attemptingConnection = false;

    private bool _saveInProgress = false;
    private bool _concurrentSaveRequested = false;
    private Coroutine? _reconnectCoroutine;

    private readonly LogOverlay? _logOverlay;

    public ArchipelagoRandomizer()
    {
        _savePath = Path.Combine(Application.persistentDataPath, MyPluginInfo.PLUGIN_NAME, "archipelago.json");
        _plugin = UnityEngine.Object.FindAnyObjectByType<Plugin>();
        var enableLogOverlay = _plugin?.Config.Bind("Archipelago", "MessageOverlay", true, "Whether to display an overlay for Archipelago messages");
        if (enableLogOverlay?.Value == true)
        {
            _logOverlay = _plugin?.gameObject.AddComponent<LogOverlay>();
            _logOverlay?.OnSendMessage += OnPlayerMessage;
        }
        _plugin?.gameObject.AddComponent<ConnectionOverlay>().Randomizer = this;

        ThreadingHelper.Instance.StartAsyncInvoke(() =>
        {
            GameData? gameData = null;
            if (File.Exists(_savePath))
            {
                try
                {
                    gameData = JsonConvert.DeserializeObject<GameData>(File.ReadAllText(_savePath));
                }
                catch (Exception e)
                {
                    Plugin.Logger!.LogError($"Loading failed: {e}");
                }
            }
            return () =>
            {
                if (_gameData == null && gameData != null)
                {
                    _gameData = gameData;
                    OnInitialized?.Invoke();
                }
            };
        });
    }

    ~ArchipelagoRandomizer()
    {
        _logOverlay?.OnSendMessage -= OnPlayerMessage;
    }

    public void Connect(string server, string user, string? password = null)
    {
        if (_reconnectCoroutine != null)
        {
            _plugin?.StopCoroutine(_reconnectCoroutine);
            _reconnectCoroutine = null;
        }

        // Prevent concurrent attempts.
        if (_attemptingConnection) return;
        _attemptingConnection = true;

        string msg = $"Connecting to {server} as {user}.";
        Plugin.Logger!.LogInfo(msg);
        _logOverlay?.LogMessage(msg);

        if (Connected)
        {
            Disconnect();
        }

        _server = server;
        _user = user;
        _password = password;
        Reconnect();
    }

    private void Reconnect()
    {
        bool initialized = Initialized;
        bool enableDeathLink = EnableDeathLink;
        string server = _server;
        string user = _user;
        string? password = _password;
        ThreadingHelper.Instance.StartAsyncInvoke(() =>
        {
            var session = ArchipelagoSessionFactory.CreateSession(server);

            LoginResult result;
            try
            {
                result = session.TryConnectAndLogin(
                    "Echo Weaver",
                    user,
                    // This uses slightly more bandwidth than IncludeStartingInventory, but it is
                    // necessary for same-slot co-op.
                    ItemsHandlingFlags.AllItems,
                    version: new Version(0, 6, 8),
                    password: password,
                    tags: enableDeathLink ? ["DeathLink"] : [],
                    requestSlotData: !initialized);
            }
            catch (Exception e)
            {
                result = new LoginFailure(e.GetBaseException().Message);
            }

            if (result.Successful)
            {
                var success = (LoginSuccessful)result;
                session.Socket.ErrorReceived += OnErrorReceived;
                session.Socket.SocketClosed += OnSocketClosed;
                session.MessageLog.OnMessageReceived += OnMessageReceived;

                GameData? gameData = null;
                if (!initialized)
                {
                    var slotData = success.SlotData;

                    var scoutedLocations = session.Locations.ScoutLocationsAsync([.. session.Locations.AllLocations]).GetAwaiter().GetResult().ToDictionary(e => e.Key, e =>
                    {
                        var itemId = e.Value.Player == session.Players.ActivePlayer ? e.Value.ItemId : -1;
                        var importance = e.Value.Flags.HasFlag(ItemFlags.Advancement) ? ItemImportance.Progression : e.Value.Flags.HasFlag(ItemFlags.NeverExclude) ? ItemImportance.Useful : e.Value.Flags.HasFlag(ItemFlags.Trap) ? ItemImportance.Trap : ItemImportance.Filler;
                        var name = itemId == -1 ? e.Value.ItemDisplayName : null;
                        var description = itemId == -1 ? $"{e.Value.ItemDisplayName} from {session.Players.GetPlayerAlias(e.Value.Player)}'s world" : null;
                        return (itemId, importance, name, description);
                    });
                    gameData = new GameData(session.RoomState.Seed, session.ConnectionInfo.Slot, success.SlotData, scoutedLocations);
                }

                return () =>
                {
                    _attemptingConnection = false;
                    if (_gameData == null && gameData != null)
                    {
                        _gameData = gameData;
                        OnInitialized?.Invoke();
                    }
                    else if (_gameData?.RoomSeed != session.RoomState.Seed || _gameData?.Slot != session.ConnectionInfo.Slot)
                    {
                        string msg = "Remote game does not match local save data; consider resetting local data.";
                        Plugin.Logger!.LogWarning(msg);
                        _logOverlay?.LogMessage($"<color=red>{msg}</color>");
                        session.Socket.ErrorReceived -= OnErrorReceived;
                        session.Socket.SocketClosed -= OnSocketClosed;
                        session.MessageLog.OnMessageReceived -= OnMessageReceived;
                        session.Socket.DisconnectAsync();
                        return;
                    }
                    _session = session;
                    _session.Locations.CheckedLocationsUpdated += OnCheckedLocationsUpdated;
                    _deathLinkService = session.CreateDeathLinkService();
                    _deathLinkService?.OnDeathLinkReceived += OnDeathLinkReceivedHandler;
                    SaveAsync();

                    // Inform the server of any locations that were checked since the last sync.
                    var newCheckedLocations = _gameData.LocallyCheckedLocations.Except(session.Locations.AllLocationsChecked).ToArray();
                    if (newCheckedLocations.Length > 0)
                    {
                        _session.Locations.CompleteLocationChecksAsync(newCheckedLocations);
                    }

                    // Inform the server if the goal was achieved. There isn't an easy way to tell if this message was already sent,
                    // but duplicates should be rare.
                    if (_gameData.GoalAchieved == true)
                    {
                        _session.SetGoalAchieved();
                    }
                };
            }
            else
            {
                var failure = (LoginFailure)result;
                var msg = $"Failed to connect to {server} as {user}:\n    {string.Join("\n    ", failure.Errors)}";
                Plugin.Logger!.LogWarning($"{msg}\nErrorCodes={string.Join(", ", failure.ErrorCodes)}");
                _logOverlay?.LogMessage($"<color=red>{msg}</color>");
                return () => { _attemptingConnection = false; };
            }
        });
    }

    public void Disconnect()
    {
        _deathLinkService?.OnDeathLinkReceived -= OnDeathLinkReceivedHandler;
        _deathLinkService = null;
        _session?.Socket.DisconnectAsync();
        _session?.Locations.CheckedLocationsUpdated -= OnCheckedLocationsUpdated;
        _session?.Socket.ErrorReceived -= OnErrorReceived;
        _session?.Socket.SocketClosed -= OnSocketClosed;
        _session?.MessageLog.OnMessageReceived -= OnMessageReceived;
        _session = null;
        string msg = "Disconnected from Archipelago server.";
        Plugin.Logger!.LogInfo(msg);
        _logOverlay?.LogMessage(msg);
    }

    public void MarkLocationChecked(long locationId)
    {
        if (_gameData?.RemotelyCheckedLocations.Contains(locationId) == false &&
            _gameData?.LocallyCheckedLocations.Add(locationId) == true)
        {
            Plugin.Logger!.LogDebug($"Location {locationId} has been checked");
            SaveAsync();
            if (Connected)
            {
                _session?.Locations.CompleteLocationChecksAsync([locationId]);
            }
        }
    }

    public bool TryReceiveItem(ref int token, out long itemId, out long? locationId)
    {
        while (token < _session?.Items.Index)
        {
            var item = _session.Items.AllItemsReceived[token];
            ++token;

            // Filter out items that are being received because the local player checked the
            // location. Those items will already have been awarded (to support offline play).
            bool sameSlot = item.Player == _session?.Players.ActivePlayer;
            if (!sameSlot || _gameData?.LocallyCheckedLocations.Contains(item.LocationId) == false)
            {
                itemId = item.ItemId;
                locationId = sameSlot ? item.LocationId : null;
                return true;
            }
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
        else
        {
            itemId = default;
            importance = default;
            name = default;
            description = default;
            return false;
        }
    }

    public bool TryGetKeypadInfo(KeypadInstance instance, out List<int>[] passcodes, out (Digit Digit, D8Symmetry Symmetry)[] buttons)
    {
        if (_gameData?.Keypads.TryGetValue(instance, out var result) == true)
        {
            passcodes = result.Passcodes;
            buttons = result.Buttons;
            return true;
        }
        else
        {
            passcodes = [];
            buttons = [];
            return false;
        }
    }

    public bool TryGetFrequencyCode(int index, out int[] code)
    {
        if (index < _gameData?.Frequencies.Length)
        {
            code = _gameData.Frequencies[index];
            return true;
        }
        else
        {
            code = [];
            return false;
        }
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
            _gameData.GoalAchieved = true;
            OnGoalAchieved?.Invoke();
            _session?.SetGoalAchieved();
        }
    }

    public void SendDeathLink(string? cause)
    {
        if (EnableDeathLink && _session != null)
        {
            string player = _session.Players.ActivePlayer.Alias;
            if (cause != null)
            {
                cause = cause.Replace("{Player}", player);
            }
            Plugin.Logger!.LogInfo($"Sending DeathLink with cause={cause}");
            _deathLinkService?.SendDeathLink(new DeathLink(player, cause));
        }
    }

    public void Reset()
    {
        Plugin.Logger!.LogInfo("Resetting cached Archipelago data");
        Disconnect();
        _gameData = null;
        _logOverlay?.Clear();
        SaveAsync();
    }

    private void OnCheckedLocationsUpdated(ReadOnlyCollection<long> newCheckedLocations)
    {
        ThreadingHelper.Instance.StartSyncInvoke(() =>
        {
            bool saveNeeded = false;
            foreach (long locationId in newCheckedLocations)
            {
                if (_gameData?.LocallyCheckedLocations.Contains(locationId) == false &&
                    _gameData?.RemotelyCheckedLocations.Add(locationId) == true)
                {
                    saveNeeded = true;
                    OnLocationCheckedRemotely?.Invoke(locationId);
                }
            }
            if (saveNeeded)
            {
                SaveAsync();
                GameManager.SavePlayerData(true);
            }
        });
    }

    private void OnErrorReceived(Exception e, string message)
    {
        Plugin.Logger!.LogWarning(message);
        _logOverlay?.LogMessage($"<color=red>{message}</color>");
        if (!Connected)
        {
            _reconnectCoroutine ??= _plugin?.StartCoroutine(TryToReconnect());
        }
    }

    private void OnSocketClosed(string reason)
    {
        Plugin.Logger!.LogWarning(reason);
        _logOverlay?.LogMessage($"<color=red>Archipelago server connection closed: {reason}</color>");
        _reconnectCoroutine ??= _plugin?.StartCoroutine(TryToReconnect());
    }

    private IEnumerator TryToReconnect()
    {
        const float MinDelay = 10f;
        const float MaxDelay = 60f;
        const float ScalingFactor = 1.8f;
        const float Jitter = 0.2f;

        string msg = $"Attempting to reconnect to {_server}...";
        for (int attempt = 0; ; ++attempt)
        {
            if (_attemptingConnection) yield return null;
            if (Connected) break;

            // Use exponential backoff with jitter to prevent synchronized reconnections.
            float delay = MathF.Min(MinDelay * MathF.Pow(ScalingFactor, attempt) * UnityEngine.Random.Range(1f - Jitter, 1f + Jitter), MaxDelay);
            yield return new WaitForSecondsRealtime(delay);
            if (Connected) break;

            Plugin.Logger!.LogInfo(msg);
            _logOverlay?.LogMessage(msg);
            Reconnect();
        }
        _reconnectCoroutine = null;
    }

    private void OnMessageReceived(LogMessage message)
    {
        Plugin.Logger!.LogInfo(message.ToString());
        if (!_logOverlay) return;

        bool involvesCurrentPlayer = message.Parts.Any(p => p.Type == MessagePartType.Player && ((PlayerMessagePart)p).IsActivePlayer);

        var sb = new StringBuilder();
        if (involvesCurrentPlayer) sb.Append("<b>");
        foreach (var part in message.Parts)
        {
            bool colored = part.Color != Archipelago.MultiClient.Net.Models.Color.White && !part.IsBackgroundColor;
            if (colored)
            {
                sb.AppendFormat("<color=#{0:X2}{1:X2}{2:X2}>", part.Color.R, part.Color.G, part.Color.B);
            }

            // Prevent any '<' characters in the string from being interpreted as a rich text tag.
            sb.Append(part.Text.Replace("<", "<\u200B"));

            if (colored)
            {
                sb.Append("</color>");
            }
        }
        if (involvesCurrentPlayer) sb.Append("</b>");
        _logOverlay.LogMessage(sb.ToString());
    }

    private void OnPlayerMessage(string message)
    {
        if (message.Trim() == "/help")
        {
            _logOverlay?.LogMessage("<color=yellow>Local commands are unsupported.</color>");
        }
        else if (!Connected)
        {
            _logOverlay?.LogMessage("<color=red>Error: not connected to Archipelago server.</color>");
        }
        else
        {
            _session?.Socket.SendPacketAsync(new SayPacket() { Text = message });
        }
    }

    private void OnDeathLinkReceivedHandler(DeathLink deathLink)
    {
        string msg = deathLink.Cause ?? $"{deathLink.Source} died.";
        Plugin.Logger!.LogInfo(msg);
        _logOverlay?.LogMessage($"<color=yellow>{msg}</color>");
        ThreadingHelper.Instance.StartSyncInvoke(() => { OnDeathLinkReceived?.Invoke(); });
    }

    private void SaveAsync()
    {
        if (_saveInProgress)
        {
            _concurrentSaveRequested = true;
            return;
        }

        _saveInProgress = true;
        string? json = _gameData != null ? JsonConvert.SerializeObject(_gameData) : null;
        ThreadingHelper.Instance.StartAsyncInvoke(() =>
        {
            try
            {
                if (json == null)
                {
                    if (File.Exists(_savePath))
                    {
                        File.Delete(_savePath);
                    }
                }
                else
                {
                    string saveDir = Path.GetDirectoryName(_savePath);
                    string tempPath = Path.Combine(saveDir, Path.GetRandomFileName());
                    Directory.CreateDirectory(saveDir);
                    File.WriteAllText(tempPath, json);
                    if (File.Exists(_savePath))
                    {
                        File.Replace(tempPath, _savePath, null);
                    }
                    else
                    {
                        File.Move(tempPath, _savePath);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger!.LogError($"Saving failed: {e}");
            }

            return () =>
            {
                _saveInProgress = false;
                // If state was modified and another save was requested, save again immediately.
                if (_concurrentSaveRequested)
                {
                    _concurrentSaveRequested = false;
                    SaveAsync();
                }
            };
        });
    }
}
