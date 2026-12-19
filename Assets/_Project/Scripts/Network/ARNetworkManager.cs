using System;
using System.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ARLaserTag.Network
{
    /// <summary>
    /// Authoritative multiplayer session manager built on Unity Netcode for GameObjects 2.x
    /// + Unity Transport + automatic LAN Session Code discovery.
    /// Supports Host (server-authoritative), Client (join via 4-char code or direct IP), and Solo mode.
    /// </summary>
    public class ARNetworkManager : MonoBehaviour
    {
        public static ARNetworkManager Instance { get; private set; }

        private const ushort DefaultGamePort = 7777;
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const string SavedPlayerNamePrefsKey = "ARFPS_SavedPlayerName";

        [Header("References")]
        [SerializeField] private NetworkManager unityNetworkManager;
        [SerializeField] private UnityTransport unityTransport;
        [SerializeField] private LanSessionDiscovery lanDiscovery;

        public bool IsSoloMode { get; private set; }
        public bool IsMultiDuckHuntMode { get; set; }
        public DuckHunt.DuckHuntAngleMode HostDuckAngleMode { get; set; } = DuckHunt.DuckHuntAngleMode.Mode180;
        public DuckHunt.DuckHuntEnvironment HostDuckEnvironment { get; set; } = DuckHunt.DuckHuntEnvironment.Lake;
        public bool IsConnected => unityNetworkManager != null && (unityNetworkManager.IsHost || unityNetworkManager.IsClient) && unityNetworkManager.IsConnectedClient;
        public bool IsHost => unityNetworkManager != null && unityNetworkManager.IsHost;
        public string CurrentSessionCode { get; private set; } = "";
        public string LocalIpAddress { get; private set; } = "";
        public string LocalPlayerName { get; private set; } = "Joueur";

        public event Action<string> OnStatusMessage;
        public event Action OnSessionJoined;
        public event Action<string> OnSessionDisconnected;

        private bool _callbacksBound;

        private void Awake()
        {
            Instance = this;
            ResolveReferences();
            LocalIpAddress = LanSessionDiscovery.GetLocalIPv4Address();
            string savedName = PlayerPrefs.GetString(SavedPlayerNamePrefsKey, "");
            if (!string.IsNullOrWhiteSpace(savedName))
            {
                LocalPlayerName = savedName.Trim();
            }
            else
            {
                LocalPlayerName = $"Joueur_{UnityEngine.Random.Range(10, 99)}";
                PlayerPrefs.SetString(SavedPlayerNamePrefsKey, LocalPlayerName);
                PlayerPrefs.Save();
            }
        }

        private void OnEnable()
        {
            BindNetworkCallbacks();
        }

        private void OnDisable()
        {
            UnbindNetworkCallbacks();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void BeginLobbyDiscovery()
        {
            LocalIpAddress = LanSessionDiscovery.GetLocalIPv4Address();
            lanDiscovery?.StartListening();
        }

        public void SetLocalPlayerName(string playerName)
        {
            string clean = string.IsNullOrWhiteSpace(playerName) ? LocalPlayerName : playerName.Trim();
            if (string.IsNullOrWhiteSpace(clean)) clean = $"Joueur_{UnityEngine.Random.Range(10, 99)}";
            LocalPlayerName = clean.Length > 18 ? clean.Substring(0, 18) : clean;
            PlayerPrefs.SetString(SavedPlayerNamePrefsKey, LocalPlayerName);
            PlayerPrefs.Save();
        }

        public void StartSoloSession(string playerName)
        {
            ShutdownCurrentSession();
            SetLocalPlayerName(playerName);
            IsSoloMode = true;
            CurrentSessionCode = "SOLO";
            OnStatusMessage?.Invoke("Mode Solo AR actif");
            OnSessionJoined?.Invoke();
        }

        public bool StartHostSession(string playerName)
        {
            ShutdownCurrentSession();
            SetLocalPlayerName(playerName);
            IsSoloMode = false;

            if (unityNetworkManager == null || unityTransport == null)
            {
                OnStatusMessage?.Invoke("Erreur : NetworkManager manquant dans la scène.");
                return false;
            }

            LocalIpAddress = LanSessionDiscovery.GetLocalIPv4Address();
            CurrentSessionCode = GenerateSessionCode(4);

            unityTransport.SetConnectionData("127.0.0.1", DefaultGamePort, "0.0.0.0");

            bool started = unityNetworkManager.StartHost();
            if (!started)
            {
                OnStatusMessage?.Invoke("Impossible de démarrer la partie hôte.");
                return false;
            }

            lanDiscovery?.StopListening();
            lanDiscovery?.StartBroadcasting(
                CurrentSessionCode,
                LocalPlayerName,
                DefaultGamePort,
                () => unityNetworkManager != null ? unityNetworkManager.ConnectedClientsIds.Count : 1);

            Debug.Log($"[ARNetworkManager] Host started! Code={CurrentSessionCode}, IP={LocalIpAddress}:{DefaultGamePort}");
            OnStatusMessage?.Invoke($"Partie créée • Code : {CurrentSessionCode} ({LocalIpAddress})");
            OnSessionJoined?.Invoke();
            return true;
        }

        public bool JoinByCodeOrIp(string codeOrIp, string playerName)
        {
            if (string.IsNullOrWhiteSpace(codeOrIp))
            {
                OnStatusMessage?.Invoke("Entrez un code de session (ex: K7M2) ou une IP locale.");
                return false;
            }

            ShutdownCurrentSession();
            SetLocalPlayerName(playerName);
            IsSoloMode = false;

            string trimmed = codeOrIp.Trim();
            string targetIp;
            ushort targetPort = DefaultGamePort;

            if (IPAddress.TryParse(trimmed, out _))
            {
                targetIp = trimmed;
                CurrentSessionCode = "IP";
            }
            else if (lanDiscovery != null && lanDiscovery.TryFindByCode(trimmed, out DiscoveredSession session))
            {
                targetIp = session.HostIp;
                targetPort = session.Port;
                CurrentSessionCode = session.SessionCode;
            }
            else
            {
                OnStatusMessage?.Invoke($"Code '{trimmed.ToUpperInvariant()}' introuvable sur le Wi-Fi. Vérifiez le code ou saisissez l'IP de l'hôte.");
                lanDiscovery?.StartListening();
                return false;
            }

            return ConnectClientToEndpoint(targetIp, targetPort, CurrentSessionCode);
        }

        public bool JoinDiscoveredSession(DiscoveredSession session, string playerName)
        {
            ShutdownCurrentSession();
            SetLocalPlayerName(playerName);
            IsSoloMode = false;
            return ConnectClientToEndpoint(session.HostIp, session.Port, session.SessionCode);
        }

        public void ShutdownCurrentSession()
        {
            lanDiscovery?.StopBroadcasting();
            IsSoloMode = false;
            CurrentSessionCode = "";

            if (unityNetworkManager != null && (unityNetworkManager.IsListening || unityNetworkManager.IsClient || unityNetworkManager.IsServer))
            {
                unityNetworkManager.Shutdown();
            }
        }

        public string GetHudNetworkBadge()
        {
            if (IsSoloMode)
            {
                return "SOLO AR (ENTRAÎNEMENT)";
            }

            if (IsHost)
            {
                return $"HÔTE • CODE: {CurrentSessionCode} ({LocalIpAddress})";
            }

            if (IsConnected)
            {
                return $"CONNECTÉ • CODE: {CurrentSessionCode}";
            }

            return "HORS LIGNE";
        }

        private bool ConnectClientToEndpoint(string ip, ushort port, string codeLabel)
        {
            if (unityNetworkManager == null || unityTransport == null)
            {
                OnStatusMessage?.Invoke("Erreur : NetworkManager manquant.");
                return false;
            }

            CurrentSessionCode = codeLabel;
            unityTransport.SetConnectionData(ip, port);

            bool started = unityNetworkManager.StartClient();
            if (!started)
            {
                OnStatusMessage?.Invoke($"Échec de connexion vers {ip}:{port}.");
                return false;
            }

            Debug.Log($"[ARNetworkManager] Connecting client to {ip}:{port} (code={codeLabel})...");
            OnStatusMessage?.Invoke($"Connexion à la partie {codeLabel} ({ip})...");
            return true;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (unityNetworkManager == null)
            {
                return;
            }

            if (clientId == unityNetworkManager.LocalClientId && !unityNetworkManager.IsHost)
            {
                lanDiscovery?.StopListening();
                OnStatusMessage?.Invoke($"Connecté à la partie {CurrentSessionCode} !");
                OnSessionJoined?.Invoke();
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (unityNetworkManager == null)
            {
                return;
            }

            if (!unityNetworkManager.IsServer && clientId == unityNetworkManager.LocalClientId)
            {
                string reason = string.IsNullOrEmpty(unityNetworkManager.DisconnectReason)
                    ? "Déconnecté de l'hôte."
                    : unityNetworkManager.DisconnectReason;
                Debug.LogWarning($"[ARNetworkManager] Local client disconnected: {reason}");
                OnSessionDisconnected?.Invoke(reason);
            }
        }

        private void HandleTransportFailure()
        {
            Debug.LogError("[ARNetworkManager] UnityTransport failure.");
            OnSessionDisconnected?.Invoke("Perte de connexion réseau (Transport).");
        }

        private void BindNetworkCallbacks()
        {
            if (_callbacksBound || unityNetworkManager == null)
            {
                return;
            }

            unityNetworkManager.OnClientConnectedCallback += HandleClientConnected;
            unityNetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            unityNetworkManager.OnTransportFailure += HandleTransportFailure;
            _callbacksBound = true;
        }

        private void UnbindNetworkCallbacks()
        {
            if (!_callbacksBound || unityNetworkManager == null)
            {
                return;
            }

            unityNetworkManager.OnClientConnectedCallback -= HandleClientConnected;
            unityNetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            unityNetworkManager.OnTransportFailure -= HandleTransportFailure;
            _callbacksBound = false;
        }

        private void ResolveReferences()
        {
            if (unityNetworkManager == null) unityNetworkManager = GetComponent<NetworkManager>();
            if (unityNetworkManager == null) unityNetworkManager = FindFirstObjectByType<NetworkManager>();
            if (unityTransport == null && unityNetworkManager != null) unityTransport = unityNetworkManager.GetComponent<UnityTransport>();
            if (lanDiscovery == null) lanDiscovery = GetComponent<LanSessionDiscovery>();
            if (lanDiscovery == null) lanDiscovery = FindFirstObjectByType<LanSessionDiscovery>();
        }

        private static string GenerateSessionCode(int length)
        {
            char[] chars = new char[length];
            for (int i = 0; i < length; i++)
            {
                chars[i] = CodeAlphabet[UnityEngine.Random.Range(0, CodeAlphabet.Length)];
            }

            return new string(chars);
        }
    }
}
