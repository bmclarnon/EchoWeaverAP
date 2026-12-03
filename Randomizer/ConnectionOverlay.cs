// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoWeaverAP.Randomizer;

/// <summary>
/// Displays a GUI for connecting to the Archipelago server.
/// </summary>
class ConnectionOverlay : MonoBehaviour
{
    private const string ServerAddressInputName = "ServerAddressInput";
    private const string UserInputName = "UserInput";
    private const string PasswordInputName = "PasswordInput";
    private static readonly HashSet<string> TextFieldNames = [ServerAddressInputName, UserInputName, PasswordInputName];

    internal ArchipelagoRandomizer? Randomizer { get; set; }

    private ConfigEntry<string>? _serverAddress;
    private ConfigEntry<string>? _user;
    private ConfigEntry<string>? _password;
    private ConfigEntry<bool>? _enableDeathLink;
    private bool _showWindow = true;
    private bool _connectedLastFrame;

    private float _alpha = 1f;
    private Coroutine? _hideCoroutine;

    private void Start()
    {
        var config = GetComponent<Plugin>().Config;
        _serverAddress = config.Bind("Archipelago", "ServerAddress", "archipelago.gg:38281", "The address of the Archipelago server");
        _user = config.Bind("Archipelago", "SlotName", "Player", "The player name of the game slot");
        _password = config.Bind("Archipelago", "Password", "", "The Archipelago server password");
        _enableDeathLink = config.Bind("DeathLink", "Enabled", false, "Whether to enable Death Link");
    }

    private void Update()
    {
        if (Keyboard.current.f8Key.wasPressedThisFrame)
        {
            _showWindow = !_showWindow || _alpha != 1f;
            CancelFade();
        }

        // Automatically show or hide the window when the connection status changes.
        bool connectedThisFrame = Randomizer?.Connected == true;
        if (connectedThisFrame != _connectedLastFrame)
        {
            if (connectedThisFrame)
            {
                _hideCoroutine ??= StartCoroutine(FadeOut());
            }
            else
            {
                _showWindow = true;
                CancelFade();
            }
            _connectedLastFrame = connectedThisFrame;
        }
    }

    private void OnGUI()
    {
        if (Randomizer == null || _serverAddress == null || _user == null || _password == null || _enableDeathLink == null) return;

        bool textFieldHasFocus = false;
        if (_showWindow)
        {
            textFieldHasFocus = TextFieldNames.Contains(GUI.GetNameOfFocusedControl());

            var defaultColor = GUI.color;
            GUI.color = defaultColor.AlphaMultiplied(_alpha);

            GUI.Box(new Rect(10, 10, 300, 150), "Archipelago Connection (F8 to Hide)");

            GUI.Label(new Rect(20, 40, 80, 20), "Server:");
            GUI.SetNextControlName(ServerAddressInputName);
            _serverAddress.Value = GUI.TextField(new Rect(100, 40, 200, 20), _serverAddress.Value);

            GUI.Label(new Rect(20, 65, 80, 20), "Slot Name:");
            GUI.SetNextControlName(UserInputName);
            _user.Value = GUI.TextField(new Rect(100, 65, 200, 20), _user.Value);

            GUI.Label(new Rect(20, 90, 80, 20), "Password:");
            GUI.SetNextControlName(PasswordInputName);
            _password.Value = GUI.PasswordField(new Rect(100, 90, 200, 20), _password.Value, '●');

            Randomizer.EnableDeathLink = _enableDeathLink.Value = GUI.Toggle(new Rect(20, 125, 150, 25), _enableDeathLink.Value, " Death Link");
            if (Randomizer.Connected != true)
            {
                if (GUI.Button(new Rect(190, 125, 110, 25), "Connect"))
                {
                    Randomizer.Connect(_serverAddress.Value, _user.Value, _password.Value);
                }
            }
            else
            {
                if (GUI.Button(new Rect(190, 125, 110, 25), "Disconnect"))
                {
                    Randomizer.Disconnect();
                }
            }

            GUI.color = defaultColor;
        }

        // Prevent key pressed from also reaching the game.
        if (textFieldHasFocus && Keyboard.current?.enabled == true)
        {
            InputSystem.DisableDevice(Keyboard.current);
        }
        else if (!textFieldHasFocus && Keyboard.current?.enabled == false)
        {
            InputSystem.EnableDevice(Keyboard.current);
        }
    }

    private IEnumerator FadeOut()
    {
        const float FadeDuration = 0.4f;

        yield return new WaitForSecondsRealtime(1f);

        float startAlpha = _alpha;
        float elapsed = 0f;
        while (elapsed < FadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            _alpha = Mathf.SmoothStep(startAlpha, 0f, elapsed / FadeDuration);
            yield return null;
        }

        _showWindow = false;
        _alpha = 1f;
        _hideCoroutine = null;
    }

    private void CancelFade()
    {
        if (_hideCoroutine != null)
        {
            StopCoroutine(_hideCoroutine);
            _hideCoroutine = null;
            _alpha = 1f;
        }
    }
}
