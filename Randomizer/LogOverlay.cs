// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoWeaverAP.Randomizer;

/// <summary>
/// Displays a scrolling message log in the lower right of the screen.
/// </summary>
class LogOverlay : MonoBehaviour
{
    private const int MaxQueueSize = 50;
    private const int Width = 500;
    private const int NormalHeight = 105;
    private const int FocusedHeight = 295;
    private const float NormalAlpha = 0.6f;
    private const float FocusedAlpha = 1f;
    private const string ChatInputName = "ChatInput";

    private readonly Queue<string> _incomingMessages = new();
    private readonly Queue<string> _messages = new();
    private Vector2 _scrollPosition = new(0f, Mathf.Infinity);
    private float _firstMessageHeight;
    private bool _scrolledToBottom = true;
    private string _outgoingMessage = string.Empty;
    private int _height = NormalHeight;
    private float _alpha = NormalAlpha;
    private Coroutine? _blurCoroutine;
    private Coroutine? _focusCoroutine;

    /// <summary>
    /// Invoked when the player sends a message using the text field.
    /// </summary>
    public event Action<string>? OnSendMessage;

    /// <summary>
    /// Adds a new message to the log. This method is thread-safe.
    /// </summary>
    public void LogMessage(string message)
    {
        // To ensure the number or size of UI elements doesn't change between Layout and Repaint
        // events, we queue messages for processing during Update().
        lock (_incomingMessages)
        {
            _incomingMessages.Enqueue(message);
        }
    }

    /// <summary>
    /// Clears the log.
    /// </summary>
    public void Clear()
    {
        lock (_incomingMessages)
        {
            _incomingMessages.Clear();
        }
        _messages.Clear();
    }

    private void Update()
    {
        // To simplfy scroll position updates, we only add one message per frame.
        bool messageAdded = false;
        lock (_incomingMessages)
        {
            if (_incomingMessages.Count > 0)
            {
                _messages.Enqueue(_incomingMessages.Dequeue());
                messageAdded = true;
            }
        }

        if (messageAdded)
        {
            if (_messages.Count > MaxQueueSize)
            {
                _messages.Dequeue();
                // Keep the scroll view position unchanged.
                _scrollPosition.y -= _firstMessageHeight;
            }
            if (_scrolledToBottom)
            {
                _scrollPosition.y = Mathf.Infinity;
            }
            Focus();
        }
    }

    private void OnGUI()
    {
        const int FontSize = 16;

        // Check for Enter being pressed while the chat input has focus.
        Event e = Event.current;
        bool hasFocus = GUI.GetNameOfFocusedControl() == ChatInputName;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Return && hasFocus)
        {
            e.Use();
            OnSendMessage?.Invoke(_outgoingMessage);
            _outgoingMessage = string.Empty;
            _scrollPosition.y = Mathf.Infinity;
        }

        // Update window sizing based on the current focus state.
        if (hasFocus)
        {
            Focus();
            // Prevent key pressed from also reaching the game.
            if (Keyboard.current?.enabled == true)
            {
                InputSystem.DisableDevice(Keyboard.current);
            }
        }
        else
        {
            Blur();
            if (Keyboard.current?.enabled == false)
            {
                InputSystem.EnableDevice(Keyboard.current);
            }
        }

        GUIStyle labelStyle = new(GUI.skin.label)
        {
            margin = new RectOffset(),
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            richText = true,
            fontSize = FontSize,
        };

        var defaultColor = GUI.color;
        GUI.color = defaultColor.AlphaMultiplied(_alpha);
        GUILayout.BeginArea(new Rect(Screen.width - Width - 10, Screen.height - _height - 10, Width, _height));
        GUILayout.BeginVertical();
        GUILayout.FlexibleSpace();

        if (_messages.Count > 0)
        {
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition, false, true, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar, GUI.skin.box);
            GUILayout.BeginVertical();
            bool setFirstMessageHeight = false;
            foreach (string msg in _messages)
            {
                GUILayout.Label(msg, labelStyle);
                if (Event.current.type == EventType.Repaint && !setFirstMessageHeight)
                {
                    _firstMessageHeight = GUILayoutUtility.GetLastRect().height;
                    setFirstMessageHeight = true;
                }
            }
            GUILayout.EndVertical();
            float contentHeight = GUILayoutUtility.GetLastRect().height;
            GUILayout.EndScrollView();

            if (Event.current.type == EventType.Repaint)
            {
                float viewportHeight = GUILayoutUtility.GetLastRect().height;
                _scrolledToBottom = _scrollPosition.y >= contentHeight - viewportHeight - 5;
            }
        }

        GUI.SetNextControlName(ChatInputName);
        _outgoingMessage = GUILayout.TextField(_outgoingMessage, new GUIStyle(GUI.skin.textField) { fontSize = FontSize });
        GUILayout.EndVertical();
        GUILayout.EndArea();
        GUI.color = defaultColor;
    }

    private void Blur()
    {
        if (_blurCoroutine != null || _focusCoroutine != null || _height == NormalHeight) return;
        _blurCoroutine = StartCoroutine(ChangeFocus(NormalHeight, NormalAlpha, 0.5f, 10f));
    }

    private void Focus()
    {
        if (_blurCoroutine != null)
        {
            StopCoroutine(_blurCoroutine);
            _blurCoroutine = null;
        }

        if (_focusCoroutine != null || _height == FocusedHeight) return;
        _focusCoroutine = StartCoroutine(ChangeFocus(FocusedHeight, FocusedAlpha, 0.2f));
    }

    private IEnumerator ChangeFocus(int targetHeight, float targetAlpha, float duration, float delay = 0f)
    {
        int initialHeight = _height;
        float initialAlpha = _alpha;

        if (delay > 0f)
        {
            yield return new WaitForSecondsRealtime(delay);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;

            _height = (int)Mathf.SmoothStep(initialHeight, targetHeight, t);
            _alpha = Mathf.SmoothStep(initialAlpha, targetAlpha, t);
            // Keep the window at the bottom while resizing.
            if (_scrolledToBottom)
            {
                _scrollPosition.y = Mathf.Infinity;
            }
            yield return null;
        }
        _blurCoroutine = _focusCoroutine = null;
    }
}
