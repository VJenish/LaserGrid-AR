using System;
using LaserGridAR.AR;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using LaserGridAR.Visuals;
using UnityEngine;

namespace LaserGridAR.Combat
{
    /// <summary>
    /// First-person AR weapon viewmodel controller:
    /// - Virtual hands/arms + modular 3D gun + Gunsmith attachments in lower-right foreground
    /// - Device-motion/gyro weapon sway, recoil kick & recovery, ADS optic zoom
    /// - Primary / Secondary weapon swap, ammo & heat tracking, reload & laser projectile firing
    /// </summary>
    public class FirstPersonWeaponController : MonoBehaviour
    {
        public static FirstPersonWeaponController Instance { get; private set; }

        [Header("Camera & Viewmodel")]
        public Camera PlayerCamera;
        public Transform ViewmodelAnchor;

        private float _baseFov = 60f;
        private Vector3 _hipLocalPos = new Vector3(0.24f, -0.22f, 0.45f);
        private Vector3 _adsLocalPos = new Vector3(0f, -0.115f, 0.34f);

        private WeaponSlot _activeSlot = WeaponSlot.Primary;
        private WeaponDefinition _primaryDef;
        private WeaponDefinition _secondaryDef;
        private WeaponComputedStats _primaryStats;
        private WeaponComputedStats _secondaryStats;

        private int _primaryMag;
        private int _primaryReserve;
        private int _secondaryMag;
        private int _secondaryReserve;

        private float _nextFireTime;
        private float _reloadTimer;
        private bool _isReloading;
        private bool _isFiringHeld;
        private bool _isADS;
        private float _heat01;
        private Vector3 _recoilOffset;
        private Vector3 _recoilRot;
        private Quaternion _lastCamRot;

        private GameObject _currentViewmodelGo;
        private Transform _muzzlePoint;
        private Light _muzzleFlashLight;
        private LineRenderer _tacticalLaserLine;
        private float _muzzleFlashTimer;

        public WeaponDefinition ActiveWeapon => _activeSlot == WeaponSlot.Primary ? _primaryDef : _secondaryDef;
        public WeaponComputedStats ActiveStats => _activeSlot == WeaponSlot.Primary ? _primaryStats : _secondaryStats;
        public WeaponSlot ActiveSlot => _activeSlot;
        public int CurrentMag => _activeSlot == WeaponSlot.Primary ? _primaryMag : _secondaryMag;
        public int CurrentReserve => _activeSlot == WeaponSlot.Primary ? _primaryReserve : _secondaryReserve;
        public bool IsReloading => _isReloading;
        public bool IsADS => _isADS;
        public float Heat01 => _heat01;
        public float CurrentSpreadDegrees => ActiveStats.RecoilSpread * (_isADS ? 0.35f : 1f) + _recoilOffset.magnitude * 6f;

        public event Action<bool> OnHitMarker; // true = headshot
        public event Action OnWeaponFired;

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
            if (PlayerCamera == null)
            {
                PlayerCamera = ARSessionController.Instance != null
                    ? ARSessionController.Instance.ARCamera
                    : Camera.main;
            }

            if (PlayerCamera != null)
            {
                _baseFov = PlayerCamera.fieldOfView;
                _lastCamRot = PlayerCamera.transform.rotation;

                if (ViewmodelAnchor == null)
                {
                    var anchorGo = new GameObject("FirstPersonViewmodelAnchor");
                    anchorGo.transform.SetParent(PlayerCamera.transform, false);
                    anchorGo.transform.localPosition = _hipLocalPos;
                    ViewmodelAnchor = anchorGo.transform;
                }
            }

            LoadLoadoutFromProfile();
        }

        public void LoadLoadoutFromProfile()
        {
            var profile = SaveSystem.Load();
            bool armoryRules = NetworkMatchManager.Instance == null || NetworkMatchManager.Instance.ArmoryRulesEnabled.Value;

            _primaryDef = WeaponCatalog.GetWeapon(profile.PrimaryWeaponId);
            _secondaryDef = WeaponCatalog.GetWeapon(profile.SecondaryWeaponId);

            var primaryCfg = SaveSystem.GetOrCreateWeaponConfig(profile, _primaryDef.Id);
            var secondaryCfg = SaveSystem.GetOrCreateWeaponConfig(profile, _secondaryDef.Id);

            _primaryStats = GunsmithCalculator.ComputeStats(_primaryDef, primaryCfg.GetAttachmentIds(), primaryCfg.TracerId, armoryRules);
            _secondaryStats = GunsmithCalculator.ComputeStats(_secondaryDef, secondaryCfg.GetAttachmentIds(), secondaryCfg.TracerId, armoryRules);

            _primaryMag = _primaryStats.MagazineSize;
            _primaryReserve = _primaryStats.MagazineSize * _primaryStats.StartingReserveMags;
            _secondaryMag = _secondaryStats.MagazineSize;
            _secondaryReserve = _secondaryStats.MagazineSize * _secondaryStats.StartingReserveMags;

            RebuildActiveViewmodel();
        }

