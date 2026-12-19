using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using ARShooter.AR;
using ARShooter.Core;
using ARShooter.Networking;
using ARShooter.Targets;
using ARShooter.UI;
using ARShooter.Vision;
using ARShooter.Weapon;

namespace ARShooter.Editor
{
    /// <summary>
    /// Automatically configures URP, XR loaders, PlayerSettings, builds the SoloPractice AR scene,
    /// and compiles Android APK / iOS Xcode project in headless cloud CI.
    /// </summary>
    public static class AutoSetupAndBuild
    {
        private const string ScenePath = "Assets/Scenes/SoloPractice.unity";

        [MenuItem("ARShooter/Setup Solo Scene")]
        public static void SetupProjectAndScene()
        {
            EnsureFolders();
            ConfigureURP();
            ConfigurePlayerSettings();
            ConfigureXRLoaders();
            CreateSoloPracticeScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildAndroid()
        {
            SetupProjectAndScene();

            string buildDir = "Builds/Android";
            Directory.CreateDirectory(buildDir);
            string apkPath = Path.Combine(buildDir, "ARShooter.apk");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                throw new System.Exception($"Android build failed: {report.summary.result}");
            }
        }

        public static void BuildIOS()
        {
            SetupProjectAndScene();

            string buildDir = "Builds/iOS";
            Directory.CreateDirectory(buildDir);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = buildDir,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                throw new System.Exception($"iOS build failed: {report.summary.result}");
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
        }

