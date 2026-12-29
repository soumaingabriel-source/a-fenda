using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fenda
{
    /// <summary>Hospedar, entrar por IP e sair, sempre voltando a um estado limpo. Adaptado do DuelSession do Exile.</summary>
    public sealed class Sessao : MonoBehaviour
    {
        public const int MaxPlayers = 4;
        public static readonly ushort Port = ushort.TryParse(Config.Argument("-porta"), out ushort port) ? port : (ushort)7777;
        public static Sessao Atual { get; private set; }

        // Sobrevive ao recarregamento da cena, para o menu explicar por que voltou.
        static string s_message = "";
        const string Full = "A sala está cheia.", Running = "A run já começou. Peça para o host esperar a próxima.";

        [SerializeField] NetworkManager network;
        [SerializeField] UnityTransport transport;
        [SerializeField] GameObject playerPrefab, matchPrefab;

        bool _leaving, _wasConnected;

        public static string Message => s_message;
        public bool IsRunning => network != null && network.IsListening;
        public bool IsConnected => IsRunning && (network.IsHost || network.IsConnectedClient);

        void Awake()
        {
            Atual = this;
            Application.runInBackground = true;
            DontDestroyOnLoad(gameObject);
            network.NetworkConfig.ConnectionApproval = true;
            network.ConnectionApprovalCallback = Approve;
            network.OnClientStopped += OnStopped;
            network.OnClientConnectedCallback += OnConnected;
            network.OnTransportFailure += OnTransportFailure;
        }

        void OnDestroy()
        {
            if (Atual == this) Atual = null;
            if (network == null) return;
            network.OnClientStopped -= OnStopped;
            network.OnClientConnectedCallback -= OnConnected;
            network.OnTransportFailure -= OnTransportFailure;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool host = request.ClientNetworkId == NetworkManager.ServerClientId;
            bool open = host || Partida.Atual == null || Partida.Atual.AcceptsPlayers;
            bool room = network.ConnectedClientsIds.Count < MaxPlayers;
            response.Approved = open && room;
            response.CreatePlayerObject = false;
            response.Reason = response.Approved ? "" : room ? Running : Full;
        }

        public bool Host()
        {
            transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
            s_message = "";
            if (network.StartHost()) return true;
            s_message = $"Não deu para criar a sala. A porta {Port} já está em uso?";
            return false;
        }

        public bool Join(string address)
        {
            address = (address ?? "").Trim();
            if (!IPAddress.TryParse(address, out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            {
                s_message = "Digite um IP válido, como 26.12.34.56.";
                return false;
            }
            transport.MaxConnectAttempts = 8; // desiste em cerca de 8 segundos
            transport.SetConnectionData(address, Port);
            s_message = "";
            return network.StartClient();
        }

        public void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            network.Shutdown();
        }

        void OnConnected(ulong clientId)
        {
            _wasConnected |= clientId == network.LocalClientId;
            if (!network.IsServer) return;
            if (clientId == NetworkManager.ServerClientId) Instantiate(matchPrefab).GetComponent<NetworkObject>().Spawn();
            Vector3 at = Partida.Atual != null ? Partida.Atual.LobbySpawn((int)clientId) : Vector3.up;
            Instantiate(playerPrefab, at, Quaternion.identity).GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId);
        }

        void OnTransportFailure() => s_message = "A conexão de rede falhou.";

        void OnStopped(bool wasHost)
        {
            if (!_leaving && !wasHost)
            {
                string reason = network.DisconnectReason;
                s_message = reason == Full || reason == Running ? reason : _wasConnected ? "O host saiu ou a conexão caiu. A run acabou." : "Nenhuma sala respondeu nesse IP.";
            }
            if (s_message.Length > 0) Debug.Log("[AVISO] " + s_message);
            StartCoroutine(ReloadClean());
        }

        /// <summary>A rede antiga precisa sumir antes de a cena nova nascer, senão a próxima sala fica sem jogador.</summary>
        IEnumerator ReloadClean()
        {
            Destroy(network.gameObject);
            while (network != null) yield return null;
            Fx.Clear();
            SceneManager.LoadScene(0);
            Destroy(gameObject);
        }

        public static List<string> LocalAddresses()
        {
            var found = new List<string>();
            try
            {
                foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip) && !ip.ToString().StartsWith("169.254."))
                        found.Add($"{ip}   ({NetworkName(ip.GetAddressBytes())})");
            }
            catch (SocketException) { }
            found.Sort((a, b) => b.Contains("Radmin").CompareTo(a.Contains("Radmin")));
            return found;
        }

        static string NetworkName(byte[] ip)
        {
            if (ip[0] == 26) return "Radmin VPN";
            if (ip[0] == 100 && ip[1] >= 64 && ip[1] < 128) return "Tailscale";
            bool isPrivate = ip[0] == 10 || (ip[0] == 192 && ip[1] == 168) || (ip[0] == 172 && ip[1] >= 16 && ip[1] < 32);
            return isPrivate ? "rede local" : "outra rede";
        }
    }
}
