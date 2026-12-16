using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace LaserGridAR.AR
{
    /// <summary>
    /// Locks a shared 3D ArenaOrigin across all players in a room so hitboxes,
    /// projectiles, pickups, and the live radar map line up with the real physical room.
    /// Supports both Shared Target Image / QR Marker scanning and Instant Manual Origin Lock.
    /// </summary>
    public class SharedOriginCalibrator : MonoBehaviour
    {
        public static SharedOriginCalibrator Instance { get; private set; }

        [Header("Origin & Boundary")]
        public Transform ArenaOrigin;
        public float ArenaRadiusMeters = 12f;

        private LineRenderer _boundaryRing;
        private GameObject _originBeacon;
        private bool _isCalibrated;
        private bool _listeningForMarker;

        public bool IsCalibrated => _isCalibrated;
        public event Action OnOriginCalibrated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (ArenaOrigin == null)
            {
                var go = new GameObject("ArenaOrigin");
                ArenaOrigin = go.transform;
            }

            CreateBoundaryVisualizer();
        }

        private void OnEnable()
        {
            var mgr = ARSessionController.Instance != null ? ARSessionController.Instance.TrackedImageManager : null;
            if (mgr != null)
            {
                mgr.trackedImagesChanged += OnTrackedImagesChanged;
            }
        }

        private void OnDisable()
        {
            var mgr = ARSessionController.Instance != null ? ARSessionController.Instance.TrackedImageManager : null;
            if (mgr != null)
            {
                mgr.trackedImagesChanged -= OnTrackedImagesChanged;
            }
        }

        public void BeginCalibration(float arenaRadiusMeters)
        {
            ArenaRadiusMeters = Mathf.Max(4f, arenaRadiusMeters);
            _isCalibrated = false;
            _listeningForMarker = true;
            UpdateBoundaryRing();

            var mgr = ARSessionController.Instance != null ? ARSessionController.Instance.TrackedImageManager : null;
            if (mgr != null)
            {
                mgr.trackedImagesChanged -= OnTrackedImagesChanged;
                mgr.trackedImagesChanged += OnTrackedImagesChanged;
                mgr.enabled = true;
            }
        }

        /// <summary>
        /// Locks the shared ArenaOrigin directly in front of the player's current pose
        /// (aligned to horizontal up, facing the player's forward yaw).
        /// Useful outdoors or when players don't have a printed/displayed QR marker.
        /// </summary>
        public void CalibrateManuallyAtCurrentPose()
        {
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam == null) return;

            Vector3 flatForward = cam.transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            float floorY = ARSessionController.Instance != null
                ? ARSessionController.Instance.FloorElevationY
                : cam.transform.position.y - 1.55f;

            Vector3 originPos = new Vector3(cam.transform.position.x, floorY, cam.transform.position.z);
            ApplyOriginPose(originPos, Quaternion.LookRotation(flatForward, Vector3.up));
        }

        private void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs args)
        {
            if (!_listeningForMarker) return;

            foreach (var img in args.added)
            {
                TryLockFromTrackedImage(img);
            }
            foreach (var img in args.updated)
            {
                TryLockFromTrackedImage(img);
            }
        }

        private void TryLockFromTrackedImage(ARTrackedImage img)
        {
            if (img.trackingState != TrackingState.Tracking) return;

            // Flatten rotation around global Y so the arena floor stays level
            Vector3 forward = img.transform.up;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = img.transform.forward;
                forward.y = 0f;
            }
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

            ApplyOriginPose(img.transform.position, Quaternion.LookRotation(forward.normalized, Vector3.up));
        }

        private void ApplyOriginPose(Vector3 pos, Quaternion rot)
        {
            ArenaOrigin.SetPositionAndRotation(pos, rot);
            _isCalibrated = true;
            _listeningForMarker = false;
            UpdateBoundaryRing();
            if (_originBeacon != null) _originBeacon.SetActive(true);
            OnOriginCalibrated?.Invoke();
        }

        private void CreateBoundaryVisualizer()
        {
            _originBeacon = new GameObject("ArenaOriginBeacon");
            _originBeacon.transform.SetParent(ArenaOrigin, false);

            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "CenterAnchorPin";
            pillar.transform.SetParent(_originBeacon.transform, false);
            pillar.transform.localScale = new Vector3(0.08f, 0.25f, 0.08f);
            pillar.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            Destroy(pillar.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = new Color(0.1f, 0.95f, 1f, 0.65f);
            pillar.GetComponent<Renderer>().material = mat;

            var ringGo = new GameObject("BoundaryRing");
            ringGo.transform.SetParent(ArenaOrigin, false);
            _boundaryRing = ringGo.AddComponent<LineRenderer>();
            _boundaryRing.useWorldSpace = false;
            _boundaryRing.loop = true;
            _boundaryRing.startWidth = 0.04f;
            _boundaryRing.endWidth = 0.04f;
            _boundaryRing.material = new Material(Shader.Find("Sprites/Default"));
            _boundaryRing.startColor = new Color(0.1f, 0.95f, 1f, 0.55f);
            _boundaryRing.endColor = new Color(0.1f, 0.95f, 1f, 0.55f);
            _originBeacon.SetActive(false);
        }

        private void UpdateBoundaryRing()
        {
            if (_boundaryRing == null) return;
            const int segments = 64;
            _boundaryRing.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                _boundaryRing.SetPosition(i, new Vector3(
                    Mathf.Cos(angle) * ArenaRadiusMeters,
                    0.02f,
                    Mathf.Sin(angle) * ArenaRadiusMeters));
            }
        }
    }
}