        private static void ConfigureURP()
        {
            string rendererPath = "Assets/Settings/URP_Renderer.asset";
            string pipelinePath = "Assets/Settings/URP_Pipeline.asset";

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            bool hasARFeature = false;
            foreach (var feature in rendererData.rendererFeatures)
            {
                if (feature is ARBackgroundRendererFeature)
                {
                    feature.SetActive(true);
                    hasARFeature = true;
                    break;
                }
            }
            if (!hasARFeature)
            {
                var arFeature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                arFeature.name = "ARBackgroundRendererFeature";
                arFeature.SetActive(true);
                AssetDatabase.AddObjectToAsset(arFeature, rendererData);
                rendererData.rendererFeatures.Add(arFeature);
                rendererData.SetDirty();
                EditorUtility.SetDirty(rendererData);
            }

            UniversalRenderPipelineAsset pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipelineAsset == null)
            {
                pipelineAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipelineAsset, pipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            QualitySettings.renderPipeline = pipelineAsset;
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "ARShooterStudio";
            PlayerSettings.productName = "AR Tactical Shooter";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Enable Both Old (Input.gyro) and New Input System (TrackedPoseDriver + UI)
            var playerSettingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (playerSettingsAssets != null && playerSettingsAssets.Length > 0)
            {
                SerializedObject ps = new SerializedObject(playerSettingsAssets[0]);
                SerializedProperty inputProp = ps.FindProperty("activeInputHandler");
                if (inputProp != null)
                {
                    inputProp.intValue = 2; // Both
                    ps.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Android (OpenGLES3 required by ARCore)
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.arshooter.tactical");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // iOS
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.arshooter.tactical");
            PlayerSettings.iOS.cameraUsageDescription = "Camera access is required for AR shooter gameplay.";
            PlayerSettings.iOS.targetOSVersionString = "14.0";
        }

        private static void ConfigureXRLoaders()
        {
            const string settingsPath = "Assets/Settings/XRGeneralSettingsPerBuildTarget.asset";
            var perBuildTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(settingsPath);
            if (perBuildTarget == null)
            {
                perBuildTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perBuildTarget, settingsPath);
            }

            AssignXRLoader(perBuildTarget, BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            AssignXRLoader(perBuildTarget, BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perBuildTarget, true);
        }

        private static void AssignXRLoader(XRGeneralSettingsPerBuildTarget perBuildTarget, BuildTargetGroup group, string loaderTypeName)
        {
            XRGeneralSettings general = perBuildTarget.SettingsForBuildTarget(group);
            if (general == null)
            {
                general = ScriptableObject.CreateInstance<XRGeneralSettings>();
                general.name = $"{group}_XRGeneralSettings";
                AssetDatabase.AddObjectToAsset(general, perBuildTarget);
                perBuildTarget.SetSettingsForBuildTarget(group, general);
            }

            general.InitManagerOnStart = true;

            if (general.Manager == null)
            {
                XRManagerSettings manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = $"{group}_XRManagerSettings";
                AssetDatabase.AddObjectToAsset(manager, general);
                general.Manager = manager;
            }

            XRPackageMetadataStore.AssignLoader(general.Manager, loaderTypeName, group);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(perBuildTarget);
        }

        private static void CreateSoloPracticeScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional Light
            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // AR Session
            GameObject arSessionGo = new GameObject("AR Session");
            ARSession arSession = arSessionGo.AddComponent<ARSession>();
            arSessionGo.AddComponent<ARInputManager>();

            // XR Origin & AR Camera
            GameObject xrOriginGo = new GameObject("XR Origin");
            XROrigin xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            GameObject cameraOffset = new GameObject("Camera Offset");
            cameraOffset.transform.SetParent(xrOriginGo.transform, false);
            xrOrigin.CameraFloorOffsetObject = cameraOffset;

            GameObject arCamGo = new GameObject("AR Camera");
            arCamGo.tag = "MainCamera";
            arCamGo.transform.SetParent(cameraOffset.transform, false);
            Camera cam = arCamGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            arCamGo.AddComponent<AudioListener>();
            ARCameraManager arCamManager = arCamGo.AddComponent<ARCameraManager>();
            arCamGo.AddComponent<ARCameraBackground>();
            arCamGo.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            xrOrigin.Camera = cam;

            // Fallback WebCam Background Canvas (renders behind 3D scene if ARCore is unavailable)
            var (fallbackRawImg, fallbackFitter) = BuildFallbackCameraCanvas(cam);

            // Procedural 3D Rifle Viewmodel
            var (weaponRoot, muzzlePoint, muzzleFlash) = BuildProceduralRifle(arCamGo.transform);

            // Core Managers & Phase 2 Vision
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameManager>();

            ARCameraPermissionHelper permHelper = systemsGo.AddComponent<ARCameraPermissionHelper>();
            permHelper.Configure(arSession, arCamManager, cam, fallbackRawImg, fallbackFitter);

            ARCameraFrameSampler frameSampler = systemsGo.AddComponent<ARCameraFrameSampler>();
            frameSampler.SetCameraManager(arCamManager, permHelper);
            ShirtColorCalibrator calibrator = systemsGo.AddComponent<ShirtColorCalibrator>();
            OpponentVisionDetector visionDetector = systemsGo.AddComponent<OpponentVisionDetector>();
            visionDetector.SetReferences(frameSampler, calibrator);

            DroneSpawner spawner = systemsGo.AddComponent<DroneSpawner>();

            WeaponController weaponCtrl = systemsGo.AddComponent<WeaponController>();
            weaponCtrl.SetReferences(cam, weaponRoot, muzzlePoint, muzzleFlash, visionDetector);

            PvPRelayClient relayClient = systemsGo.AddComponent<PvPRelayClient>();
            PvPMatchController matchCtrl = systemsGo.AddComponent<PvPMatchController>();
            matchCtrl.SetReferences(relayClient, weaponCtrl, spawner);

            // HUD + Lobby + EventSystem (New Input System UI Module)
            BuildHUDCanvas(weaponCtrl, visionDetector, relayClient, matchCtrl);

            GameObject eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<EventSystem>();
            eventSysGo.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static (RawImage feed, AspectRatioFitter fitter) BuildFallbackCameraCanvas(Camera cam)
        {
            GameObject bgCanvasGo = new GameObject("FallbackCameraCanvas");
            Canvas bgCanvas = bgCanvasGo.AddComponent<Canvas>();
            bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bgCanvas.worldCamera = cam;
            bgCanvas.planeDistance = 80f;
            bgCanvas.sortingOrder = -100;

            GameObject rawGo = new GameObject("CameraFeed");
            rawGo.transform.SetParent(bgCanvasGo.transform, false);
            RawImage raw = rawGo.AddComponent<RawImage>();
            raw.raycastTarget = false;
            RectTransform rt = raw.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            AspectRatioFitter fitter = rawGo.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            return (raw, fitter);
        }

        private static (Transform root, Transform muzzle, GameObject flash) BuildProceduralRifle(Transform parentCam)
        {
            GameObject root = new GameObject("RifleViewmodel");
            root.transform.SetParent(parentCam, false);
            root.transform.localPosition = new Vector3(0.18f, -0.18f, 0.42f);

            Material darkMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.14f, 0.16f, 0.19f) };
            Material gunMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.26f, 0.28f, 0.32f) };
            Material sightDotMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.2f, 1f, 0.45f) };

            CreatePart("Receiver", root.transform, new Vector3(0f, 0f, 0f), new Vector3(0.055f, 0.075f, 0.28f), darkMetal);
            CreatePart("Barrel", root.transform, new Vector3(0f, 0.015f, 0.24f), new Vector3(0.022f, 0.022f, 0.26f), gunMetal);
            CreatePart("Handguard", root.transform, new Vector3(0f, 0.01f, 0.17f), new Vector3(0.048f, 0.052f, 0.18f), darkMetal);
            CreatePart("Magazine", root.transform, new Vector3(0f, -0.08f, 0.04f), new Vector3(0.032f, 0.12f, 0.06f), gunMetal);

            // Rear Iron Sight (Left/Right posts)
            CreatePart("RearSightLeft", root.transform, new Vector3(-0.014f, 0.055f, -0.08f), new Vector3(0.006f, 0.028f, 0.015f), darkMetal);
            CreatePart("RearSightRight", root.transform, new Vector3(0.014f, 0.055f, -0.08f), new Vector3(0.006f, 0.028f, 0.015f), darkMetal);
            // Front Iron Sight Post + Illuminated Green Tip
            CreatePart("FrontSightPost", root.transform, new Vector3(0f, 0.055f, 0.22f), new Vector3(0.005f, 0.028f, 0.01f), darkMetal);
            CreatePart("FrontSightTip", root.transform, new Vector3(0f, 0.07f, 0.22f), new Vector3(0.006f, 0.006f, 0.011f), sightDotMat);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.015f, 0.38f);

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(muzzle.transform, false);
            flash.transform.localScale = Vector3.one * 0.06f;
            flash.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = new Color(1f, 0.85f, 0.25f)
            };
            flash.SetActive(false);

            return (root.transform, muzzle.transform, flash);
        }

        private static void CreatePart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().material = mat;
        }

        private static void BuildHUDCanvas(
            WeaponController weaponCtrl,
            OpponentVisionDetector visionDetector,
            PvPRelayClient relayClient,
            PvPMatchController matchCtrl)
        {
            Font uiFont = ARShooterHUD.LoadDefaultFont();

            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            ARShooterHUD hud = canvasGo.AddComponent<ARShooterHUD>();

            // Damage Vignette
            Image vignette = CreatePanel("DamageVignette", canvasGo.transform, Vector2.zero, Vector2.one, new Color(0.85f, 0.05f, 0.05f, 0f));
            vignette.raycastTarget = false;

            // Top-Left Pause & Timer
            Button pauseBtn = CreateRoundButton("PauseButton", canvasGo.transform, new Vector2(0f, 1f), new Vector2(70f, -70f), new Vector2(84f, 84f), "||", new Color(0.1f, 0.12f, 0.16f, 0.72f), uiFont);
            Text timerText = CreateUIText("TimerText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(215f, -70f), new Vector2(180f, 60f), "02:00", 38, Color.white, uiFont);
            Text elimsText = CreateUIText("ElimsText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(410f, -70f), new Vector2(200f, 50f), "KILLS: 0", 28, new Color(0.85f, 0.95f, 1f), uiFont);

            // Left Health Bar (20 segments)
            Text healthText = CreateUIText("HealthText", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 245f), new Vector2(120f, 50f), "100", 34, Color.white, uiFont);
            List<Image> hpSegs = CreateSegmentedColumn("HealthSegments", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), 20);

            // Right Ammo Bar (20 segments)
            Text ammoText = CreateUIText("AmmoText", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-95f, 245f), new Vector2(160f, 50f), "20 / 20", 30, Color.white, uiFont);
            List<Image> ammoSegs = CreateSegmentedColumn("AmmoSegments", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-70f, 0f), 20);

            // Center Reticle, X HitMarker, Prompts
            CreateUIText("CrosshairDot", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), "+", 36, new Color(1f, 1f, 1f, 0.8f), uiFont);
            Image hitMarker = CreateXHitMarker("HitMarker", canvasGo.transform);

            Text reloadPrompt = CreateUIText("ReloadPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(320f, 55f), "RELOAD", 34, new Color(1f, 0.25f, 0.25f), uiFont);
            Text unclearPrompt = CreateUIText("UnclearTargetPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(900f, 65f), "TARGET IDENTITY UNCLEAR — CHANGE ANGLE", 32, new Color(1f, 0.2f, 0.2f), uiFont);

            // Bottom-Left Fire Button
            Button fireBtn = CreateRoundButton("FireButton", canvasGo.transform, new Vector2(0f, 0f), new Vector2(150f, 145f), new Vector2(165f, 165f), "FIRE", new Color(0.85f, 0.2f, 0.2f, 0.78f), uiFont);
            EventTrigger fireTrigger = fireBtn.gameObject.AddComponent<EventTrigger>();

            // Bottom-Right ADS & Reload Buttons
            Button adsBtn = CreateRoundButton("ADSButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-145f, 140f), new Vector2(155f, 155f), "ADS", new Color(0.15f, 0.18f, 0.24f, 0.82f), uiFont);
            Button reloadBtn = CreateRoundButton("ReloadButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-145f, 320f), new Vector2(115f, 115f), "RELOAD", new Color(0.15f, 0.18f, 0.24f, 0.82f), uiFont);

            // Top-Right Lock Target Shirt Color Button
            Button calibrateBtn = CreateRoundButton("CalibrateButton", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-145f, -70f), new Vector2(210f, 66f), "LOCK SHIRT", new Color(0.15f, 0.18f, 0.24f, 0.82f), uiFont);
            Image swatch = CreatePanel("ShirtSwatch", calibrateBtn.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.red);
            swatch.rectTransform.anchoredPosition = new Vector2(22f, 0f);
            swatch.rectTransform.sizeDelta = new Vector2(24f, 24f);
            swatch.raycastTarget = false;

            GameObject popupContainer = new GameObject("DamagePopups");
            popupContainer.transform.SetParent(canvasGo.transform, false);
            RectTransform popupRt = popupContainer.AddComponent<RectTransform>();
            popupRt.anchorMin = Vector2.zero;
            popupRt.anchorMax = Vector2.one;
            popupRt.offsetMin = Vector2.zero;
            popupRt.offsetMax = Vector2.zero;

            hud.ConfigureReferences(
                weaponCtrl, timerText, elimsText, healthText, ammoText,
                reloadPrompt, unclearPrompt, hitMarker, vignette, popupContainer.transform,
                hpSegs, ammoSegs, pauseBtn, adsBtn, reloadBtn, fireTrigger,
                calibrateBtn, swatch, visionDetector, uiFont
            );

            BuildLobbyOverlay(canvasGo.transform, relayClient, matchCtrl, uiFont);
        }

        private static void BuildLobbyOverlay(Transform canvasRoot, PvPRelayClient relayClient, PvPMatchController matchCtrl, Font uiFont)
        {
            // Compact centered card so the live camera feed stays visible around it
            GameObject cardGo = new GameObject("LobbyOverlay");
            cardGo.transform.SetParent(canvasRoot, false);
            Image overlay = cardGo.AddComponent<Image>();
            overlay.color = new Color(0.06f, 0.08f, 0.12f, 0.86f);
            RectTransform rt = overlay.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(780f, 520f);

            LobbyMenuUI lobby = cardGo.AddComponent<LobbyMenuUI>();

            CreateUIText("Title", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 195f), new Vector2(700f, 70f), "AR TACTICAL SHOOTER", 42, Color.white, uiFont);
            Button soloBtn = CreateRoundButton("SoloBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 105f), new Vector2(440f, 76f), "SOLO TARGET PRACTICE", new Color(0.18f, 0.58f, 0.36f), uiFont);

            InputField urlInput = CreateInputField("RelayUrlInput", overlay.transform, new Vector2(0f, 15f), new Vector2(560f, 56f), "wss://ar-shooter-relay.onrender.com", uiFont);
            InputField codeInput = CreateInputField("RoomCodeInput", overlay.transform, new Vector2(-135f, -62f), new Vector2(260f, 62f), "CODE", uiFont);
            Button createBtn = CreateRoundButton("CreateRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(135f, -62f), new Vector2(240f, 62f), "CREATE 1v1", new Color(0.2f, 0.44f, 0.85f), uiFont);
            Button joinBtn = CreateRoundButton("JoinRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(440f, 64f), "JOIN 1v1 ROOM", new Color(0.26f, 0.32f, 0.44f), uiFont);
            Text statusText = CreateUIText("LobbyStatus", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -212f), new Vector2(740f, 50f), "Choose Solo Practice or 1v1 Online PvP", 24, new Color(0.85f, 0.9f, 1f), uiFont);

            lobby.ConfigureReferences(overlay.gameObject, relayClient, matchCtrl, soloBtn, createBtn, joinBtn, codeInput, urlInput, statusText);
        }

        private static InputField CreateInputField(string name, Transform parent, Vector2 anchoredPos, Vector2 size, string defaultText, Font uiFont)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.14f, 0.17f, 0.22f, 0.96f);

            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text textComp = CreateUIText("Text", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 10f), defaultText, 24, Color.white, uiFont);
            textComp.supportRichText = false;

            InputField input = go.AddComponent<InputField>();
            input.textComponent = textComp;
            input.text = defaultText;
            return input;
        }

        private static Image CreateXHitMarker(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image rootImg = go.AddComponent<Image>();
            rootImg.color = new Color(1f, 1f, 1f, 0f);
            rootImg.raycastTarget = false;
            rootImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rootImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rootImg.rectTransform.sizeDelta = new Vector2(44f, 44f);

            CreateDiagonalBar("SlashA", go.transform, 45f);
            CreateDiagonalBar("SlashB", go.transform, -45f);
            return rootImg;
        }

        private static void CreateDiagonalBar(string name, Transform parent, float angle)
        {
            GameObject bar = new GameObject(name);
            bar.transform.SetParent(parent, false);
            Image img = bar.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(42f, 4f);
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
        }

        private static Image CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return img;
        }

        private static Text CreateUIText(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, string text, int fontSize, Color color, Font uiFont)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = text;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            RectTransform rt = txt.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return txt;
        }

        private static Button CreateRoundButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bg, Font uiFont)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bg;
            Button btn = go.AddComponent<Button>();

            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            int fontSize = label.Length > 8 ? 22 : 28;
            CreateUIText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(12f, 8f), label, fontSize, Color.white, uiFont);
            return btn;
        }

        private static List<Image> CreateSegmentedColumn(string name, Transform parent, Vector2 anchor, Vector2 pos, int count)
        {
            GameObject container = new GameObject(name);
            container.transform.SetParent(parent, false);
            RectTransform rt = container.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(28f, 400f);

            List<Image> list = new List<Image>();
            float step = 400f / count;
            for (int i = 0; i < count; i++)
            {
                GameObject segGo = new GameObject($"Seg_{i}");
                segGo.transform.SetParent(container.transform, false);
                Image img = segGo.AddComponent<Image>();
                img.color = Color.white;
                img.raycastTarget = false;

                RectTransform segRt = img.rectTransform;
                segRt.anchorMin = new Vector2(0.5f, 0f);
                segRt.anchorMax = new Vector2(0.5f, 0f);
                segRt.anchoredPosition = new Vector2(0f, i * step + step * 0.5f);
                segRt.sizeDelta = new Vector2(24f, step - 4f);
                list.Add(img);
            }

            return list;
        }
    }
}
