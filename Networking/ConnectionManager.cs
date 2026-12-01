using System;
using System.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace GuitarShop.Networking
{
    /// <summary>
    /// Bağlantı işlerinin tek adresi: host kurma, IP ile katılma, bağlantıyı kesme.
    /// Projede transport'a doğrudan dokunan başka sınıf olmamalı.
    /// NetworkManager ve UnityTransport ile aynı GameObject üzerinde durur.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public class ConnectionManager : MonoBehaviour
    {
        public static ConnectionManager Instance { get; private set; }

        [SerializeField] private ushort defaultPort = 7777;
        [SerializeField, Range(1, 4)] private int maxPlayers = 4;

        [Header("Doğma noktaları (oyuncular üst üste doğmasın)")]
        [SerializeField] private Vector3 spawnOrigin = new Vector3(0f, 1f, 0f);
        [SerializeField] private Vector3 spawnSpacing = new Vector3(1.5f, 0f, 0f);

        public ushort DefaultPort => defaultPort;

        /// <summary>Host'ta: bir client ayrıldı. Client'ta: kendi bağlantımız koptu.</summary>
        public event Action<ulong> ClientDisconnected;

        /// <summary>Kullanıcıya gösterilecek son durum mesajı.</summary>
        public string LastStatus { get; private set; } = "Bağlı değil";

        public bool IsRunning => _networkManager != null && _networkManager.IsListening;
        public bool IsHost => _networkManager != null && _networkManager.IsHost;
        public bool IsClientOnly => _networkManager != null && _networkManager.IsClient && !_networkManager.IsHost;

        private NetworkManager _networkManager;
        private UnityTransport _transport;
        private int _spawnIndex;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _networkManager = GetComponent<NetworkManager>();
            _transport = GetComponent<UnityTransport>();

            _networkManager.NetworkConfig.ConnectionApproval = true;
            _networkManager.ConnectionApprovalCallback = ApproveConnection;
            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;

            if (_networkManager != null)
            {
                _networkManager.ConnectionApprovalCallback = null;
                _networkManager.OnClientConnectedCallback -= HandleClientConnected;
                _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        public bool StartHost() => StartHost(defaultPort);

        public bool StartHost(ushort port)
        {
            if (IsRunning) return false;

            _spawnIndex = 0;
            // 0.0.0.0 dinle: aynı ağdaki diğer bilgisayarlar da bağlanabilsin.
            _transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");

            bool ok = _networkManager.StartHost();
            LastStatus = ok ? $"Host açıldı (port {port})" : "Host başlatılamadı";
            return ok;
        }

        public bool StartClient(string ip) => StartClient(ip, defaultPort);

        public bool StartClient(string ip, ushort port)
        {
            if (IsRunning) return false;

            ip = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
            if (!IPAddress.TryParse(ip, out _))
            {
                LastStatus = $"Geçersiz IP: {ip}";
                return false;
            }

            _transport.SetConnectionData(ip, port);
            bool ok = _networkManager.StartClient();
            LastStatus = ok ? $"Bağlanıyor: {ip}:{port}" : "Client başlatılamadı";
            return ok;
        }

        public void Disconnect()
        {
            if (!IsRunning) return;
            _networkManager.Shutdown();
            LastStatus = "Bağlantı kesildi";
        }

        // --- Callbacks ---

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
                                       NetworkManager.ConnectionApprovalResponse response)
        {
            // Host'un kendisi de buradan geçer (ConnectedClientsIds o an boştur).
            bool hasRoom = _networkManager.ConnectedClientsIds.Count < maxPlayers;

            response.Approved = hasRoom;
            response.Reason = hasRoom ? string.Empty : "Dükkan dolu";
            response.CreatePlayerObject = hasRoom;
            response.Position = spawnOrigin + spawnSpacing * (_spawnIndex % maxPlayers);
            Debug.Log($"Spawn pozisyonu: {response.Position}");
            response.Rotation = Quaternion.identity;
            response.Pending = false;

            if (hasRoom) _spawnIndex++;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_networkManager.IsHost)
            {
                LastStatus = $"Host - {_networkManager.ConnectedClientsIds.Count} oyuncu";
            }
            else if (clientId == _networkManager.LocalClientId)
            {
                LastStatus = "Bağlandı";
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_networkManager.IsServer)
            {
                LastStatus = $"Host - {_networkManager.ConnectedClientsIds.Count} oyuncu";
            }
            else
            {
                string reason = _networkManager.DisconnectReason;
                LastStatus = string.IsNullOrEmpty(reason) ? "Bağlantı koptu" : $"Bağlantı koptu: {reason}";
            }

            ClientDisconnected?.Invoke(clientId);
        }
    }
}
