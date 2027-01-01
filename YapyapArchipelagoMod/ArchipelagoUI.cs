using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace YapyapArchipelagoMod;

/// <summary>
/// Runtime IMGUI connection panel for the Archipelago client. Toggle with F8.
/// Works with both the new Input System and the legacy Input Manager.
/// </summary>
public sealed class ArchipelagoUI : MonoBehaviour
{
    private const int WindowId = 0x0A9A;
    private const int MaxLogLines = 100;

    private readonly ConcurrentQueue<string> _pendingLines = new();
    private readonly List<string> _logLines = new();
    private Vector2 _logScroll;

    private Rect _windowRect = new(40f, 40f, 440f, 380f);
    private bool _visible = true;
    private bool _initialized;
    private string _host = "localhost";
    private string _port = "38281";
    private string _slotName = "Player";
    private string _password = string.Empty;
    private bool _archipelagoEnabled = true;
    private ArchipelagoRole _role = ArchipelagoRole.HostOrSolo;

    private YapyapArchipelagoPlugin Plugin => YapyapArchipelagoPlugin.Instance;

    private void Start()
    {
        YapyapArchipelagoPlugin plugin = Plugin;
        if (plugin != null)
        {
            _host = plugin.ConfiguredHost;
            _port = plugin.ConfiguredPort.ToString();
            _slotName = plugin.ConfiguredSlotName;
            _password = plugin.ConfiguredPassword ?? string.Empty;
            _archipelagoEnabled = plugin.ArchipelagoEnabled;
            _role = plugin.Role;
            plugin.Client.OnStatus += HandleStatus;
            plugin.Client.OnConnectedChanged += HandleConnectedChanged;
            plugin.OnEndpointAutoFilled += HandleEndpointAutoFilled;
        }

        _initialized = true;
    }

    private void OnDestroy()
    {
        YapyapArchipelagoPlugin plugin = Plugin;
        if (plugin != null && _initialized)
        {
            plugin.OnEndpointAutoFilled -= HandleEndpointAutoFilled;
            if (plugin.Client != null)
            {
                plugin.Client.OnStatus -= HandleStatus;
                plugin.Client.OnConnectedChanged -= HandleConnectedChanged;
            }
        }
    }

    private void HandleEndpointAutoFilled(string host, int port, string slotName)
    {
        _host = host ?? string.Empty;
        _port = port.ToString();
        if (!string.IsNullOrWhiteSpace(slotName))
        {
            _slotName = slotName;
        }
    }

    private void Update()
    {
        if (WasF8PressedThisFrame())
        {
            _visible = !_visible;
        }

        YapyapArchipelagoPlugin plugin = Plugin;
        if (plugin != null)
        {
            // Keep the UI in sync with automatic role changes (co-op host/client).
            _archipelagoEnabled = plugin.ArchipelagoEnabled;
            _role = plugin.Role;
        }

        while (_pendingLines.TryDequeue(out string line))
        {
            _logLines.Add(line);
            if (_logLines.Count > MaxLogLines)
            {
                _logLines.RemoveAt(0);
            }

            _logScroll.y = float.MaxValue;
        }
    }

    private static bool WasF8PressedThisFrame()
    {
        bool pressed = false;

        try
        {
            // New Input System (used by YAPYAP).
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
            {
                pressed = true;
            }
        }
        catch
        {
            // Input System may be unavailable; fall back to legacy input below.
        }

        try
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                pressed = true;
            }
        }
        catch (InvalidOperationException)
        {
            // Legacy Input Manager is disabled; new Input System check above still applies.
        }
        catch
        {
            // Ignore any other input backend errors.
        }

        return pressed;
    }

    private void HandleStatus(string message)
    {
        if (!string.IsNullOrEmpty(message))
        {
            _pendingLines.Enqueue(message);
        }
    }

    private void HandleConnectedChanged(bool connected)
    {
        _pendingLines.Enqueue(connected ? "Connected to Archipelago server." : "Disconnected from Archipelago server.");
    }

    private void OnGUI()
    {
        if (!_visible)
        {
            return;
        }

        _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, "YAPYAP Archipelago (F8)");
    }

    private void DrawWindow(int windowId)
    {
        YapyapArchipelagoPlugin plugin = Plugin;
        if (plugin == null)
        {
            GUILayout.Label("Plugin not initialized.");
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
            return;
        }

        bool enabled = plugin.ArchipelagoEnabled;
        bool connected = plugin.Client != null && plugin.Client.IsConnected;

        GUILayout.BeginVertical();

        bool enabledToggle = GUILayout.Toggle(enabled, "Enable Archipelago Randomizer");
        if (enabledToggle != _archipelagoEnabled)
        {
            _archipelagoEnabled = enabledToggle;
            plugin.ArchipelagoEnabled = enabledToggle;
            enabled = enabledToggle;
            connected = plugin.Client != null && plugin.Client.IsConnected;
        }

        if (!enabled)
        {
            GUILayout.Label("Status: Disabled (vanilla mode)");
        }
        else
        {
            GUILayout.Label(connected ? "Status: Connected" : "Status: Disconnected");
        }

        // Active goal progress (from slot data and in-game tracking).
        string goalProgress = GameBridge.GetGoalProgressText();
        if (!string.IsNullOrEmpty(goalProgress))
        {
            GUILayout.Label(goalProgress);
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Host", GUILayout.Width(80f));
        _host = GUILayout.TextField(_host ?? string.Empty);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Port", GUILayout.Width(80f));
        _port = GUILayout.TextField(_port ?? string.Empty);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Slot Name", GUILayout.Width(80f));
        _slotName = GUILayout.TextField(_slotName ?? string.Empty);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Password", GUILayout.Width(80f));
        _password = GUILayout.PasswordField(_password ?? string.Empty, '*');
        GUILayout.EndHorizontal();

        GUILayout.Space(4f);
        GUILayout.Label("Co-op Role");
        ArchipelagoRole selectedRole = _role;
        if (GUILayout.Toggle(
                _role == ArchipelagoRole.HostOrSolo,
                "Host / Solo (sends checks & applies all items)",
                "Button") && _role != ArchipelagoRole.HostOrSolo)
        {
            selectedRole = ArchipelagoRole.HostOrSolo;
        }
        if (GUILayout.Toggle(
                _role == ArchipelagoRole.Teammate,
                "Teammate (co-op guest - syncs voice spells & log only, won't duplicate checks)",
                "Button") && _role != ArchipelagoRole.Teammate)
        {
            selectedRole = ArchipelagoRole.Teammate;
        }
        if (selectedRole != _role)
        {
            _role = selectedRole;
            plugin.Role = selectedRole;
        }

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (!enabled)
        {
            GUILayout.Label("Archipelago disabled - connect controls are off.");
        }
        else if (connected)
        {
            if (GUILayout.Button("Disconnect"))
            {
                plugin.Disconnect();
            }
        }
        else
        {
            if (GUILayout.Button("Connect"))
            {
                int port = int.TryParse(_port, out int parsed) ? parsed : 38281;
                plugin.ConnectTo(_host, port, _slotName, _password);
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.Label("Log");

        _logScroll = GUILayout.BeginScrollView(_logScroll, GUILayout.ExpandHeight(true));
        for (int i = 0; i < _logLines.Count; i++)
        {
            GUILayout.Label(_logLines[i]);
        }
        GUILayout.EndScrollView();

        GUILayout.EndVertical();

        // Allow dragging anywhere along the title bar.
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }
}
