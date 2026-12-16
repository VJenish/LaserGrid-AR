using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Combat;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using LaserGridAR.PvE;
using UnityEngine;
using UnityEngine.UI;

namespace LaserGridAR.UI
{
    /// <summary>
    /// Live top-down AR Radar / Minimap showing the local player's heading,
    /// teammates, opponents, PvE drones/bosses, floating pickups, and arena perimeter.
    /// Supports tapping to toggle between corner radar and expanded tactical map.
    /// </summary>
    public class LiveRadarMinimap : MonoBehaviour
    {
        private RectTransform _radarRoot;
        private RectTransform _radarSurface;
        private RectTransform _fovCone;
        private Text _modeLabel;
        private bool _isExpanded;
        private float _rangeMeters = 12f;

        private readonly List<Image> _blipPool = new List<Image>();
        private readonly List<RadarBlipData> _frameBlips = new List<RadarBlipData>();

        private Vector2 _compactSize = new Vector2(190f, 190f);
        private Vector2 _expandedSize = new Vector2(380f, 380f);
        private Sprite _circleSprite;

        public void BuildUI(Transform hudParent)
        {
            _circleSprite = CreateCircleSprite(64);

            var rootGo = new GameObject("LiveRadarMinimap", typeof(RectTransform), typeof(Image), typeof(Button));
            rootGo.transform.SetParent(hudParent, false);
            _radarRoot = rootGo.GetComponent<RectTransform>();
            _radarRoot.anchorMin = new Vector2(0f, 1f);
            _radarRoot.anchorMax = new Vector2(0f, 1f);
            _radarRoot.pivot = new Vector2(0f, 1f);
            _radarRoot.anchoredPosition = new Vector2(22f, -22f);
            _radarRoot.sizeDelta = _compactSize;

            var bg = rootGo.GetComponent<Image>();
            bg.sprite = _circleSprite;
            bg.color = new Color(0.03f, 0.08f, 0.14f, 0.84f);

            var btn = rootGo.GetComponent<Button>();
            btn.onClick.AddListener(ToggleExpand);

            // Inner radar rings
            CreateRing(_radarRoot, 0.96f, new Color(0.15f, 0.88f, 1f, 0.55f));
            CreateRing(_radarRoot, 0.55f, new Color(0.15f, 0.88f, 1f, 0.20f));

            // Blip surface
            var surfaceGo = new GameObject("BlipSurface", typeof(RectTransform));
            surfaceGo.transform.SetParent(_radarRoot, false);
            _radarSurface = surfaceGo.GetComponent<RectTransform>();
            _radarSurface.anchorMin = Vector2.zero;
            _radarSurface.anchorMax = Vector2.one;
            _radarSurface.offsetMin = Vector2.zero;
            _radarSurface.offsetMax = Vector2.zero;

            // Player center dot & FOV indicator
            var fovGo = new GameObject("PlayerFOV", typeof(RectTransform), typeof(Image));
            fovGo.transform.SetParent(_radarRoot, false);
            _fovCone = fovGo.GetComponent<RectTransform>();
            _fovCone.sizeDelta = new Vector2(28f, 44f);
            _fovCone.anchoredPosition = new Vector2(0f, 16f);
            fovGo.GetComponent<Image>().color = new Color(0.2f, 0.95f, 1f, 0.22f);

            var selfDot = new GameObject("SelfDot", typeof(RectTransform), typeof(Image));
            selfDot.transform.SetParent(_radarRoot, false);
            var selfRect = selfDot.GetComponent<RectTransform>();
            selfRect.sizeDelta = new Vector2(12f, 12f);
            var selfImg = selfDot.GetComponent<Image>();
            selfImg.sprite = _circleSprite;
            selfImg.color = Color.white;

            // Label
            var lblGo = new GameObject("RadarLabel", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(_radarRoot, false);
            var lblRect = lblGo.GetComponent<RectTransform>();
            lblRect.anchorMin = new Vector2(0f, 0f);
            lblRect.anchorMax = new Vector2(1f, 0f);
            lblRect.anchoredPosition = new Vector2(0f, -14f);
            lblRect.sizeDelta = new Vector2(0f, 22f);
            _modeLabel = lblGo.GetComponent<Text>();
            _modeLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _modeLabel.fontSize = 13;
            _modeLabel.alignment = TextAnchor.MiddleCenter;
            _modeLabel.color = new Color(0.75f, 0.95f, 1f);
            _modeLabel.text = "RADAR [TAP TO EXPAND]";
        }

        public void ToggleExpand()
        {
            _isExpanded = !_isExpanded;
            _radarRoot.sizeDelta = _isExpanded ? _expandedSize : _compactSize;
            _modeLabel.text = _isExpanded ? "TACTICAL MAP [TAP TO SHRINK]" : "RADAR [TAP TO EXPAND]";
        }

        private void Update()
        {
            if (_radarRoot == null || !gameObject.activeInHierarchy) return;

            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam == null) return;

            Transform origin = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaOrigin : null;
            _rangeMeters = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaRadiusMeters : 12f;

            Vector3 selfArenaPos = SpatialMath.WorldToArenaPoint(origin, cam.transform.position);
            float selfArenaYaw = SpatialMath.WorldYawToArenaYaw(origin, cam.transform.forward);

            _frameBlips.Clear();
            CollectPlayerBlips(origin, selfArenaPos);
            CollectDroneBlips(origin);
            CollectPickupBlips(origin);

            EnsurePoolSize(_frameBlips.Count);
            float halfRadiusPx = (_radarRoot.sizeDelta.x * 0.5f) - 10f;

            for (int i = 0; i < _blipPool.Count; i++)
            {
                Image img = _blipPool[i];
                if (i >= _frameBlips.Count)
                {
                    img.gameObject.SetActive(false);
                    continue;
                }

                RadarBlipData b = _frameBlips[i];
                Vector2 norm = SpatialMath.ProjectToPlayerRadar(
                    selfArenaPos, selfArenaYaw, b.ArenaPosition, _rangeMeters, out bool clamped);

                img.gameObject.SetActive(true);
                img.rectTransform.anchoredPosition = norm * halfRadiusPx;

                float size = b.Kind switch
                {
                    RadarBlipKind.Boss => 18f,
                    RadarBlipKind.Enemy => 12f,
                    RadarBlipKind.Teammate => 12f,
                    RadarBlipKind.Drone => 10f,
                    _ => 8f
                };
                if (clamped) size *= 0.85f;
                img.rectTransform.sizeDelta = new Vector2(size, size);

                Color c = b.CustomColor;
                c.a *= b.PingAlpha;
                img.color = c;
            }
        }

