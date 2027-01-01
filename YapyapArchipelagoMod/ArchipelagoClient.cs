using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace YapyapArchipelagoMod;

/// <summary>
/// Co-op role for the Archipelago client. Host/Solo sends checks and applies
/// all items; Teammate is a co-op guest that only syncs voice spells/logs and
/// never duplicates checks or applies items.
/// </summary>
public enum ArchipelagoRole
{
    HostOrSolo = 0,
    Teammate = 1,
}

/// <summary>
/// Minimal Archipelago websocket client used by the YAPYAP mod.
/// Archipelago websocket messages are JSON arrays of packet objects (JArray),
/// both inbound and outbound. Item/location ID mappings are discovered from
/// the server data package so the mod stays aligned with the Python world.
/// </summary>
public sealed class ArchipelagoClient : IDisposable
{
    private const string GameName = "YAPYAP";

    private readonly object _sync = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ConcurrentQueue<string> _pendingLocationChecksByName = new();
    private readonly HashSet<string> _pendingLocationNames = new(StringComparer.Ordinal);
    private readonly Queue<int> _pendingLocationIds = new();
    private readonly HashSet<int> _pendingLocationIdSet = new();
    private readonly HashSet<int> _sentLocationChecks = new();
    private readonly List<(int Index, int ItemId)> _pendingReceivedItems = new();

    private readonly Dictionary<string, int> _itemNameToId = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _itemIdToName = new();
    private readonly Dictionary<string, int> _locationNameToId = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _locationIdToName = new();

    private readonly Dictionary<string, object> _slotData = new(StringComparer.Ordinal);

    private ClientWebSocket _socket;
    private CancellationTokenSource _cts;
    private string _host = "localhost";
    private int _port = 38281;
    private string _slotName = "Player";
    private string _password = string.Empty;
    private string _seedName = string.Empty;
    private bool _connected;
    private ArchipelagoRole _role = ArchipelagoRole.HostOrSolo;

    public event Action<string> OnStatus;
    public event Action<string, int, int> OnItemReceived;
    public event Action<bool> OnConnectedChanged;
    public event Action<Dictionary<string, object>> OnSlotData;
    public event Action OnSessionReset;
    public event Action<string> OnSeedChanged;

    public bool IsConnected
    {
        get
        {
            ClientWebSocket socket = _socket;
            return socket != null && socket.State == WebSocketState.Open;
        }
    }

    public bool HasItemMapping => _itemIdToName.Count > 0;
    public bool HasLocationMapping => _locationNameToId.Count > 0;

    /// <summary>
    /// Co-op role. Teammate clients never send LocationChecks or goal status
    /// updates (they receive voice spell sync and log messages from the host).
    /// </summary>
    public ArchipelagoRole Role
    {
        get => _role;
        set => _role = value;
    }

    public bool IsTeammate => _role == ArchipelagoRole.Teammate;

    /// <summary>Seed name reported by the server's RoomInfo packet.</summary>
    public string SeedName => _seedName;

    /// <summary>Slot data received from the server (option values for this slot).</summary>
    public Dictionary<string, object> SlotData
    {
        get
        {
            lock (_sync)
            {
                return _slotData;
            }
        }
    }

    public void Connect(string host, int port, string slotName, string password, ArchipelagoRole role = ArchipelagoRole.HostOrSolo)
    {
        Disconnect();

        _host = string.IsNullOrWhiteSpace(host) ? "localhost" : host.Trim();
        _port = port > 0 ? port : 38281;
        _slotName = string.IsNullOrWhiteSpace(slotName) ? "Player" : slotName.Trim();
        _password = password ?? string.Empty;
        _role = role;
        _seedName = string.Empty;

        ResetSessionQueues();
        OnSessionReset?.Invoke();

        _cts = new CancellationTokenSource();
        _socket = new ClientWebSocket();
        _socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

        Status($"Connecting to {_host}:{_port} as '{_slotName}'" +
               (_role == ArchipelagoRole.Teammate ? " [teammate]..." : "..."));
        _ = Task.Run(() => RunConnectionAsync(_socket, _cts.Token));
    }

    private void ResetSessionQueues()
    {
        lock (_sync)
        {
            while (_pendingLocationChecksByName.TryDequeue(out _))
            {
            }
            _pendingLocationNames.Clear();
            _pendingLocationIds.Clear();
            _pendingLocationIdSet.Clear();
            _sentLocationChecks.Clear();
            _pendingReceivedItems.Clear();
            _slotData.Clear();
        }
    }

