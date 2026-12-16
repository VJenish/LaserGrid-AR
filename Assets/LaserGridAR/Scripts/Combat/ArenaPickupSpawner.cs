using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using UnityEngine;

namespace LaserGridAR.Combat
{
    public class ArenaPickupItem : MonoBehaviour
    {
        public static readonly List<ArenaPickupItem> ActivePickups = new List<ArenaPickupItem>();

        public string PickupId;
        public PickupType Type;
        public bool IsAvailable { get; private set; } = true;
        private float _respawnTimer;
        private GameObject _visualRoot;

        public void Init(string id, PickupType type)
        {
            PickupId = id;
            Type = type;
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);
            BuildVisual();
        }

        private void OnDestroy()
        {
            ActivePickups.Remove(this);
        }

        private void Update()
        {
            if (!IsAvailable)
            {
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f)
                {
                    IsAvailable = true;
                    if (_visualRoot != null) _visualRoot.SetActive(true);
                }
                return;
            }

            if (_visualRoot != null)
            {
                _visualRoot.transform.Rotate(Vector3.up, 75f * Time.deltaTime);
                _visualRoot.transform.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 2.5f) * 0.12f, 0f);
            }

            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam != null)
            {
                Vector3 flatCam = new Vector3(cam.transform.position.x, transform.position.y, cam.transform.position.z);
                if (Vector3.Distance(flatCam, transform.position) <= 1.15f)
                {
                    CollectLocal();
                }
            }
        }

        private void CollectLocal()
        {
            IsAvailable = false;
            _respawnTimer = 18f;
            if (_visualRoot != null) _visualRoot.SetActive(false);

            switch (Type)
            {
                case PickupType.AmmoPack:
                    FirstPersonWeaponController.Instance?.AddReserveMagazines(2);
                    break;
                case PickupType.EnergyShield:
                    if (NetworkPlayerAvatar.LocalPlayer != null)
                        NetworkPlayerAvatar.LocalPlayer.ApplyPickupServerRpc((byte)PickupType.EnergyShield, 150f);
                    else
                        PvE.WaveDefenseManager.Instance?.AddSoloShield(150f);
                    break;
                case PickupType.HealthPack:
                    if (NetworkPlayerAvatar.LocalPlayer != null)
                        NetworkPlayerAvatar.LocalPlayer.ApplyPickupServerRpc((byte)PickupType.HealthPack, 200f);
                    else
                        PvE.WaveDefenseManager.Instance?.HealSoloPlayer(200f);
                    break;
            }
        }

        private void BuildVisual()
        {
            _visualRoot = new GameObject("PickupVisual");
            _visualRoot.transform.SetParent(transform, false);

            PrimitiveType shape = Type == PickupType.EnergyShield ? PrimitiveType.Sphere
                : Type == PickupType.HealthPack ? PrimitiveType.Cube
                : PrimitiveType.Cylinder;

            var mesh = GameObject.CreatePrimitive(shape);
            mesh.transform.SetParent(_visualRoot.transform, false);
            mesh.transform.localScale = Vector3.one * 0.28f;
            Destroy(mesh.GetComponent<Collider>());

            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = Type switch
            {
                PickupType.AmmoPack => new Color(1f, 0.85f, 0.15f),
                PickupType.EnergyShield => new Color(0.15f, 0.78f, 1f),
                PickupType.HealthPack => new Color(0.2f, 1f, 0.45f),
                _ => Color.white
            };
            mesh.GetComponent<Renderer>().material = mat;
        }
    }

    public class ArenaPickupSpawner : MonoBehaviour
    {
        public static ArenaPickupSpawner Instance { get; private set; }

        private readonly List<GameObject> _spawned = new List<GameObject>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void SpawnArenaPickups(float arenaRadius)
        {
            ClearPickups();
            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : transform;

            PickupType[] ringTypes =
            {
                PickupType.AmmoPack,
                PickupType.EnergyShield,
                PickupType.HealthPack,
                PickupType.AmmoPack,
                PickupType.EnergyShield,
                PickupType.HealthPack
            };

            float ringDist = Mathf.Clamp(arenaRadius * 0.55f, 2.2f, 6.5f);
            for (int i = 0; i < ringTypes.Length; i++)
            {
                float angle = (i / (float)ringTypes.Length) * Mathf.PI * 2f;
                Vector3 arenaPos = new Vector3(Mathf.Cos(angle) * ringDist, 1.05f, Mathf.Sin(angle) * ringDist);

                var go = new GameObject($"ARPickup_{ringTypes[i]}_{i}");
                go.transform.position = SpatialMath.ArenaToWorldPoint(origin, arenaPos);
                var item = go.AddComponent<ArenaPickupItem>();
                item.Init($"pickup_{i}", ringTypes[i]);
                _spawned.Add(go);
            }
        }

        public void ClearPickups()
        {
            foreach (var g in _spawned)
            {
                if (g != null) Destroy(g);
            }
            _spawned.Clear();
        }
    }
}