        private void CollectPlayerBlips(Transform origin, Vector3 selfArenaPos)
        {
            var local = NetworkPlayerAvatar.LocalPlayer;
            RadarVisibilityMode visMode = NetworkMatchManager.Instance != null
                ? NetworkMatchManager.Instance.CurrentRadarMode
                : RadarVisibilityMode.AlwaysVisible;

            foreach (var p in NetworkPlayerAvatar.AllPlayers)
            {
                if (p == null || p == local || !p.IsAlive) continue;

                bool isTeammate = local != null && local.Team != TeamId.None && p.Team == local.Team;
                if (!isTeammate)
                {
                    // Concealed in volumetric smoke
                    if (Time.time < p.SmokeConcealedUntil) continue;

                    if (visMode == RadarVisibilityMode.PingOnFire && Time.time - p.LastFiredTime > 3.0f)
                        continue;

                    if (visMode == RadarVisibilityMode.ProximityOnly &&
                        Vector3.Distance(selfArenaPos, p.ArenaPosition.Value) > 8f)
                        continue;
                }

                float alpha = (!isTeammate && visMode == RadarVisibilityMode.PingOnFire)
                    ? Mathf.Clamp01(1f - ((Time.time - p.LastFiredTime) / 3.0f))
                    : 1f;

                _frameBlips.Add(new RadarBlipData
                {
                    Id = p.TargetId,
                    Kind = isTeammate ? RadarBlipKind.Teammate : RadarBlipKind.Enemy,
                    ArenaPosition = p.ArenaPosition.Value,
                    ArenaYawDegrees = p.ArenaYaw.Value,
                    PingAlpha = alpha,
                    CustomColor = isTeammate ? new Color(0.15f, 0.85f, 1f) : new Color(1f, 0.22f, 0.28f)
                });
            }
        }

        private void CollectDroneBlips(Transform origin)
        {
            foreach (var d in DroneAIController.ActiveDrones)
            {
                if (d == null || !d.IsAlive) continue;
                _frameBlips.Add(new RadarBlipData
                {
                    Id = d.TargetId,
                    Kind = d.IsBoss ? RadarBlipKind.Boss : RadarBlipKind.Drone,
                    ArenaPosition = SpatialMath.WorldToArenaPoint(origin, d.transform.position),
                    PingAlpha = 1f,
                    CustomColor = d.IsBoss ? new Color(0.95f, 0.2f, 1f) : new Color(1f, 0.65f, 0.1f)
                });
            }
        }

        private void CollectPickupBlips(Transform origin)
        {
            foreach (var pk in ArenaPickupItem.ActivePickups)
            {
                if (pk == null || !pk.IsAvailable) continue;
                Color c = pk.Type switch
                {
                    PickupType.AmmoPack => new Color(1f, 0.9f, 0.2f),
                    PickupType.EnergyShield => new Color(0.2f, 0.85f, 1f),
                    _ => new Color(0.25f, 1f, 0.45f)
                };
                _frameBlips.Add(new RadarBlipData
                {
                    Id = pk.PickupId,
                    Kind = RadarBlipKind.Pickup,
                    ArenaPosition = SpatialMath.WorldToArenaPoint(origin, pk.transform.position),
                    PingAlpha = 0.9f,
                    CustomColor = c
                });
            }
        }

        private void EnsurePoolSize(int count)
        {
            while (_blipPool.Count < count)
            {
                var go = new GameObject($"RadarBlip_{_blipPool.Count}", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_radarSurface, false);
                var img = go.GetComponent<Image>();
                img.sprite = _circleSprite;
                go.SetActive(false);
                _blipPool.Add(img);
            }
        }

        private void CreateRing(Transform parent, float scaleRatio, Color color)
        {
            var go = new GameObject("RadarRing", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f - scaleRatio * 0.5f, 0.5f - scaleRatio * 0.5f);
            rect.anchorMax = new Vector2(0.5f + scaleRatio * 0.5f, 0.5f + scaleRatio * 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = _circleSprite;
            img.color = color;
            img.type = Image.Type.Simple;
        }

        private static Sprite CreateCircleSprite(int res)
        {
            Texture2D tex = new Texture2D(res, res, TextureFormat.ARGB32, false);
            float r = res * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
                    float alpha = Mathf.Clamp01(r - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
        }
    }
}