        private void Update()
        {
            if (PlayerCamera == null || ViewmodelAnchor == null) return;

            // Cool weapon heat over time
            _heat01 = Mathf.Max(0f, _heat01 - ActiveStats.CooldownPerSecond * Time.deltaTime);

            // Handle reload timer
            if (_isReloading)
            {
                _reloadTimer -= Time.deltaTime;
                if (_reloadTimer <= 0f)
                {
                    FinishReload();
                }
            }

            // Handle automatic fire while FIRE button is held
            if (_isFiringHeld && ActiveWeapon != null && ActiveWeapon.IsAutomatic)
            {
                TryFireOnce();
            }

            // Smooth ADS interpolation & camera zoom
            Vector3 targetPos = _isADS ? _adsLocalPos : _hipLocalPos;
            float targetFov = _isADS ? ActiveStats.AdsZoomFov : _baseFov;
            PlayerCamera.fieldOfView = Mathf.Lerp(PlayerCamera.fieldOfView, targetFov, Time.deltaTime * 12f);

            // Device motion sway from delta rotation
            Quaternion deltaRot = PlayerCamera.transform.rotation * Quaternion.Inverse(_lastCamRot);
            deltaRot.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            Vector3 sway = Vector3.ClampMagnitude(axis * (angle * 0.0012f), 0.025f);
            _lastCamRot = PlayerCamera.transform.rotation;

            // Recoil recovery
            _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, Time.deltaTime * 11f);
            _recoilRot = Vector3.Lerp(_recoilRot, Vector3.zero, Time.deltaTime * 10f);

