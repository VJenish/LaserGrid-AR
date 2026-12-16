using System;
using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Combat;
using LaserGridAR.Core;
using LaserGridAR.Visuals;
using UnityEngine;

namespace LaserGridAR.PvE
{
    public class DroneAIController : MonoBehaviour, IDamageableTarget
    {
        public static readonly List<DroneAIController> ActiveDrones = new List<DroneAIController>();

        public string TargetId { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public bool IsBoss { get; private set; }
        public DroneArchetype DroneType { get; private set; }
        public BossArchetype BossType { get; private set; }
        public string DisplayName { get; private set; }

        public float MaxHP { get; private set; }
        public float CurrentHP { get; private set; }

        private float _moveSpeed;
        private float _preferredDist;
        private float _attackCooldown;
        private float _attackTimer;
        private float _damagePerShot;
        private float _strafeSeed;
        private float _specialTimer;
        private Transform _playerCam;
        private Action<DroneAIController> _onDestroyed;

        public void InitDrone(
            string id,
            DroneArchetype type,
            int wave,
            Transform playerCam,
            Action<DroneAIController> onDestroyed)
        {
            TargetId = id;
            IsBoss = false;
            DroneType = type;
            _playerCam = playerCam;
            _onDestroyed = onDestroyed;
            _strafeSeed = UnityEngine.Random.Range(0f, 100f);

            float waveScale = 1f + (wave - 1) * 0.14f;
            switch (type)
            {
                case DroneArchetype.Scout:
                    DisplayName = "Scout Drone";
                    MaxHP = 110f * waveScale;
                    _moveSpeed = 2.6f;
                    _preferredDist = 3.6f;
                    _attackCooldown = 2.2f;
                    _damagePerShot = 22f * (1f + wave * 0.03f);
                    break;
                case DroneArchetype.Interceptor:
                    DisplayName = "Interceptor Drone";
                    MaxHP = 185f * waveScale;
                    _moveSpeed = 3.2f;
                    _preferredDist = 4.2f;
                    _attackCooldown = 1.6f;
                    _damagePerShot = 30f * (1f + wave * 0.03f);
                    break;
                case DroneArchetype.Bomber:
                    DisplayName = "Bomber Drone";
                    MaxHP = 230f * waveScale;
                    _moveSpeed = 1.9f;
                    _preferredDist = 2.5f;
                    _attackCooldown = 2.8f;
                    _damagePerShot = 55f * (1f + wave * 0.03f);
                    break;
                default:
                    DisplayName = "Sniper Drone";
                    MaxHP = 145f * waveScale;
                    _moveSpeed = 1.5f;
                    _preferredDist = 6.2f;
                    _attackCooldown = 3.0f;
                    _damagePerShot = 65f * (1f + wave * 0.035f);
                    break;
            }

            CurrentHP = MaxHP;
            _attackTimer = UnityEngine.Random.Range(1.0f, _attackCooldown);
            if (!ActiveDrones.Contains(this)) ActiveDrones.Add(this);
            ProceduralModelFactory.BuildDroneVisuals(gameObject, type, false, BossArchetype.AegisTitan, this);
        }

        public void InitBoss(
            string id,
            BossArchetype bossType,
            int wave,
            Transform playerCam,
            Action<DroneAIController> onDestroyed)
        {
            TargetId = id;
            IsBoss = true;
            BossType = bossType;
            _playerCam = playerCam;
            _onDestroyed = onDestroyed;
            _strafeSeed = UnityEngine.Random.Range(0f, 100f);

            float waveScale = 1f + (wave / 5f) * 0.45f;
            DisplayName = bossType switch
            {
                BossArchetype.AegisTitan => "BOSS: Aegis Titan",
                BossArchetype.VortexPhantom => "BOSS: Vortex Phantom",
                BossArchetype.InfernoSiege => "BOSS: Inferno Siege",
                _ => "BOSS: Overlord Prism"
            };

            MaxHP = (bossType == BossArchetype.AegisTitan ? 1350f : 1100f) * waveScale;
            CurrentHP = MaxHP;
            _moveSpeed = bossType == BossArchetype.VortexPhantom ? 3.8f : 1.8f;
            _preferredDist = bossType == BossArchetype.VortexPhantom ? 4.2f : 5.2f;
            _attackCooldown = bossType == BossArchetype.OverlordPrism ? 1.5f : 2.1f;
            _damagePerShot = 48f * (1f + wave * 0.025f);
            _attackTimer = 1.8f;
            _specialTimer = 6.0f;

            if (!ActiveDrones.Contains(this)) ActiveDrones.Add(this);
            ProceduralModelFactory.BuildDroneVisuals(gameObject, DroneArchetype.Interceptor, true, bossType, this);
        }

        private void OnDestroy()
        {
            ActiveDrones.Remove(this);
        }

        private void Update()
        {
            if (!IsAlive || _playerCam == null) return;

            Vector3 toPlayer = _playerCam.position - transform.position;
            Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float dist = flatToPlayer.magnitude;
            Vector3 dir = dist > 0.01f ? flatToPlayer / dist : Vector3.forward;

            // Orbit / strafe movement around the player's room space
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float strafeDir = Mathf.Sin((Time.time * 0.9f) + _strafeSeed);
            Vector3 radialMove = Vector3.zero;
            if (dist > _preferredDist + 0.6f) radialMove = dir;
            else if (dist < _preferredDist - 0.6f) radialMove = -dir;

            float hoverY = _playerCam.position.y + Mathf.Sin(Time.time * 2.1f + _strafeSeed) * 0.28f + (IsBoss ? 0.35f : 0f);
            Vector3 targetMove = (radialMove + right * (strafeDir * 0.85f)).normalized * (_moveSpeed * Time.deltaTime);
            Vector3 nextPos = transform.position + targetMove;
            nextPos.y = Mathf.Lerp(transform.position.y, hoverY, Time.deltaTime * 3.5f);
            transform.position = nextPos;
            transform.LookAt(_playerCam.position);

            // Firing cadence
            _attackTimer -= Time.deltaTime;
            if (_attackTimer <= 0f)
            {
                _attackTimer = _attackCooldown;
                FireAtPlayer();
            }

            if (IsBoss)
            {
                _specialTimer -= Time.deltaTime;
                if (_specialTimer <= 0f)
                {
                    _specialTimer = 7.5f;
                    ExecuteBossSpecial(dir);
                }
            }
        }

        private void FireAtPlayer()
        {
            if (_playerCam == null) return;
            Color beamColor = IsBoss ? new Color(1f, 0.2f, 0.35f) : new Color(1f, 0.45f, 0.1f);
            Vector3 targetPoint = _playerCam.position + UnityEngine.Random.insideUnitSphere * (IsBoss ? 0.22f : 0.35f);
            LaserTracerEffect.Spawn(transform.position, targetPoint, beamColor, 0.18f, IsBoss ? 0.055f : 0.025f);

            // Slight dodge window: if player is moving quickly or behind cover, miss chance scales
            if (UnityEngine.Random.value < 0.72f)
            {
                WaveDefenseManager.Instance?.DamageSoloPlayer(_damagePerShot, transform.position);
            }
        }

        private void ExecuteBossSpecial(Vector3 dirToPlayer)
        {
            switch (BossType)
            {
                case BossArchetype.VortexPhantom:
                    // Blink-teleport laterally around player
                    Vector3 side = Vector3.Cross(Vector3.up, dirToPlayer) * (UnityEngine.Random.value > 0.5f ? 3.2f : -3.2f);
                    LaserTracerEffect.SpawnImpactBurst(transform.position, new Color(0.75f, 0.2f, 1f));
                    transform.position = _playerCam.position - dirToPlayer * 4.5f + side;
                    LaserTracerEffect.SpawnImpactBurst(transform.position, new Color(0.75f, 0.2f, 1f));
                    break;
                case BossArchetype.InfernoSiege:
                    // Explosive shockwave pulse near player's floor zone
                    Vector3 hazardCenter = _playerCam.position + UnityEngine.Random.insideUnitSphere * 1.4f;
                    hazardCenter.y = _playerCam.position.y - 0.8f;
                    LaserTracerEffect.SpawnExplosionWave(hazardCenter, 2.5f, new Color(1f, 0.35f, 0.1f));
                    if (Vector3.Distance(_playerCam.position, hazardCenter) < 2.5f)
                    {
                        WaveDefenseManager.Instance?.DamageSoloPlayer(_damagePerShot * 1.35f, hazardCenter);
                    }
                    break;
                case BossArchetype.OverlordPrism:
                    // Summon 2 Scout minions mid-fight
                    WaveDefenseManager.Instance?.SpawnBonusMinionNear(transform.position);
                    break;
                case BossArchetype.AegisTitan:
                    // Regenerative shield surge
                    CurrentHP = Mathf.Min(MaxHP, CurrentHP + MaxHP * 0.08f);
                    LaserTracerEffect.SpawnExplosionWave(transform.position, 1.4f, Color.cyan);
                    break;
            }
        }

        public void ApplyDamage(float amount, string attackerId, bool isHeadshot, Vector3 hitPoint)
        {
            if (!IsAlive) return;
            CurrentHP -= amount;
            LaserTracerEffect.SpawnImpactBurst(hitPoint, isHeadshot ? Color.yellow : Color.cyan);

            if (CurrentHP <= 0f)
            {
                IsAlive = false;
                LaserTracerEffect.SpawnExplosionWave(transform.position, IsBoss ? 2.2f : 0.9f, new Color(1f, 0.55f, 0.1f));
                _onDestroyed?.Invoke(this);
                Destroy(gameObject);
            }
        }
    }
}
