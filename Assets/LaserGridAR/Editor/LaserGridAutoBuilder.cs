using System;
using System.IO;
using System.Reflection;
using LaserGridAR.AR;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEditor.XR.ARSubsystems;

namespace LaserGridAR.Editor
{
    /// <summary>
    /// One-click Unity Editor builder for LaserGrid AR:
    /// 1) Creates tags, scannable Anchor Marker PNG, XRReferenceImageLibrary, NetworkPlayerAvatar prefab,
    ///    and the complete AR Arena scene + Android PlayerSettings.
    /// 2) Builds the sideloadable Android .apk into Builds/LaserGridAR.apk.
    /// </summary>
    public static class LaserGridAutoBuilder
    {
        private const string ScenePath = "Assets/LaserGridAR/Scenes/LaserGridArena.unity";
        private const string PrefabPath = "Assets/LaserGridAR/Prefabs/NetworkPlayerAvatar.prefab";
        private const string MarkerPath = "Assets/LaserGridAR/Textures/LaserGrid_AnchorMarker.png";
        private const string ImageLibPath = "Assets/LaserGridAR/AR/LaserGridImageLibrary.asset";

        [MenuItem("LaserGrid AR/1. Setup Complete Project & Scene")]
        public static void SetupProjectAndScene()
        {
            EnsureFolders();
            EnsureTag("SmokeCloud");
            ConfigureAndroidPlayerSettings();
            EnableARCoreLoaderReflection();
            ApplyCloudProjectIdFromEnv();

            Texture2D markerTex = CreateAndSaveAnchorMarkerTexture();
            XRReferenceImageLibrary imageLib = CreateReferenceImageLibrary(markerTex);
            GameObject playerPrefab = CreatePlayerAvatarPrefab();
            BuildArenaScene(playerPrefab, imageLib);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LaserGridAutoBuilder] Project, ARCore marker library, Player prefab, and Arena scene configured!");
        }

        [MenuItem("LaserGrid AR/2. Build Android APK")]
        public static void BuildAndroidAPK()
        {
            BuildAndroidToPath("Builds/LaserGridAR.apk");
        }

