using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using UnityEngine;

namespace LaserGridAR.Combat
{
    /// <summary>
    /// Handles throwable/deployable tactical gear:
    /// Frag Grenade, Plasma Rocket, Flashbang, Volumetric Smoke Grenade, and Cooldown Device.
    /// </summary>
    public class TacticalGearController : MonoBehaviour
    {
        public static TacticalGearController Instance { get; private set; }

        public TacticalType EquippedTactical { get; private set; }
        public int ChargesRemaining { get; private set; }
        public float CooldownRemaining { get; private set; }

        private TacticalDefinition _def;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            RefreshFromProfile();
        }

        public void RefreshFromProfile()
        {
            var p = SaveSystem.Load();
            EquippedTactical = p.EquippedTactical;
            _def = WeaponCatalog.GetTactical(EquippedTactical);
            ChargesRemaining = _def.MaxCharges;
            CooldownRemaining = 0f;
        }

        private void Update()
        {
            if (_def == null) return;
            if (ChargesRemaining < _def.MaxCharges)
            {
                CooldownRemaining -= Time.deltaTime;
                if (CooldownRemaining <= 0f)
                {
                    ChargesRemaining++;
                    CooldownRemaining = ChargesRemaining < _def.MaxCharges ? _def.CooldownSeconds : 0f;
                }
            }
        }

        public bool TryUseTactical()
        {
            if (_def == null || ChargesRemaining <= 0) return false;
            if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.CurrentPhase != MatchPhase.InProgress)
                return false;

            ChargesRemaining--;
            if (CooldownRemaining <= 0f) CooldownRemaining = _def.CooldownSeconds;

            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam == null) return false;

            if (EquippedTactical == TacticalType.CooldownDevice)
            {
                FirstPersonWeaponController.Instance?.InstantCooldownReset();
                LaserTracerEffect.SpawnImpactBurst(cam.transform.position + cam.transform.forward * 0.45f, Color.cyan);
                return true;
            }

            string attackerId = NetworkPlayerAvatar.LocalPlayer != null ? NetworkPlayerAvatar.LocalPlayer.TargetId : "local_solo";
            Vector3 spawnPos = cam.transform.position + cam.transform.forward * 0.5f;
            Vector3 launchDir = cam.transform.forward;

            SpawnTacticalProjectile(EquippedTactical, _def, spawnPos, launchDir, attackerId);
            return true;
        }

        private void SpawnTacticalProjectile(TacticalType type, TacticalDefinition def, Vector3 startPos, Vector3 dir, string attackerId)
        {
            var proj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            proj.name = $"Tactical_{type}";
            proj.transform.position = startPos;
            proj.transform.localScale = Vector3.one * (type == TacticalType.PlasmaRocket ? 0.14f : 0.12f);

            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = type switch
            {
                TacticalType.FragGrenade => new Color(1f, 0.45f, 0.1f),
                TacticalType.PlasmaRocket => new Color(1f, 0.2f, 0.2f),
                TacticalType.Flashbang => Color.white,
                TacticalType.SmokeGrenade => new Color(0.65f, 0.72f, 0.78f),
                _ => Color.cyan
            };
            proj.GetComponent<Renderer>().material = mat;

            var rb = proj.AddComponent<Rigidbody>();
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            if (type == TacticalType.PlasmaRocket)
            {
                rb.useGravity = false;
                rb.velocity = dir * 24f;
            }
            else
            {
                rb.useGravity = true;
                rb.velocity = dir * 9.5f + Vector3.up * 2.5f;
            }

            var behavior = proj.AddComponent<TacticalProjectileBehaviour>();
            behavior.Initialize(type, def, attackerId);
        }
    }

    public class TacticalProjectileBehaviour : MonoBehaviour
    {
        private TacticalType _type;
        private TacticalDefinition _def;
        private string _attackerId;
        private float _timer;
        private bool _detonated;

        public void Initialize(TacticalType type, TacticalDefinition def, string attackerId)
        {
            _type = type;
            _def = def;
            _attackerId = attackerId;
            _timer = type == TacticalType.PlasmaRocket ? 3.5f : def.DurationSeconds;
        }

        private void Update()
        {
            if (_detonated) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                Detonate();
            }
        }

        private void OnCollisionEnter(Collision other)
        {
            if (_detonated) return;
            if (_type == TacticalType.PlasmaRocket)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            _detonated = true;
            Vector3 pos = transform.position;

            if (_type == TacticalType.SmokeGrenade)
            {
                SpawnVolumetricSmoke(pos, _def.RadiusMeters, _def.DurationSeconds);
            }
            else if (_type == TacticalType.Flashbang)
            {
                LaserTracerEffect.SpawnExplosionWave(pos, _def.RadiusMeters, Color.white);
                if (NetworkPlayerAvatar.LocalPlayer != null)
                {
                    Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
                    NetworkPlayerAvatar.LocalPlayer.TriggerFlashbangClientRpcServerRpc(
                        SpatialMath.WorldToArenaPoint(origin, pos), _def.RadiusMeters);
                }
            }
            else
            {
                Color blastColor = _type == TacticalType.PlasmaRocket ? new Color(1f, 0.2f, 0.1f) : new Color(1f, 0.55f, 0.15f);
                LaserTracerEffect.SpawnExplosionWave(pos, _def.RadiusMeters, blastColor);

                Collider[] hits = Physics.OverlapSphere(pos, _def.RadiusMeters);
                var hitIds = new HashSet<string>();
                foreach (var c in hits)
                {
                    var dmg = c.GetComponentInParent<IDamageableTarget>();
                    if (dmg == null || !dmg.IsAlive || hitIds.Contains(dmg.TargetId)) continue;
                    hitIds.Add(dmg.TargetId);
                    float dist = Vector3.Distance(pos, c.ClosestPoint(pos));
                    float falloff = Mathf.Clamp01(1f - (dist / _def.RadiusMeters) * 0.65f);
                    dmg.ApplyDamage(_def.Damage * falloff, _attackerId, false, pos);
                }
            }

            Destroy(gameObject);
        }

        private static void SpawnVolumetricSmoke(Vector3 pos, float radius, float duration)
        {
            var root = new GameObject("VolumetricSmokeCloud");
            root.transform.position = pos;
            root.tag = "SmokeCloud";

            var sphereCol = root.AddComponent<SphereCollider>();
            sphereCol.isTrigger = true;
            sphereCol.radius = radius;

            // Layered translucent billboards simulating volumetric AR smoke
            for (int i = 0; i < 7; i++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.transform.SetParent(root.transform, false);
                puff.transform.localPosition = Random.insideUnitSphere * (radius * 0.45f);
                puff.transform.localScale = Vector3.one * Random.Range(radius * 0.7f, radius * 1.15f);
                Destroy(puff.GetComponent<Collider>());
                var mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = new Color(0.75f, 0.8f, 0.85f, 0.34f);
                puff.GetComponent<Renderer>().material = mat;
            }

            var cloud = root.AddComponent<SmokeCloudVolume>();
            cloud.RemainingTime = duration;
        }
    }

    public class SmokeCloudVolume : MonoBehaviour
    {
        public float RemainingTime = 10f;

        private void Update()
        {
            RemainingTime -= Time.deltaTime;
            transform.Rotate(Vector3.up, 12f * Time.deltaTime);
            if (RemainingTime <= 0f) Destroy(gameObject);
        }

        private void OnTriggerStay(Collider other)
        {
            var player = other.GetComponentInParent<NetworkPlayerAvatar>();
            if (player != null)
            {
                player.MarkInsideSmoke(0.5f);
            }
        }
    }
}
