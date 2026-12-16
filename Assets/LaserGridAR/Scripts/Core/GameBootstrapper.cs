using LaserGridAR.AR;
using LaserGridAR.Combat;
using LaserGridAR.Networking;
using LaserGridAR.PvE;
using LaserGridAR.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace LaserGridAR.Core
{
    /// <summary>
    /// Self-wiring bootstrapper for LaserGrid AR.
    /// Guarantees all AR, Networking, Combat, PvE, and UI subsystems exist and are connected,
    /// both in a pre-built scene and if launched from an empty scene.
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        private void Awake()
        {
            EnsureEventSystem();
            EnsureLighting();
            EnsureARFoundationRig();
            EnsureNetworkingRig();
            EnsureGameplaySystems();
            EnsureUICanvas();
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }
        }

        private void EnsureLighting()
        {
            if (FindObjectOfType<Light>() == null)
            {
                var lightGo = new GameObject("DirectionalLight");
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.15f;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
        }

        private void EnsureARFoundationRig()
        {
            var arCtrl = FindObjectOfType<ARSessionController>();
            if (arCtrl == null)
            {
                var root = new GameObject("ARFoundationRig");
                arCtrl = root.AddComponent<ARSessionController>();

                var sessionGo = new GameObject("AR Session");
                sessionGo.transform.SetParent(root.transform, false);
                arCtrl.ARSession = sessionGo.AddComponent<ARSession>();
                sessionGo.AddComponent<ARInputManager>();

                var originGo = new GameObject("XR Origin");
                originGo.transform.SetParent(root.transform, false);
                var xrOrigin = originGo.AddComponent<XROrigin>();
                arCtrl.XROrigin = xrOrigin;

                var camOffset = new GameObject("Camera Offset");
                camOffset.transform.SetParent(originGo.transform, false);
                xrOrigin.CameraFloorOffsetObject = camOffset;

                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.transform.SetParent(camOffset.transform, false);
                camGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);

                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.08f, 0.12f);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 120f;
                camGo.AddComponent<AudioListener>();

                arCtrl.CameraManager = camGo.AddComponent<ARCameraManager>();
                camGo.AddComponent<ARCameraBackground>();
                arCtrl.OcclusionManager = camGo.AddComponent<AROcclusionManager>();
                arCtrl.ARCamera = cam;
                xrOrigin.Camera = cam;

                arCtrl.RaycastManager = originGo.AddComponent<ARRaycastManager>();
                arCtrl.PlaneManager = originGo.AddComponent<ARPlaneManager>();
                arCtrl.TrackedImageManager = originGo.AddComponent<ARTrackedImageManager>();
            }

            if (FindObjectOfType<SharedOriginCalibrator>() == null)
            {
                new GameObject("SharedOriginCalibrator").AddComponent<SharedOriginCalibrator>();
            }
        }

        private void EnsureNetworkingRig()
        {
            if (FindObjectOfType<RelayLobbyService>() == null)
            {
                new GameObject("RelayLobbyService").AddComponent<RelayLobbyService>();
            }

            if (NetworkManager.Singleton == null)
            {
                var nmGo = new GameObject("NetworkManager");
                var nm = nmGo.AddComponent<NetworkManager>();
                nmGo.AddComponent<UnityTransport>();
                nm.NetworkConfig = new NetworkConfig();
            }

            if (FindObjectOfType<NetworkMatchManager>() == null)
            {
                new GameObject("NetworkMatchManager").AddComponent<NetworkMatchManager>();
            }
        }

        private void EnsureGameplaySystems()
        {
            if (FindObjectOfType<FirstPersonWeaponController>() == null)
                new GameObject("FirstPersonWeaponController").AddComponent<FirstPersonWeaponController>();

            if (FindObjectOfType<TacticalGearController>() == null)
                new GameObject("TacticalGearController").AddComponent<TacticalGearController>();

            if (FindObjectOfType<ArenaPickupSpawner>() == null)
                new GameObject("ArenaPickupSpawner").AddComponent<ArenaPickupSpawner>();

            if (FindObjectOfType<WaveDefenseManager>() == null)
                new GameObject("WaveDefenseManager").AddComponent<WaveDefenseManager>();
        }

        private void EnsureUICanvas()
        {
            var canvasGo = GameObject.Find("LaserGridCanvas");
            if (canvasGo == null)
            {
                canvasGo = new GameObject("LaserGridCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            var hud = FindObjectOfType<CombatHUDController>();
            if (hud == null)
            {
                hud = new GameObject("CombatHUDController").AddComponent<CombatHUDController>();
                hud.BuildHUD(canvasGo.transform);
            }

            var menu = FindObjectOfType<MainMenuAndMetaUI>();
            if (menu == null)
            {
                menu = new GameObject("MainMenuAndMetaUI").AddComponent<MainMenuAndMetaUI>();
                menu.BuildAllPanels(canvasGo.transform);
            }
        }
    }
}
