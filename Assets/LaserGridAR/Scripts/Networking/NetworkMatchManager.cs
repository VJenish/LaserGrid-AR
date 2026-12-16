using System;
using System.Collections.Generic;
using LaserGridAR.Core;
using Unity.Netcode;
using UnityEngine;

namespace LaserGridAR.Networking
{
    /// <summary>
    /// Authoritative match state machine coordinating FFA, 3v3 Teams, and Solo PvE transitions,
    /// score tracking, Armory Rules enforcement, kill feed events, and Post-Match Podium data.
    /// </summary>
    public class NetworkMatchManager : NetworkBehaviour
    {
        public static NetworkMatchManager Instance { get; private set; }

        public NetworkVariable<byte> PhaseByte = new NetworkVariable<byte>((byte)MatchPhase.MainMenu);
        public NetworkVariable<byte> ModeByte = new NetworkVariable<byte>((byte)GameMode.SoloPvE);
        public NetworkVariable<bool> ArmoryRulesEnabled = new NetworkVariable<bool>(true);
        public NetworkVariable<byte> RadarModeByte = new NetworkVariable<byte>((byte)RadarVisibilityMode.AlwaysVisible);
        public NetworkVariable<float> TimeRemainingSeconds = new NetworkVariable<float>(300f);
        public NetworkVariable<int> CobaltScore = new NetworkVariable<int>(0);
        public NetworkVariable<int> CrimsonScore = new NetworkVariable<int>(0);

        public MatchPhase CurrentPhase => (MatchPhase)PhaseByte.Value;
        public GameMode CurrentMode => (GameMode)ModeByte.Value;
        public RadarVisibilityMode CurrentRadarMode => (RadarVisibilityMode)RadarModeByte.Value;

        public event Action<MatchPhase> OnPhaseChanged;
        public event Action<string> OnKillFeedEvent;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            PhaseByte.OnValueChanged += (_, next) => OnPhaseChanged?.Invoke((MatchPhase)next);

            if (IsServer)
            {
                var cfg = RelayLobbyService.Instance != null
                    ? RelayLobbyService.Instance.ActiveConfig
                    : MatchConfig.Default(GameMode.SoloPvE);

                ModeByte.Value = (byte)cfg.Mode;
                ArmoryRulesEnabled.Value = cfg.ArmoryRulesEnabled;
                RadarModeByte.Value = (byte)cfg.RadarMode;
                TimeRemainingSeconds.Value = cfg.MatchDurationSeconds;

                NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            }
        }

        private void Update()
        {
            if (!IsServer) return;

            if (CurrentPhase == MatchPhase.InProgress && CurrentMode != GameMode.SoloPvE)
            {
                TimeRemainingSeconds.Value = Mathf.Max(0f, TimeRemainingSeconds.Value - Time.deltaTime);
                if (TimeRemainingSeconds.Value <= 0f)
                {
                    EndMatchServer();
                }
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            AssignTeamsServer();
        }

        public void BeginMatchFromCalibrationServer()
        {
            if (!IsServer) return;
            AssignTeamsServer();
            CobaltScore.Value = 0;
            CrimsonScore.Value = 0;
            PhaseByte.Value = (byte)MatchPhase.InProgress;
        }

        public void EndMatchServer()
        {
            if (!IsServer) return;
            PhaseByte.Value = (byte)MatchPhase.PostMatchPodium;
            AwardPostMatchProgressionClientRpc();
        }

        public void RecordEliminationServer(string attackerId, string victimId, bool isHeadshot)
        {
            if (!IsServer) return;

            NetworkPlayerAvatar attacker = NetworkPlayerAvatar.AllPlayers.Find(p => p.TargetId == attackerId);
            NetworkPlayerAvatar victim = NetworkPlayerAvatar.AllPlayers.Find(p => p.TargetId == victimId);

            if (attacker != null)
            {
                attacker.Eliminations.Value += 1;
                if (CurrentMode == GameMode.Teams3v3)
                {
                    if (attacker.Team == TeamId.Cobalt) CobaltScore.Value += 1;
                    else if (attacker.Team == TeamId.Crimson) CrimsonScore.Value += 1;
                }
            }

            string attackerName = attacker != null ? attacker.PlayerName.Value.ToString() : "Arena Hazard";
            string victimName = victim != null ? victim.PlayerName.Value.ToString() : "Target";
            string tag = isHeadshot ? " [HEADSHOT]" : "";
            BroadcastKillFeedClientRpc($"{attackerName} tagged {victimName}{tag}");

            int scoreLimit = CurrentMode == GameMode.FreeForAll ? 20 : (CurrentMode == GameMode.Teams3v3 ? 35 : 0);
            if (scoreLimit > 0)
            {
                if (CurrentMode == GameMode.Teams3v3 && (CobaltScore.Value >= scoreLimit || CrimsonScore.Value >= scoreLimit))
                {
                    EndMatchServer();
                }
                else if (CurrentMode == GameMode.FreeForAll && attacker != null && attacker.Eliminations.Value >= scoreLimit)
                {
                    EndMatchServer();
                }
            }
        }

        private void AssignTeamsServer()
        {
            for (int i = 0; i < NetworkPlayerAvatar.AllPlayers.Count; i++)
            {
                var p = NetworkPlayerAvatar.AllPlayers[i];
                if (CurrentMode == GameMode.Teams3v3)
                {
                    p.TeamByte.Value = (byte)(i % 2 == 0 ? TeamId.Cobalt : TeamId.Crimson);
                }
                else
                {
                    p.TeamByte.Value = (byte)TeamId.None;
                }
            }
        }

        [ClientRpc]
        private void BroadcastKillFeedClientRpc(string message)
        {
            OnKillFeedEvent?.Invoke(message);
        }

        [ClientRpc]
        private void AwardPostMatchProgressionClientRpc()
        {
            var local = NetworkPlayerAvatar.LocalPlayer;
            var profile = SaveSystem.Load();
            int elims = local != null ? local.Eliminations.Value : 0;

            bool won = false;
            if (CurrentMode == GameMode.Teams3v3 && local != null)
            {
                won = (local.Team == TeamId.Cobalt && CobaltScore.Value >= CrimsonScore.Value)
                      || (local.Team == TeamId.Crimson && CrimsonScore.Value >= CobaltScore.Value);
            }
            else if (CurrentMode == GameMode.FreeForAll && local != null)
            {
                int top = 0;
                foreach (var p in NetworkPlayerAvatar.AllPlayers) top = Mathf.Max(top, p.Eliminations.Value);
                won = elims > 0 && elims == top;
            }

            int earnedXP = 100 + elims * 35 + (won ? 120 : 0);
            int earnedLBucks = 40 + elims * 15 + (won ? 60 : 0);

            profile.TotalXP += earnedXP;
            profile.LBucks += earnedLBucks;
            profile.TotalEliminations += elims;
            profile.MatchesPlayed += 1;
            if (won)
            {
                profile.Wins += 1;
                profile.SupplyDropsCount += 1;
            }
            SaveSystem.Save();
        }
    }
}