        /// <summary>
        /// Entry point invoked by GitHub Actions / game-ci/unity-builder in headless batchmode.
        /// </summary>
        public static void CloudBuildAndroid()
        {
            SetupProjectAndScene();
            string outPath = GetCommandLineArg("-customBuildPath") ?? "build/Android/LaserGridAR.apk";
            if (!outPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            {
                outPath = Path.Combine(outPath, "LaserGridAR.apk");
            }
            BuildAndroidToPath(outPath);
        }

        private static void BuildAndroidToPath(string outputApkPath)
        {
            if (!File.Exists(ScenePath))
            {
                SetupProjectAndScene();
            }

            string dir = Path.GetDirectoryName(outputApkPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[LaserGridAutoBuilder] APK Build Result: {report.summary.result} -> {outputApkPath}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Android APK build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }
        }

        private static string GetCommandLineArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == flag) return args[i + 1];
            }
            return null;
        }

        private static void EnableARCoreLoaderReflection()
        {
            try
            {
                Type perTargetType = Type.GetType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget, Unity.XR.Management.Editor");
                Type generalSettingsType = Type.GetType("UnityEngine.XR.Management.XRGeneralSettings, Unity.XR.Management");
                Type metadataStoreType = Type.GetType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore, Unity.XR.Management.Editor");
                if (perTargetType == null || generalSettingsType == null || metadataStoreType == null) return;

                string settingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
                if (!Directory.Exists("Assets/XR")) Directory.CreateDirectory("Assets/XR");

                UnityEngine.Object perTarget = AssetDatabase.LoadAssetAtPath(settingsPath, perTargetType);
                if (perTarget == null)
                {
                    perTarget = ScriptableObject.CreateInstance(perTargetType);
                    AssetDatabase.CreateAsset(perTarget, settingsPath);
                }

                MethodInfo hasSettings = perTargetType.GetMethod("HasManagerSettingsForBuildTarget");
                MethodInfo createSettings = perTargetType.GetMethod("CreateDefaultManagerSettingsForBuildTarget");
                MethodInfo settingsForTarget = perTargetType.GetMethod("SettingsForBuildTarget");

                if (hasSettings != null && !(bool)hasSettings.Invoke(perTarget, new object[] { BuildTargetGroup.Android }))
                {
                    createSettings?.Invoke(perTarget, new object[] { BuildTargetGroup.Android });
                }

                object settings = settingsForTarget?.Invoke(perTarget, new object[] { BuildTargetGroup.Android });
                if (settings != null)
                {
                    PropertyInfo managerProp = generalSettingsType.GetProperty("Manager");
                    object manager = managerProp?.GetValue(settings);
                    MethodInfo assignLoader = metadataStoreType.GetMethod("AssignLoader", BindingFlags.Public | BindingFlags.Static);
                    assignLoader?.Invoke(null, new object[] { manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android });
                    EditorUtility.SetDirty(perTarget);
                    Debug.Log("[LaserGridAutoBuilder] Enabled ARCoreLoader for Android XR Management.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LaserGridAutoBuilder] Non-fatal ARCore XR setup notice: {ex.Message}");
            }
        }

        private static void ApplyCloudProjectIdFromEnv()
        {
            string projectId = Environment.GetEnvironmentVariable("UNITY_PROJECT_ID");
            if (string.IsNullOrWhiteSpace(projectId)) return;

            string psPath = "ProjectSettings/ProjectSettings.asset";
            if (!File.Exists(psPath)) return;

            string content = File.ReadAllText(psPath);
            if (content.Contains("cloudProjectId:"))
            {
                string updated = System.Text.RegularExpressions.Regex.Replace(
                    content,
                    @"cloudProjectId:.*",
                    $"cloudProjectId: {projectId.Trim()}");
                File.WriteAllText(psPath, updated);
                Debug.Log("[LaserGridAutoBuilder] Applied UNITY_PROJECT_ID from environment.");
            }
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/LaserGridAR/Scenes",
                "Assets/LaserGridAR/Prefabs",
                "Assets/LaserGridAR/Textures",
                "Assets/LaserGridAR/AR"
            };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
        }

        private static void EnsureTag(string tag)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tagsProp = tagManager.FindProperty("tags");
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag) return;
            }
            tagsProp.InsertArrayElementAtIndex(0);
            tagsProp.GetArrayElementAtIndex(0).stringValue = tag;
            tagManager.ApplyModifiedProperties();
        }

        private static void ConfigureAndroidPlayerSettings()
        {
            PlayerSettings.companyName = "LaserGrid";
            PlayerSettings.productName = "LaserGrid AR";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lasergrid.ar");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        private static Texture2D CreateAndSaveAnchorMarkerTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            int cell = size / 8;

            // Asymmetric high-contrast fiducial grid pattern (high ARCore tracking score)
            int[,] pattern =
            {
                {0,0,0,0,0,0,0,0},
                {0,1,1,1,0,1,1,0},
                {0,1,0,1,0,0,1,0},
                {0,1,1,0,1,1,0,0},
                {0,0,1,1,0,1,1,0},
                {0,1,0,0,1,0,1,0},
                {0,1,1,1,1,1,0,0},
                {0,0,0,0,0,0,0,0}
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int gx = Mathf.Clamp(x / cell, 0, 7);
                    int gy = Mathf.Clamp(y / cell, 0, 7);
                    bool white = pattern[gy, gx] == 1;
                    tex.SetPixel(x, y, white ? Color.white : new Color(0.05f, 0.08f, 0.14f));
                }
            }
            tex.Apply();
            File.WriteAllBytes(MarkerPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(MarkerPath);

            var importer = AssetImporter.GetAtPath(MarkerPath) as TextureImporter;
            if (importer != null)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerPath);
        }

        private static XRReferenceImageLibrary CreateReferenceImageLibrary(Texture2D marker)
        {
            var lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
            AssetDatabase.CreateAsset(lib, ImageLibPath);

            XRReferenceImageLibraryExtensions.Add(lib);
            XRReferenceImageLibraryExtensions.SetName(lib, 0, "LaserGrid_AnchorMarker");
            XRReferenceImageLibraryExtensions.SetSpecifySize(lib, 0, true);
            XRReferenceImageLibraryExtensions.SetSize(lib, 0, new Vector2(0.20f, 0.20f));
            XRReferenceImageLibraryExtensions.SetTexture(lib, 0, marker, false);

            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static GameObject CreatePlayerAvatarPrefab()
        {
            var temp = new GameObject("NetworkPlayerAvatar");
            temp.AddComponent<NetworkObject>();
            temp.AddComponent<NetworkPlayerAvatar>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        private static void BuildArenaScene(GameObject playerPrefab, XRReferenceImageLibrary imageLib)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting
            var lightGo = new GameObject("Directional Light");
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.15f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // AR Foundation Rig
            var rigRoot = new GameObject("ARFoundationRig");
            var arCtrl = rigRoot.AddComponent<ARSessionController>();

            var sessionGo = new GameObject("AR Session");
            sessionGo.transform.SetParent(rigRoot.transform, false);
            arCtrl.ARSession = sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();

            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(rigRoot.transform, false);
            var xrOrigin = originGo.AddComponent<XROrigin>();
            arCtrl.XROrigin = xrOrigin;

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            xrOrigin.CameraFloorOffsetObject = offset;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.08f, 0.12f);
            cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();
            arCtrl.CameraManager = camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();
            arCtrl.OcclusionManager = camGo.AddComponent<AROcclusionManager>();
            arCtrl.ARCamera = cam;
            xrOrigin.Camera = cam;

            arCtrl.RaycastManager = originGo.AddComponent<ARRaycastManager>();
            arCtrl.PlaneManager = originGo.AddComponent<ARPlaneManager>();
            var imgMgr = originGo.AddComponent<ARTrackedImageManager>();
            imgMgr.referenceLibrary = imageLib;
            imgMgr.requestedMaxNumberOfMovingImages = 1;
            arCtrl.TrackedImageManager = imgMgr;

            // NetworkManager + Transport
            var nmGo = new GameObject("NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            nmGo.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig { PlayerPrefab = playerPrefab };

            // Bootstrapper
            new GameObject("GameBootstrapper").AddComponent<GameBootstrapper>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