    public void Disconnect()
    {
        CancellationTokenSource cts = _cts;
        ClientWebSocket socket = _socket;
        _cts = null;
        _socket = null;
        _seedName = string.Empty;

        try
        {
            cts?.Cancel();
        }
        catch
        {
            // ignore cancellation errors
        }

        if (socket != null)
        {
            try
            {
                if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
                {
                    socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "disconnect", CancellationToken.None)
                        .GetAwaiter().GetResult();
                }
            }
            catch
            {
                // ignore close errors
            }

            socket.Dispose();
        }

        cts?.Dispose();
        SetConnected(false);
        OnSessionReset?.Invoke();
    }

    public void SendLocationCheck(string locationName)
    {
        if (string.IsNullOrWhiteSpace(locationName) || IsTeammate)
        {
            return;
        }

        int? id = ResolveLocationId(locationName);
        if (!id.HasValue)
        {
            // Mappings may arrive after Connected via the data package packet.
            lock (_sync)
            {
                if (_pendingLocationNames.Add(locationName))
                {
                    _pendingLocationChecksByName.Enqueue(locationName);
                }
            }
            Status($"Location '{locationName}' not in data package yet; queued.");
            return;
        }

        SendLocationId(id.Value);
    }

    public bool SendLocationId(int locationId)
    {
        if (IsTeammate)
        {
            return false;
        }

        lock (_sync)
        {
            if (_sentLocationChecks.Contains(locationId) ||
                _pendingLocationIdSet.Contains(locationId))
            {
                return false;
            }

            if (!IsConnected)
            {
                _pendingLocationIdSet.Add(locationId);
                _pendingLocationIds.Enqueue(locationId);
                return true;
            }

            _sentLocationChecks.Add(locationId);
        }

        SendLocationPacket(locationId);
        return true;
    }

    private void SendLocationPacket(int locationId)
    {
        if (IsTeammate)
        {
            return;
        }

        JObject packet = new()
        {
            ["cmd"] = "LocationChecks",
            ["locations"] = new JArray(locationId),
        };
        _ = SendJsonAsync(packet);
    }

    public string ResolveItemName(int itemId)
    {
        lock (_sync)
        {
            if (_itemIdToName.TryGetValue(itemId, out string name))
            {
                return name;
            }
        }
        return $"Item #{itemId}";
    }

    public int? ResolveLocationId(string locationName)
    {
        lock (_sync)
        {
            if (_locationNameToId.TryGetValue(locationName, out int id))
            {
                return id;
            }
        }
        return null;
    }

    public void Dispose()
    {
        Disconnect();
        _sendLock.Dispose();
    }

    private async Task RunConnectionAsync(ClientWebSocket socket, CancellationToken token)
    {
        try
        {
            Uri uri = BuildUri();
            await socket.ConnectAsync(uri, token).ConfigureAwait(false);
            Status($"Websocket connected to {uri}");

            await SendJsonAsync(BuildConnectPacket(), token).ConfigureAwait(false);

            byte[] buffer = new byte[8192];
            using MemoryStream message = new();

            while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token)
                    .ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    Status($"Server closed connection ({result.CloseStatus}).");
                    break;
                }

                message.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage)
                {
                    continue;
                }

                string text = Encoding.UTF8.GetString(message.ToArray());
                message.SetLength(0);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                try
                {
                    JToken parsed = JToken.Parse(text);
                    if (parsed is JArray packetArray)
                    {
                        foreach (JToken packetToken in packetArray)
                        {
                            if (packetToken is JObject packet)
                            {
                                HandlePacket(packet);
                            }
                        }
                    }
                    else if (parsed is JObject singlePacket)
                    {
                        // Defensive fallback for servers that send a bare object.
                        HandlePacket(singlePacket);
                    }
                }
                catch (Exception ex)
                {
                    Status($"Failed to parse packet: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // expected during disconnect
        }
        catch (Exception ex)
        {
            Status($"Connection error: {ex.Message}");
        }
        finally
        {
            SetConnected(false);
        }
    }

    private Uri BuildUri()
    {
        if (_host.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) ||
            _host.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(_host);
        }

        return new Uri($"ws://{_host}:{_port}");
    }

    private JObject BuildConnectPacket()
    {
        JObject version = new()
        {
            ["major"] = 0,
            ["minor"] = 6,
            ["build"] = 0,
            ["class"] = "Version",
        };

        return new JObject
        {
            ["cmd"] = "Connect",
            ["game"] = GameName,
            ["name"] = _slotName,
            ["uuid"] = Guid.NewGuid().ToString(),
            ["version"] = version,
            ["items_handling"] = 7, // full local items + starting inventory + own items
            ["tags"] = new JArray("AP"),
            ["password"] = _password,
        };
    }

    private void HandlePacket(JObject packet)
    {
        string cmd = packet.Value<string>("cmd") ?? string.Empty;
        switch (cmd)
        {
            case "RoomInfo":
            {
                string seed = packet.Value<string>("seed_name") ?? string.Empty;
                Status($"RoomInfo: seed={(string.IsNullOrEmpty(seed) ? "?" : seed)}");
                if (!string.Equals(seed, _seedName, StringComparison.Ordinal))
                {
                    _seedName = seed;
                    OnSeedChanged?.Invoke(seed);
                }
                break;
            }

            case "Connected":
                SetConnected(true);
                Status($"Connected: team={packet.Value<int?>("team")} slot={packet.Value<int?>("slot")}");
                if (packet["slot_data"] is JObject slotData)
                {
                    ParseSlotData(slotData);
                }
                FlushPendingLocationIds();
                _ = SendJsonAsync(new JObject
                {
                    ["cmd"] = "GetDataPackage",
                    ["games"] = new JArray(GameName),
                });
                FlushPendingLocationChecks();
                break;

            case "DataPackage":
                ApplyDataPackage(packet);
                break;

            case "ReceivedItems":
            {
                int index = packet.Value<int?>("index") ?? 0;
                JArray items = packet["items"] as JArray ?? new JArray();
                foreach (JToken token in items)
                {
                    int itemId = token.Value<int?>("item") ?? -1;
                    if (itemId < 0)
                    {
                        continue;
                    }

                    int itemIndex = index++;
                    if (HasItemMapping)
                    {
                        string itemName = ResolveItemName(itemId);
                        OnItemReceived?.Invoke(itemName, itemId, itemIndex);
                    }
                    else
                    {
                        // DataPackage can arrive after ReceivedItems; resolve
                        // names once the mapping is available.
                        lock (_sync)
                        {
                            _pendingReceivedItems.Add((itemIndex, itemId));
                        }
                    }
                }
                break;
            }

            case "PrintJSON":
                HandlePrintJson(packet);
                break;

            case "ConnectionRefused":
                JArray errors = packet["errors"] as JArray;
                Status($"Connection refused: {errors?.ToString() ?? "unknown reason"}");
                break;

            case "InvalidPacket":
                Status($"Invalid packet: {packet.Value<string>("type")} {packet.Value<string>("text")}");
                break;

            case "RoomUpdate":
                break;

            case "LocationInfo":
                break;

            default:
                Status($"Unhandled packet: {cmd}");
                break;
        }
    }

    private void ParseSlotData(JObject slotData)
    {
        // The server sends the slot data either as a single mapping of
        // option name -> value, or keyed by slot id.
        JObject data = null;
        foreach (JProperty property in slotData.Properties())
        {
            if (property.Value.Type == JTokenType.Object)
            {
                data = (JObject)property.Value;
                break;
            }
        }

        if (data == null)
        {
            data = slotData;
        }

        lock (_sync)
        {
            _slotData.Clear();
            foreach (JProperty property in data.Properties())
            {
                if (property.Value.Type == JTokenType.Integer)
                {
                    _slotData[property.Name] = Convert.ToInt32(property.Value);
                }
                else if (property.Value.Type == JTokenType.String)
                {
                    _slotData[property.Name] = property.Value.Value<string>();
                }
                else if (property.Value.Type == JTokenType.Boolean)
                {
                    _slotData[property.Name] = property.Value.Value<bool>();
                }
                else
                {
                    _slotData[property.Name] = property.Value.ToString();
                }
            }
        }

        OnSlotData?.Invoke(new Dictionary<string, object>(_slotData));
    }

    private void ApplyDataPackage(JObject packet)
    {
        JObject games = packet["data"]?["games"] as JObject;
        JObject game = games?[GameName] as JObject;
        if (game == null)
        {
            Status("DataPackage did not include YAPYAP game data.");
            return;
        }

        lock (_sync)
        {
            _itemNameToId.Clear();
            _itemIdToName.Clear();
            _locationNameToId.Clear();
            _locationIdToName.Clear();

            if (game["item_name_to_id"] is JObject itemMap)
            {
                foreach (JProperty property in itemMap.Properties())
                {
                    int id = property.Value.Value<int>();
                    _itemNameToId[property.Name] = id;
                    _itemIdToName[id] = property.Name;
                }
            }

            if (game["location_name_to_id"] is JObject locationMap)
            {
                foreach (JProperty property in locationMap.Properties())
                {
                    int id = property.Value.Value<int>();
                    _locationNameToId[property.Name] = id;
                    _locationIdToName[id] = property.Name;
                }
            }
        }

        Status($"DataPackage loaded: {_itemNameToId.Count} items, {_locationNameToId.Count} locations.");
        FlushPendingLocationChecks();
        FlushPendingReceivedItems();
    }

    private void FlushPendingLocationIds()
    {
        if (!IsConnected)
        {
            return;
        }

        List<int> ids = new();
        lock (_sync)
        {
            while (_pendingLocationIds.Count > 0)
            {
                int locationId = _pendingLocationIds.Dequeue();
                _pendingLocationIdSet.Remove(locationId);
                if (_sentLocationChecks.Add(locationId))
                {
                    ids.Add(locationId);
                }
            }
        }

        foreach (int locationId in ids)
        {
            SendLocationPacket(locationId);
        }
    }

    private void FlushPendingReceivedItems()
    {
        List<(int Index, int ItemId)> pending;
        lock (_sync)
        {
            if (_itemIdToName.Count == 0 || _pendingReceivedItems.Count == 0)
            {
                return;
            }

            pending = new List<(int Index, int ItemId)>(_pendingReceivedItems);
            _pendingReceivedItems.Clear();
        }

        foreach ((int index, int itemId) in pending)
        {
            string itemName = ResolveItemName(itemId);
            OnItemReceived?.Invoke(itemName, itemId, index);
        }
    }

    private void HandlePrintJson(JObject packet)
    {
        JToken data = packet["data"];
        if (data is JArray parts)
        {
            StringBuilder builder = new();
            foreach (JToken part in parts)
            {
                builder.Append(part.Value<string>("text") ?? string.Empty);
            }
            Status($"Server: {builder}");
        }
        else if (data is JObject obj)
        {
            Status($"Server: {obj.Value<string>("text") ?? obj.ToString()}");
        }
    }

    private void FlushPendingLocationChecks()
    {
        List<string> unresolved = new();
        while (_pendingLocationChecksByName.TryDequeue(out string locationName))
        {
            lock (_sync)
            {
                _pendingLocationNames.Remove(locationName);
            }

            int? id = ResolveLocationId(locationName);
            if (id.HasValue)
            {
                SendLocationId(id.Value);
            }
            else
            {
                unresolved.Add(locationName);
            }
        }

        lock (_sync)
        {
            foreach (string locationName in unresolved)
            {
                if (_pendingLocationNames.Add(locationName))
                {
                    _pendingLocationChecksByName.Enqueue(locationName);
                }
            }
        }
    }

    /// <summary>
    /// Send a StatusUpdate packet to the server. Status 30 (CLIENT_GOAL)
    /// tells the server the game has reached its goal.
    /// </summary>
    public void SendStatusUpdate()
    {
        if (IsTeammate)
        {
            return;
        }

        JObject packet = new()
        {
            ["cmd"] = "StatusUpdate",
            ["status"] = 30,
        };
        _ = SendJsonAsync(packet);
    }

    private async Task SendJsonAsync(JObject packet, CancellationToken token = default)
    {
        // Archipelago expects every websocket message to be a JSON array of packet objects.
        JArray outgoing = new JArray(packet);
        byte[] bytes = Encoding.UTF8.GetBytes(outgoing.ToString(Newtonsoft.Json.Formatting.None));
        await _sendLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            ClientWebSocket socket = _socket;
            if (socket == null || socket.State != WebSocketState.Open)
            {
                Status($"Dropped packet while disconnected: {packet.Value<string>("cmd")}");
                return;
            }

            await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Status($"Send error: {ex.Message}");
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private void SetConnected(bool connected)
    {
        if (_connected == connected)
        {
            return;
        }

        _connected = connected;
        OnConnectedChanged?.Invoke(connected);
    }

    private void Status(string message)
    {
        OnStatus?.Invoke(message);
    }
}
