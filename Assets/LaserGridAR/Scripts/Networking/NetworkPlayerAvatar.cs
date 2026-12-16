using System;
using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LaserGridAR.Networking
{
    /// <summary>
    /// Represents a networked player in the shared AR room.
    /// Synchronizes arena-relative 6DoF pose, 500 HP + Energy Shield, team, eliminations,
    /// head/body capsule hitboxes for real-world laser tag hit detection, and radar ping state.
    /// </summary>
    public class NetworkPlayerAvatar : NetworkBehaviour, IDamageableTarget
    {
        public static readonly List<NetworkPlayerAvatar> AllPlayers = new List<NetworkPlayerAvatar>();
        public static NetworkPlayerAvatar LocalPlayer { get; private set; }

        public const float DefaultMaxHealth = 500f;
        public const float DefaultMaxShield = 200f;

        // Arena-relative pose synced by owner
        public NetworkVariable<Vector3> ArenaPosition = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<float> ArenaYaw = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<FixedString64Bytes> PlayerName = new NetworkVariable<FixedString64Bytes>(
            "Operative", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<FixedString64Bytes> CallingCardId = new NetworkVariable<FixedString64Bytes>(
            "card_grid_runner", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<byte> TeamByte = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Health = new NetworkVariable<float>(
            DefaultMaxHealth, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<float> Shield = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> Eliminations = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> Deaths = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsAliveNet = new NetworkVariable<bool>(
            true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public string TargetId => $"player_{OwnerClientId}";
        public bool IsAlive => IsAliveNet.Value;
        public TeamId Team => (TeamId)TeamByte.Value;

        public float LastFiredTime { get; private set; } = -99f;
        public float SmokeConcealedUntil { get; private set; } = -99f;
        public float RespawnTimer { get; private set; }

        private GameObject _hitboxRoot;
        private Renderer _overheadHaloRenderer;
        private TextMesh _overheadLabel;

        public event Action<float, Vector3> OnLocalDamaged;
        public event Action<float> OnLocalFlashbanged;

        private void Awake()
        {
            BuildHitboxAndARMarker();
        }

        public override void OnNetworkSpawn()
        {
            if (!AllPlayers.Contains(this)) AllPlayers.Add(this);

            if (IsOwner)
            {
                LocalPlayer = this;
                var profile = SaveSystem.Load();
                PlayerName.Value = profile.PlayerName;
                CallingCardId.Value = profile.EquippedCallingCardId;
                // Hide own hitbox collider & overhead halo from own AR camera
                if (_hitboxRoot != null) _hitboxRoot.SetActive(false);
            }

            UpdateVisualIdentity();
            TeamByte.OnValueChanged += (_, __) => UpdateVisualIdentity();
            PlayerName.OnValueChanged += (_, __) => UpdateVisualIdentity();
            IsAliveNet.OnValueChanged += (_, alive) =>
            {
                if (!IsOwner && _hitboxRoot != null) _hitboxRoot.SetActive(alive);
            };
        }

        public override void OnNetworkDespawn()
        {
            AllPlayers.Remove(this);
            if (LocalPlayer == this) LocalPlayer = null;
        }

        private void Update()
        {
            if (IsOwner)
            {
                SyncLocalPoseToArena();
            }
            else
            {
                ApplyRemoteArenaPose();
            }

            if (IsServer && !IsAliveNet.Value)
            {
                RespawnTimer -= Time.deltaTime;
                if (RespawnTimer <= 0f)
                {
                    Health.Value = DefaultMaxHealth;
                    Shield.Value = 0f;
                    IsAliveNet.Value = true;
                }
            }
        }

        public void MarkFiredWeapon()
        {
            LastFiredTime = Time.time;
            if (IsOwner) NotifyFiredServerRpc();
        }

        public void MarkInsideSmoke(float duration = 0.6f)
        {
            SmokeConcealedUntil = Time.time + duration;
        }

        public void ApplyDamage(float amount, string attackerId, bool isHeadshot, Vector3 hitPoint)
        {
            if (!IsAlive) return;
            ReportHitServerRpc(amount, attackerId, isHeadshot, hitPoint);
        }

        [ServerRpc(RequireOwnership = false)]
        public void ReportHitServerRpc(float amount, string attackerId, bool isHeadshot, Vector3 hitPoint)
        {
            if (!IsAliveNet.Value) return;

            float remainingDamage = amount;
            if (Shield.Value > 0f)
            {
                float absorbed = Mathf.Min(Shield.Value, remainingDamage);
                Shield.Value -= absorbed;
                remainingDamage -= absorbed;
            }

            Health.Value = Mathf.Max(0f, Health.Value - remainingDamage);
            NotifyDamagedClientRpc(remainingDamage, hitPoint, CreateOwnerOnlyTarget());

            if (Health.Value <= 0f)
            {
                IsAliveNet.Value = false;
                Deaths.Value += 1;
                RespawnTimer = 3.5f;

                if (NetworkMatchManager.Instance != null)
                {
                    NetworkMatchManager.Instance.RecordEliminationServer(attackerId, TargetId, isHeadshot);
                }
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void ApplyPickupServerRpc(byte pickupTypeByte, float value)
        {
            var type = (PickupType)pickupTypeByte;
            if (type == PickupType.HealthPack)
            {
                Health.Value = Mathf.Min(DefaultMaxHealth, Health.Value + value);
            }
            else if (type == PickupType.EnergyShield)
            {
                Shield.Value = Mathf.Min(DefaultMaxShield, Shield.Value + value);
            }
        }

        [ServerRpc]
        private void NotifyFiredServerRpc()
        {
            NotifyFiredClientRpc();
        }

        [ClientRpc]
        private void NotifyFiredClientRpc()
        {
            LastFiredTime = Time.time;
        }

        [ServerRpc(RequireOwnership = false)]
        public void BroadcastTracerServerRpc(Vector3 arenaStart, Vector3 arenaEnd, Color tracerColor)
        {
            BroadcastTracerClientRpc(arenaStart, arenaEnd, tracerColor);
        }

        [ClientRpc]
        private void BroadcastTracerClientRpc(Vector3 arenaStart, Vector3 arenaEnd, Color tracerColor)
        {
            if (IsOwner) return;
            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
            Vector3 wStart = SpatialMath.ArenaToWorldPoint(origin, arenaStart);
            Vector3 wEnd = SpatialMath.ArenaToWorldPoint(origin, arenaEnd);
            Combat.LaserTracerEffect.Spawn(wStart, wEnd, tracerColor);
        }

        [ServerRpc(RequireOwnership = false)]
        public void TriggerFlashbangClientRpcServerRpc(Vector3 arenaFlashPos, float radius)
        {
            TriggerFlashbangClientRpc(arenaFlashPos, radius);
        }

        [ClientRpc]
        private void TriggerFlashbangClientRpc(Vector3 arenaFlashPos, float radius)
        {
            if (!IsOwner) return;
            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
            Vector3 worldFlash = SpatialMath.ArenaToWorldPoint(origin, arenaFlashPos);
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            float intensity = ARHitDetectionService.ComputeFlashbangIntensity(cam, worldFlash, radius);
            if (intensity > 0.05f)
            {
                OnLocalFlashbanged?.Invoke(intensity);
            }
        }

        [ClientRpc]
        private void NotifyDamagedClientRpc(float amount, Vector3 worldHitPoint, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner) return;
            Handheld.Vibrate();
            OnLocalDamaged?.Invoke(amount, worldHitPoint);
        }

        private ClientRpcParams CreateOwnerOnlyTarget()
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
            };
        }

        private void SyncLocalPoseToArena()
        {
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam == null) return;
            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
            ArenaPosition.Value = SpatialMath.WorldToArenaPoint(origin, cam.transform.position);
            ArenaYaw.Value = SpatialMath.WorldYawToArenaYaw(origin, cam.transform.forward);
        }

        private void ApplyRemoteArenaPose()
        {
            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
            Vector3 worldHead = SpatialMath.ArenaToWorldPoint(origin, ArenaPosition.Value);
            Quaternion worldRot = SpatialMath.ArenaToWorldRotation(origin, Quaternion.Euler(0f, ArenaYaw.Value, 0f));
            transform.SetPositionAndRotation(worldHead, worldRot);
        }

        private void BuildHitboxAndARMarker()
        {
            _hitboxRoot = new GameObject("PlayerARHitbox");
            _hitboxRoot.transform.SetParent(transform, false);

            // Head sphere collider (anchored at camera/eye level)
            var headGo = new GameObject("HeadZone");
            headGo.transform.SetParent(_hitboxRoot.transform, false);
            var headCol = headGo.AddComponent<SphereCollider>();
            headCol.radius = 0.16f;
            var headZone = headGo.AddComponent<HitZoneCollider>();
            headZone.ZoneType = HitZoneType.Head;
            headZone.TargetOwner = this;

            // Torso/body capsule collider extending downward from eye height
            var bodyGo = new GameObject("BodyZone");
            bodyGo.transform.SetParent(_hitboxRoot.transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, -0.75f, 0f);
            var bodyCol = bodyGo.AddComponent<CapsuleCollider>();
            bodyCol.radius = 0.28f;
            bodyCol.height = 1.35f;
            var bodyZone = bodyGo.AddComponent<HitZoneCollider>();
            bodyZone.ZoneType = HitZoneType.Body;
            bodyZone.TargetOwner = this;

            // Subtle holographic halo above the real player's head (does not obscure real body)
            var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            halo.name = "ARTeamHalo";
            halo.transform.SetParent(_hitboxRoot.transform, false);
            halo.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            halo.transform.localScale = new Vector3(0.32f, 0.015f, 0.32f);
            Destroy(halo.GetComponent<Collider>());
            _overheadHaloRenderer = halo.GetComponent<Renderer>();
            _overheadHaloRenderer.material = new Material(Shader.Find("Sprites/Default"));

            var labelGo = new GameObject("NameTag");
            labelGo.transform.SetParent(_hitboxRoot.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.46f, 0f);
            _overheadLabel = labelGo.AddComponent<TextMesh>();
            _overheadLabel.alignment = TextAlignment.Center;
            _overheadLabel.anchor = TextAnchor.MiddleCenter;
            _overheadLabel.characterSize = 0.04f;
            _overheadLabel.fontSize = 36;
        }

        private void UpdateVisualIdentity()
        {
            Color teamColor = Team switch
            {
                TeamId.Cobalt => new Color(0.15f, 0.78f, 1f, 0.85f),
                TeamId.Crimson => new Color(1f, 0.25f, 0.3f, 0.85f),
                _ => new Color(1f, 0.75f, 0.15f, 0.85f)
            };

            if (_overheadHaloRenderer != null) _overheadHaloRenderer.material.color = teamColor;
            if (_overheadLabel != null)
            {
                _overheadLabel.text = PlayerName.Value.ToString();
                _overheadLabel.color = teamColor;
            }
        }
    }
}
