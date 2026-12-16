using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LaserGridAR.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace LaserGridAR.Networking
{
    /// <summary>
    /// Cross-network room-code multiplayer using Unity Gaming Services (Authentication + Lobby + Relay).
    /// Allows players on separate mobile data / Wi-Fi networks to host and join via a short Room Code
    /// without dedicated servers or port forwarding.
    /// </summary>
    public class RelayLobbyService : MonoBehaviour
    {
        public static RelayLobbyService Instance { get; private set; }

        public string CurrentRoomCode { get; private set; }
        public string CurrentRelayJoinCode { get; private set; }
        public bool IsHost { get; private set; }
        public bool IsInitialized { get; private set; }
        public MatchConfig ActiveConfig { get; private set; } = MatchConfig.Default(GameMode.FreeForAll);

        private Lobby _currentLobby;
        private float _heartbeatTimer;
        private float _pollTimer;

        public event Action<string> OnStatusMessage;
        public event Action<List<string>> OnLobbyPlayersUpdated;
        public event Action<MatchConfig> OnMatchConfigUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (_currentLobby == null) return;

            if (IsHost)
            {
                _heartbeatTimer -= Time.deltaTime;
                if (_heartbeatTimer <= 0f)
                {
                    _heartbeatTimer = 15f;
                    _ = SendHeartbeatSafeAsync();
                }
            }

            _pollTimer -= Time.deltaTime;
            if (_pollTimer <= 0f)
            {
                _pollTimer = 2.5f;
                _ = PollLobbySafeAsync();
            }
        }

        public async Task<bool> EnsureInitializedAsync()
        {
            if (IsInitialized) return true;
            try
            {
                OnStatusMessage?.Invoke("Connecting to LaserGrid Relay...");
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                IsInitialized = true;
                return true;
            }
            catch (Exception ex)
            {
                OnStatusMessage?.Invoke($"Relay init unavailable ({ex.Message}). Solo PvE remains offline-ready.");
                Debug.LogWarning($"[RelayLobbyService] UGS init failed (link Project ID in Unity Services for online rooms): {ex.Message}");
                return false;
            }
        }

        public async Task<string> CreateRoomAsync(MatchConfig config, string hostPlayerName)
        {
            ActiveConfig = config;
            int maxPlayers = config.Mode == GameMode.FreeForAll ? 4 : 6;

            if (!await EnsureInitializedAsync())
            {
                return null;
            }

            try
            {
                OnStatusMessage?.Invoke("Allocating relay room...");
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxPlayers - 1);
                CurrentRelayJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                transport.SetRelayServerData(new RelayServerData(allocation, "dtls"));

                var lobbyOptions = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Player = CreateLobbyPlayer(hostPlayerName),
                    Data = new Dictionary<string, DataObject>
                    {
                        { "RelayCode", new DataObject(DataObject.VisibilityOptions.Member, CurrentRelayJoinCode) },
                        { "Mode", new DataObject(DataObject.VisibilityOptions.Public, ((int)config.Mode).ToString()) },
                        { "Armory", new DataObject(DataObject.VisibilityOptions.Public, config.ArmoryRulesEnabled ? "1" : "0") },
                        { "Radar", new DataObject(DataObject.VisibilityOptions.Public, ((int)config.RadarMode).ToString()) }
                    }
                };

                _currentLobby = await LobbyService.Instance.CreateLobbyAsync($"LaserGrid_{hostPlayerName}", maxPlayers, lobbyOptions);
                CurrentRoomCode = _currentLobby.LobbyCode;
                IsHost = true;

                var updated = ActiveConfig;
                updated.RoomCode = CurrentRoomCode;
                ActiveConfig = updated;

                NetworkManager.Singleton.StartHost();
                OnStatusMessage?.Invoke($"Room Created! Share Code: {CurrentRoomCode}");
                NotifyLobbyPlayers();
                return CurrentRoomCode;
            }
            catch (Exception ex)
            {
                OnStatusMessage?.Invoke($"Create room failed: {ex.Message}");
                Debug.LogError($"[RelayLobbyService] CreateRoomAsync error: {ex}");
                return null;
            }
        }

        public async Task<bool> JoinRoomByCodeAsync(string roomCode, string playerName)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                OnStatusMessage?.Invoke("Enter a valid room code.");
                return false;
            }

            if (!await EnsureInitializedAsync()) return false;

            try
            {
                string cleanCode = roomCode.Trim().ToUpperInvariant();
                OnStatusMessage?.Invoke($"Joining room {cleanCode}...");

                var joinOptions = new JoinLobbyByCodeOptions
                {
                    Player = CreateLobbyPlayer(playerName)
                };
                _currentLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(cleanCode, joinOptions);
                CurrentRoomCode = _currentLobby.LobbyCode;
                IsHost = false;

                ReadConfigFromLobby(_currentLobby);

                if (_currentLobby.Data != null && _currentLobby.Data.TryGetValue("RelayCode", out DataObject relayObj))
                {
                    CurrentRelayJoinCode = relayObj.Value;
                    JoinAllocation joinAlloc = await RelayService.Instance.JoinAllocationAsync(CurrentRelayJoinCode);
                    var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                    transport.SetRelayServerData(new RelayServerData(joinAlloc, "dtls"));
                    NetworkManager.Singleton.StartClient();
                }

                OnStatusMessage?.Invoke($"Joined Room {CurrentRoomCode}!");
                NotifyLobbyPlayers();
                return true;
            }
            catch (Exception ex)
            {
                OnStatusMessage?.Invoke($"Join failed: {ex.Message}");
                Debug.LogError($"[RelayLobbyService] JoinRoomByCodeAsync error: {ex}");
                return false;
            }
        }

        public void StartOfflineSoloSession()
        {
            IsHost = true;
            CurrentRoomCode = "SOLO";
            ActiveConfig = MatchConfig.Default(GameMode.SoloPvE);
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening)
            {
                var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                if (transport != null)
                {
                    transport.SetConnectionData("127.0.0.1", 7777);
                }
                NetworkManager.Singleton.StartHost();
            }
        }

        public async void LeaveRoom()
        {
            try
            {
                if (_currentLobby != null && IsInitialized)
                {
                    if (IsHost)
                        await LobbyService.Instance.DeleteLobbyAsync(_currentLobby.Id);
                    else
                        await LobbyService.Instance.RemovePlayerAsync(_currentLobby.Id, AuthenticationService.Instance.PlayerId);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RelayLobbyService] LeaveRoom warning: {ex.Message}");
            }
            finally
            {
                _currentLobby = null;
                CurrentRoomCode = null;
                IsHost = false;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
            }
        }

        private Unity.Services.Lobbies.Models.Player CreateLobbyPlayer(string playerName)
        {
            return new Unity.Services.Lobbies.Models.Player
            {
                Data = new Dictionary<string, PlayerDataObject>
                {
                    { "Name", new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, playerName) }
                }
            };
        }

        private void ReadConfigFromLobby(Lobby lobby)
        {
            if (lobby?.Data == null) return;
            var cfg = ActiveConfig;
            cfg.RoomCode = lobby.LobbyCode;
            if (lobby.Data.TryGetValue("Mode", out var modeObj) && int.TryParse(modeObj.Value, out int m))
                cfg.Mode = (GameMode)m;
            if (lobby.Data.TryGetValue("Armory", out var armObj))
                cfg.ArmoryRulesEnabled = armObj.Value == "1";
            if (lobby.Data.TryGetValue("Radar", out var radObj) && int.TryParse(radObj.Value, out int r))
                cfg.RadarMode = (RadarVisibilityMode)r;
            ActiveConfig = cfg;
            OnMatchConfigUpdated?.Invoke(ActiveConfig);
        }

        private void NotifyLobbyPlayers()
        {
            if (_currentLobby?.Players == null) return;
            var names = new List<string>();
            foreach (var p in _currentLobby.Players)
            {
                if (p.Data != null && p.Data.TryGetValue("Name", out var n))
                    names.Add(n.Value);
                else
                    names.Add("Operative");
            }
            OnLobbyPlayersUpdated?.Invoke(names);
        }

        private async Task SendHeartbeatSafeAsync()
        {
            try
            {
                if (_currentLobby != null)
                    await LobbyService.Instance.SendHeartbeatPingAsync(_currentLobby.Id);
            }
            catch { }
        }

        private async Task PollLobbySafeAsync()
        {
            try
            {
                if (_currentLobby != null)
                {
                    _currentLobby = await LobbyService.Instance.GetLobbyAsync(_currentLobby.Id);
                    ReadConfigFromLobby(_currentLobby);
                    NotifyLobbyPlayers();
                }
            }
            catch { }
        }
    }
}
