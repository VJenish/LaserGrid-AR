using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace LaserGridAR.AR
{
    /// <summary>
    /// Controls the ARFoundation session, camera pass-through, plane detection,
    /// human/environment occlusion, and provides an Editor mouse+WASD fallback for rapid iteration.
    /// </summary>
    public class ARSessionController : MonoBehaviour
    {
        public static ARSessionController Instance { get; private set; }

        [Header("AR References")]
        public ARSession ARSession;
        public XROrigin XROrigin;
        public Camera ARCamera;
        public ARCameraManager CameraManager;
        public ARRaycastManager RaycastManager;
        public ARPlaneManager PlaneManager;
        public AROcclusionManager OcclusionManager;
        public ARTrackedImageManager TrackedImageManager;

        [Header("Editor Fallback")]
        [SerializeField] private float _editorMoveSpeed = 3.5f;
        [SerializeField] private float _editorLookSensitivity = 2.0f;

        private readonly List<ARRaycastHit> _raycastHits = new List<ARRaycastHit>();
        private float _yaw;
        private float _pitch;

        public bool IsARTrackingActive =>
            ARSession.state == ARSessionState.SessionTracking || Application.isEditor;

        public float FloorElevationY { get; private set; }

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
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (OcclusionManager != null)
            {
                OcclusionManager.requestedHumanStencilMode = HumanSegmentationStencilMode.Fastest;
                OcclusionManager.requestedHumanDepthMode = HumanSegmentationDepthMode.Fastest;
                OcclusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            }

            if (PlaneManager != null)
            {
                PlaneManager.planesChanged += OnPlanesChanged;
            }
        }

        private void OnDestroy()
        {
            if (PlaneManager != null)
            {
                PlaneManager.planesChanged -= OnPlanesChanged;
            }
        }

        private void Update()
        {
            if (Application.isEditor)
            {
                HandleEditorFallbackMovement();
            }
        }

        public void SetPlaneVisualization(bool visible)
        {
            if (PlaneManager == null) return;
            foreach (var plane in PlaneManager.trackables)
            {
                plane.gameObject.SetActive(visible);
            }
        }

        public bool TryRaycastARFloor(Vector2 screenPoint, out Pose hitPose)
        {
            if (RaycastManager != null && RaycastManager.Raycast(screenPoint, _raycastHits, TrackableType.PlaneWithinPolygon))
            {
                hitPose = _raycastHits[0].pose;
                FloorElevationY = hitPose.position.y;
                return true;
            }

            // Fallback horizontal plane at FloorElevationY
            if (ARCamera != null)
            {
                Ray r = ARCamera.ScreenPointToRay(screenPoint);
                Plane p = new Plane(Vector3.up, new Vector3(0f, FloorElevationY, 0f));
                if (p.Raycast(r, out float dist))
                {
                    hitPose = new Pose(r.GetPoint(dist), Quaternion.identity);
                    return true;
                }
            }

            hitPose = Pose.identity;
            return false;
        }

        private void OnPlanesChanged(ARPlanesChangedEventArgs args)
        {
            foreach (var plane in args.added)
            {
                if (plane.alignment == PlaneAlignment.HorizontalUp && plane.center.y < FloorElevationY)
                {
                    FloorElevationY = plane.center.y;
                }
            }
        }

        private void HandleEditorFallbackMovement()
        {
            if (ARCamera == null) return;
            Transform camT = ARCamera.transform;

            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * _editorLookSensitivity;
                _pitch -= Input.GetAxis("Mouse Y") * _editorLookSensitivity;
                _pitch = Mathf.Clamp(_pitch, -80f, 80f);
                camT.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += camT.forward;
            if (Input.GetKey(KeyCode.S)) move -= camT.forward;
            if (Input.GetKey(KeyCode.D)) move += camT.right;
            if (Input.GetKey(KeyCode.A)) move -= camT.right;
            move.y = 0f;
            if (move.sqrMagnitude > 0.001f)
            {
                camT.position += move.normalized * (_editorMoveSpeed * Time.deltaTime);
            }
        }
    }
}