            Vector3 reloadDip = _isReloading ? new Vector3(0f, -0.14f, 0f) : Vector3.zero;
            ViewmodelAnchor.localPosition = Vector3.Lerp(
                ViewmodelAnchor.localPosition,
                targetPos + _recoilOffset + sway + reloadDip,
                Time.deltaTime * 14f);
            ViewmodelAnchor.localRotation = Quaternion.Slerp(
                ViewmodelAnchor.localRotation,
                Quaternion.Euler(_recoilRot + (_isReloading ? new Vector3(28f, -15f, 12f) : Vector3.zero)),
                Time.deltaTime * 14f);

            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f && _muzzleFlashLight != null)
                {
                    _muzzleFlashLight.enabled = false;
                }
            }

            UpdateTacticalLaserBeam();
        }

        public void SetFireHeld(bool held)
        {
            _isFiringHeld = held;
            if (held)
            {
                TryFireOnce();
            }
        }

        public void ToggleADS()
        {
            _isADS = !_isADS;
        }

        public void SetADS(bool ads) => _isADS = ads;

        public void SwapWeapon()
        {
            _isReloading = false;
            _isADS = false;
            _activeSlot = _activeSlot == WeaponSlot.Primary ? WeaponSlot.Secondary : WeaponSlot.Primary;
            RebuildActiveViewmodel();
        }

        public void BeginReload()
        {
            if (_isReloading) return;
            if (CurrentMag >= ActiveStats.MagazineSize || CurrentReserve <= 0) return;
            _isReloading = true;
            _isADS = false;
            _reloadTimer = ActiveStats.ReloadTimeSeconds;
        }

        public void InstantCooldownReset()
        {
            _heat01 = 0f;
            if (_isReloading)
            {
                FinishReload();
            }
            else if (CurrentMag < ActiveStats.MagazineSize && CurrentReserve > 0)
            {
                FinishReload();
            }
        }

        public void AddReserveMagazines(int mags)
        {
            if (_activeSlot == WeaponSlot.Primary)
                _primaryReserve += ActiveStats.MagazineSize * mags;
            else
                _secondaryReserve += ActiveStats.MagazineSize * mags;
        }

        private void FinishReload()
        {
            _isReloading = false;
            int needed = ActiveStats.MagazineSize - CurrentMag;
            int take = Mathf.Min(needed, CurrentReserve);
            if (_activeSlot == WeaponSlot.Primary)
            {
                _primaryMag += take;
                _primaryReserve -= take;
            }
            else
            {
                _secondaryMag += take;
                _secondaryReserve -= take;
            }
        }

        private void TryFireOnce()
        {
            if (NetworkMatchManager.Instance != null &&
                NetworkMatchManager.Instance.CurrentPhase != MatchPhase.InProgress)
            {
                return;
            }

            if (_isReloading) return;
            if (Time.time < _nextFireTime) return;
            if (CurrentMag <= 0)
            {
                BeginReload();
                return;
            }

            float fireInterval = 60f / Mathf.Max(30f, ActiveStats.FireRateRPM);
            _nextFireTime = Time.time + fireInterval;

            if (_activeSlot == WeaponSlot.Primary) _primaryMag--;
            else _secondaryMag--;

            _heat01 = Mathf.Clamp01(_heat01 + ActiveStats.HeatPerShot);

            // Apply viewmodel recoil kick & climb
            float kick = ActiveStats.RecoilKick * (_isADS ? 0.65f : 1f);
            _recoilOffset += new Vector3(UnityEngine.Random.Range(-0.008f, 0.008f), 0.012f * kick, -0.04f * kick);
            _recoilRot += new Vector3(-2.6f * kick, UnityEngine.Random.Range(-0.8f, 0.8f), 0f);

            if (_muzzleFlashLight != null)
            {
                _muzzleFlashLight.enabled = true;
                _muzzleFlashTimer = 0.045f;
            }

            // Raycast hit detection from center reticle
            Ray camRay = new Ray(PlayerCamera.transform.position, PlayerCamera.transform.forward);
            string localId = NetworkPlayerAvatar.LocalPlayer != null ? NetworkPlayerAvatar.LocalPlayer.TargetId : "local_solo";
            RaycastCombatResult hit = ARHitDetectionService.FireRay(
                camRay, ActiveStats.EffectiveRangeMeters, localId, CurrentSpreadDegrees);

            Vector3 muzzleWorld = _muzzlePoint != null ? _muzzlePoint.position : PlayerCamera.transform.position + PlayerCamera.transform.right * 0.15f;
            LaserTracerEffect.Spawn(muzzleWorld, hit.HitPoint, ActiveStats.TracerColor);

            if (NetworkPlayerAvatar.LocalPlayer != null)
            {
                NetworkPlayerAvatar.LocalPlayer.MarkFiredWeapon();
                Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
                NetworkPlayerAvatar.LocalPlayer.BroadcastTracerServerRpc(
                    SpatialMath.WorldToArenaPoint(origin, muzzleWorld),
                    SpatialMath.WorldToArenaPoint(origin, hit.HitPoint),
                    ActiveStats.TracerColor);
            }

            if (ActiveStats.IsExplosive)
            {
                DetonateExplosiveShot(hit.HitPoint, ActiveStats.BlastRadius, ActiveStats.Damage, ActiveStats.TracerColor, localId);
            }
            else if (hit.Damageable != null)
            {
                float dmg = ActiveStats.Damage * (hit.IsHeadshot ? ActiveStats.HeadshotMultiplier : 1f);
                hit.Damageable.ApplyDamage(dmg, localId, hit.IsHeadshot, hit.HitPoint);
                OnHitMarker?.Invoke(hit.IsHeadshot);
            }

            OnWeaponFired?.Invoke();
        }

        private void DetonateExplosiveShot(Vector3 center, float radius, float maxDamage, Color color, string attackerId)
        {
            LaserTracerEffect.SpawnExplosionWave(center, radius, color);
            Collider[] cols = Physics.OverlapSphere(center, radius);
            var damagedIds = new System.Collections.Generic.HashSet<string>();

            foreach (var c in cols)
            {
                var dmgTarget = c.GetComponentInParent<IDamageableTarget>();
                if (dmgTarget == null || !dmgTarget.IsAlive || damagedIds.Contains(dmgTarget.TargetId)) continue;
                damagedIds.Add(dmgTarget.TargetId);

                float dist = Vector3.Distance(center, c.ClosestPoint(center));
                float falloff = Mathf.Clamp01(1f - (dist / radius) * 0.7f);
                dmgTarget.ApplyDamage(maxDamage * falloff, attackerId, false, center);
                if (dmgTarget.TargetId != attackerId) OnHitMarker?.Invoke(false);
            }
        }

        private void RebuildActiveViewmodel()
        {
            if (ViewmodelAnchor == null) return;
            if (_currentViewmodelGo != null) Destroy(_currentViewmodelGo);

            var profile = SaveSystem.Load();
            var cfg = SaveSystem.GetOrCreateWeaponConfig(profile, ActiveWeapon.Id);

            _currentViewmodelGo = ProceduralModelFactory.CreateFirstPersonWeaponWithHands(
                ActiveWeapon,
                cfg,
                out _muzzlePoint,
                out _muzzleFlashLight,
                out _tacticalLaserLine);
            _currentViewmodelGo.transform.SetParent(ViewmodelAnchor, false);
        }

        private void UpdateTacticalLaserBeam()
        {
            if (_tacticalLaserLine == null || _muzzlePoint == null || PlayerCamera == null) return;
            _tacticalLaserLine.SetPosition(0, _muzzlePoint.position);
            Ray r = new Ray(PlayerCamera.transform.position, PlayerCamera.transform.forward);
            if (Physics.Raycast(r, out RaycastHit hit, 25f))
                _tacticalLaserLine.SetPosition(1, hit.point);
            else
                _tacticalLaserLine.SetPosition(1, r.origin + r.direction * 25f);
        }
    }
}
