using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace ARLaserTag.Network
{
    public struct DiscoveredSession
    {
        public string SessionCode;
        public string HostName;
        public string HostIp;
        public ushort Port;
        public int PlayerCount;
        public float LastSeenTime;
    }

    /// <summary>
    /// Lightweight UDP LAN discovery service for local Wi-Fi / Hotspot multiplayer.
    /// Allows the Host to advertise a short 4-character Session Code and Clients to resolve it
    /// automatically without external cloud credentials or manual IP entry.
    /// </summary>
    public class LanSessionDiscovery : MonoBehaviour
    {
        public const int DiscoveryPort = 47777;
        private const string MagicHeader = "ARLT_V1";
        private const float BroadcastIntervalSeconds = 0.75f;
        private const float SessionExpirySeconds = 4.5f;

        public IReadOnlyList<DiscoveredSession> DiscoveredSessions => _sessions;
        public event Action OnSessionsUpdated;

        private readonly List<DiscoveredSession> _sessions = new List<DiscoveredSession>();
        private readonly object _queueLock = new object();
        private readonly Queue<DiscoveredSession> _incomingQueue = new Queue<DiscoveredSession>();

        private UdpClient _broadcastClient;
        private UdpClient _listenClient;
        private bool _isBroadcasting;
        private bool _isListening;
        private float _nextBroadcastTime;

        private string _hostCode;
        private string _hostName;
        private ushort _hostGamePort;
        private Func<int> _playerCountProvider;

        private void Update()
        {
            if (_isBroadcasting && Time.unscaledTime >= _nextBroadcastTime)
            {
                _nextBroadcastTime = Time.unscaledTime + BroadcastIntervalSeconds;
                SendBroadcastPacket();
            }

            bool changed = false;

            lock (_queueLock)
            {
                while (_incomingQueue.Count > 0)
                {
                    DiscoveredSession incoming = _incomingQueue.Dequeue();
                    incoming.LastSeenTime = Time.unscaledTime;
                    UpsertSession(incoming);
                    changed = true;
                }
            }

            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime - _sessions[i].LastSeenTime > SessionExpirySeconds)
                {
                    _sessions.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
            {
                OnSessionsUpdated?.Invoke();
            }
        }

        private void OnDestroy()
        {
            StopAllDiscovery();
        }

        public void StartBroadcasting(string sessionCode, string hostName, ushort gamePort, Func<int> playerCountProvider)
        {
            StopBroadcasting();

            _hostCode = sessionCode;
            _hostName = string.IsNullOrWhiteSpace(hostName) ? "Hôte" : hostName.Replace("|", "");
            _hostGamePort = gamePort;
            _playerCountProvider = playerCountProvider;

            try
            {
                _broadcastClient = new UdpClient();
                _broadcastClient.EnableBroadcast = true;
                _isBroadcasting = true;
                _nextBroadcastTime = 0f;
                Debug.Log($"[LanSessionDiscovery] Broadcasting session '{_hostCode}' on UDP:{DiscoveryPort}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanSessionDiscovery] Failed to start UDP broadcast: {ex.Message}");
            }
        }

        public void StopBroadcasting()
        {
            _isBroadcasting = false;
            if (_broadcastClient != null)
            {
                try { _broadcastClient.Close(); } catch { }
                _broadcastClient = null;
            }
        }

        public void StartListening()
        {
            if (_isListening)
            {
                return;
            }

            try
            {
                _listenClient = new UdpClient();
                _listenClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenClient.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _listenClient.EnableBroadcast = true;
                _isListening = true;
                _listenClient.BeginReceive(OnUdpReceive, null);
                Debug.Log($"[LanSessionDiscovery] Listening for LAN sessions on UDP:{DiscoveryPort}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanSessionDiscovery] Failed to start UDP listener: {ex.Message}");
            }
        }

        public void StopListening()
        {
            _isListening = false;
            if (_listenClient != null)
            {
                try { _listenClient.Close(); } catch { }
                _listenClient = null;
            }

            _sessions.Clear();
        }

        public void StopAllDiscovery()
        {
            StopBroadcasting();
            StopListening();
        }

        public bool TryFindByCode(string code, out DiscoveredSession found)
        {
            if (!string.IsNullOrWhiteSpace(code))
            {
                string normalized = code.Trim().ToUpperInvariant();
                for (int i = 0; i < _sessions.Count; i++)
                {
                    if (string.Equals(_sessions[i].SessionCode, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        found = _sessions[i];
                        return true;
                    }
                }
            }

            found = default;
            return false;
        }

        public static string GetLocalIPv4Address()
        {
            try
            {
                string fallback = "127.0.0.1";
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        string addr = ip.Address.ToString();
                        if (addr.StartsWith("127.") || addr.StartsWith("169.254."))
                        {
                            continue;
                        }

                        // Prefer Wi-Fi / LAN private subnet ranges
                        if (addr.StartsWith("192.168.") || addr.StartsWith("10.") || addr.StartsWith("172."))
                        {
                            return addr;
                        }

                        fallback = addr;
                    }
                }

                return fallback;
            }
            catch
            {
                return "127.0.0.1";
            }
        }

        private void SendBroadcastPacket()
        {
            if (_broadcastClient == null)
            {
                return;
            }

            int players = _playerCountProvider != null ? _playerCountProvider() : 1;
            string payload = $"{MagicHeader}|{_hostCode}|{_hostName}|{_hostGamePort}|{players}";
            byte[] bytes = Encoding.UTF8.GetBytes(payload);

            try
            {
                _broadcastClient.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));

                // Also send directed subnet broadcast (helps on certain Android hotspots)
                string localIp = GetLocalIPv4Address();
                if (IPAddress.TryParse(localIp, out IPAddress parsed))
                {
                    byte[] ipBytes = parsed.GetAddressBytes();
                    if (ipBytes.Length == 4)
                    {
                        ipBytes[3] = 255;
                        _broadcastClient.Send(bytes, bytes.Length, new IPEndPoint(new IPAddress(ipBytes), DiscoveryPort));
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanSessionDiscovery] Broadcast error: {ex.Message}");
            }
        }

        private void OnUdpReceive(IAsyncResult ar)
        {
            if (!_isListening || _listenClient == null)
            {
                return;
            }

            try
            {
                IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
                byte[] received = _listenClient.EndReceive(ar, ref remoteEndPoint);
                string message = Encoding.UTF8.GetString(received);
                ParsePacket(message, remoteEndPoint.Address.ToString());
            }
            catch
            {
                // Socket closed or transient receive error
            }

            if (_isListening && _listenClient != null)
            {
                try
                {
                    _listenClient.BeginReceive(OnUdpReceive, null);
                }
                catch { }
            }
        }

        private void ParsePacket(string message, string senderIp)
        {
            string[] parts = message.Split('|');
            if (parts.Length < 5 || parts[0] != MagicHeader)
            {
                return;
            }

            if (!ushort.TryParse(parts[3], out ushort port))
            {
                port = 7777;
            }

            if (!int.TryParse(parts[4], out int playerCount))
            {
                playerCount = 1;
            }

            var session = new DiscoveredSession
            {
                SessionCode = parts[1].Trim().ToUpperInvariant(),
                HostName = parts[2].Trim(),
                HostIp = senderIp,
                Port = port,
                PlayerCount = playerCount
            };

            lock (_queueLock)
            {
                _incomingQueue.Enqueue(session);
            }
        }

        private void UpsertSession(DiscoveredSession incoming)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (_sessions[i].SessionCode == incoming.SessionCode && _sessions[i].HostIp == incoming.HostIp)
                {
                    _sessions[i] = incoming;
                    return;
                }
            }

            _sessions.Add(incoming);
        }
    }
}
