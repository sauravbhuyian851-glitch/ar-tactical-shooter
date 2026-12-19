using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using ARShooter.AR;
using ARShooter.Audio;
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
            light.intensity = 1.3f;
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
            xrOrigin.Camera = cam;

            // Fallback WebCam Background Canvas
            var (fallbackRawImg, fallbackFitter) = BuildFallbackCameraCanvas(cam);

            // Procedural 3D Tactical Rifle + Armored Left Arm
            var (weaponRoot, muzzlePoint, muzzleFlash) = BuildProceduralRifle(arCamGo.transform);

            // Core Managers, SFX & Vision
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameManager>();
            systemsGo.AddComponent<ProceduralSFX>();

            ARCameraPermissionHelper permHelper = systemsGo.AddComponent<ARCameraPermissionHelper>();
            permHelper.Configure(arSession, arCamManager, cam, fallbackRawImg, fallbackFitter);

            ARCameraFrameSampler frameSampler = systemsGo.AddComponent<ARCameraFrameSampler>();
            frameSampler.SetCameraManager(arCamManager, permHelper);
            ShirtColorCalibrator calibrator = systemsGo.AddComponent<ShirtColorCalibrator>();
            OpponentVisionDetector visionDetector = systemsGo.AddComponent<OpponentVisionDetector>();
            visionDetector.SetReferences(frameSampler, calibrator);

            DroneSpawner spawner = systemsGo.AddComponent<DroneSpawner>();
            spawner.gameObject.SetActive(false); // Activated when Solo Practice starts

            WeaponController weaponCtrl = systemsGo.AddComponent<WeaponController>();
            weaponCtrl.SetReferences(cam, weaponRoot, muzzlePoint, muzzleFlash, visionDetector);

            PvPRelayClient relayClient = systemsGo.AddComponent<PvPRelayClient>();
            PvPMatchController matchCtrl = systemsGo.AddComponent<PvPMatchController>();
            matchCtrl.SetReferences(relayClient, weaponCtrl, spawner);

            // HUD + Lobby + Pause + Summary + EventSystem
            BuildHUDCanvas(weaponCtrl, visionDetector, relayClient, matchCtrl);

            GameObject eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<EventSystem>();
            eventSysGo.AddComponent<StandaloneInputModule>();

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
            root.transform.localPosition = new Vector3(0.16f, -0.17f, 0.40f);

            Material darkMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.13f, 0.15f) };
            Material gunMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.24f, 0.26f, 0.30f) };
            Material railMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.18f, 0.19f, 0.21f) };
            Material armorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.27f, 0.32f) };
            Material gloveMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.08f, 0.09f) };
            Material sightDotMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.25f, 1f, 0.45f) };

            // Main Rifle Body
            CreatePart("Receiver", root.transform, new Vector3(0f, 0f, 0f), new Vector3(0.056f, 0.072f, 0.26f), darkMetal);
            CreatePart("TopRail", root.transform, new Vector3(0f, 0.041f, 0.03f), new Vector3(0.036f, 0.012f, 0.34f), railMat);
            CreatePart("Handguard", root.transform, new Vector3(0f, 0.008f, 0.18f), new Vector3(0.050f, 0.054f, 0.20f), darkMetal);
            CreatePart("Barrel", root.transform, new Vector3(0f, 0.012f, 0.31f), new Vector3(0.020f, 0.020f, 0.18f), gunMetal);
            CreatePart("Suppressor", root.transform, new Vector3(0f, 0.012f, 0.39f), new Vector3(0.032f, 0.032f, 0.10f), darkMetal);
            CreatePart("Stock", root.transform, new Vector3(0f, -0.01f, -0.17f), new Vector3(0.042f, 0.085f, 0.14f), gunMetal);
            CreatePart("PistolGrip", root.transform, new Vector3(0f, -0.068f, -0.08f), new Vector3(0.034f, 0.085f, 0.042f), gloveMat, new Vector3(18f, 0f, 0f));
            CreatePart("Magazine", root.transform, new Vector3(0f, -0.085f, 0.045f), new Vector3(0.032f, 0.115f, 0.058f), gunMetal, new Vector3(-8f, 0f, 0f));

            // Detailed Rear Iron Sight Ears & Aperture Frame
            CreatePart("RearSightBase", root.transform, new Vector3(0f, 0.052f, -0.065f), new Vector3(0.042f, 0.014f, 0.024f), railMat);
            CreatePart("RearSightLeftEar", root.transform, new Vector3(-0.018f, 0.072f, -0.065f), new Vector3(0.007f, 0.032f, 0.018f), darkMetal, new Vector3(0f, 0f, 8f));
            CreatePart("RearSightRightEar", root.transform, new Vector3(0.018f, 0.072f, -0.065f), new Vector3(0.007f, 0.032f, 0.018f), darkMetal, new Vector3(0f, 0f, -8f));

            // Front Iron Sight Post + Glowing Tritium Tip
            CreatePart("FrontSightPost", root.transform, new Vector3(0f, 0.062f, 0.25f), new Vector3(0.005f, 0.028f, 0.008f), darkMetal);
            CreatePart("FrontSightTip", root.transform, new Vector3(0f, 0.077f, 0.25f), new Vector3(0.006f, 0.006f, 0.010f), sightDotMat);

            // Armored Left Forearm & Gloved Hand gripping the handguard
            CreatePart("LeftForearm", root.transform, new Vector3(-0.095f, -0.085f, 0.02f), new Vector3(0.065f, 0.065f, 0.24f), armorMat, new Vector3(-18f, 22f, 0f));
            CreatePart("LeftGlove", root.transform, new Vector3(-0.026f, -0.022f, 0.16f), new Vector3(0.056f, 0.048f, 0.085f), gloveMat);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.012f, 0.45f);

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(muzzle.transform, false);
            flash.transform.localScale = Vector3.one * 0.07f;
            flash.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = new Color(1f, 0.85f, 0.25f)
            };
            flash.SetActive(false);

            return (root.transform, muzzle.transform, flash);
        }

        private static void CreatePart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(euler);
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
            Button pauseBtn = CreateRoundButton("PauseButton", canvasGo.transform, new Vector2(0f, 1f), new Vector2(70f, -70f), new Vector2(84f, 84f), "||", new Color(0.1f, 0.12f, 0.16f, 0.78f), uiFont);
            Text timerText = CreateUIText("TimerText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(215f, -70f), new Vector2(180f, 60f), "02:00", 38, Color.white, uiFont);
            Text elimsText = CreateUIText("ElimsText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(410f, -70f), new Vector2(200f, 50f), "KILLS: 0", 28, new Color(0.85f, 0.95f, 1f), uiFont);

            // Left Health Bar (20 segments)
            Text healthText = CreateUIText("HealthText", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 245f), new Vector2(120f, 50f), "100", 34, Color.white, uiFont);
            List<Image> hpSegs = CreateSegmentedColumn("HealthSegments", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), 20);

            // Right Ammo Bar (20 segments)
            Text ammoText = CreateUIText("AmmoText", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-95f, 245f), new Vector2(160f, 50f), "20 / 20", 30, Color.white, uiFont);
            List<Image> ammoSegs = CreateSegmentedColumn("AmmoSegments", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-70f, 0f), 20);

            // Center Reticle, X HitMarker, Prompts
            Text crosshairText = CreateUIText("CrosshairDot", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), "+", 38, new Color(1f, 1f, 1f, 0.85f), uiFont);
            Image hitMarker = CreateXHitMarker("HitMarker", canvasGo.transform);

            Text reloadPrompt = CreateUIText("ReloadPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(320f, 55f), "RELOAD", 34, new Color(1f, 0.25f, 0.25f), uiFont);
            Text unclearPrompt = CreateUIText("UnclearTargetPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(900f, 65f), "TARGET IDENTITY UNCLEAR — CHANGE ANGLE", 32, new Color(1f, 0.2f, 0.2f), uiFont);

            // Bottom-Left Circular Fire Button
            Button fireBtn = CreateRoundButton("FireButton", canvasGo.transform, new Vector2(0f, 0f), new Vector2(150f, 145f), new Vector2(170f, 170f), "FIRE", new Color(0.88f, 0.22f, 0.22f, 0.84f), uiFont);
            EventTrigger fireTrigger = fireBtn.gameObject.AddComponent<EventTrigger>();

            // Bottom-Right Circular ADS & Reload Buttons
            Button adsBtn = CreateRoundButton("ADSButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-145f, 140f), new Vector2(155f, 155f), "ADS", new Color(0.15f, 0.18f, 0.24f, 0.85f), uiFont);
            Button reloadBtn = CreateRoundButton("ReloadButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-145f, 325f), new Vector2(118f, 118f), "RELOAD", new Color(0.15f, 0.18f, 0.24f, 0.85f), uiFont);

            // Top-Right Lock Target Shirt Color Button
            Button calibrateBtn = CreateRoundButton("CalibrateButton", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-145f, -70f), new Vector2(215f, 66f), "LOCK SHIRT", new Color(0.15f, 0.18f, 0.24f, 0.82f), uiFont);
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

            GameObject lobbyObj = BuildLobbyOverlay(canvasGo.transform, relayClient, matchCtrl, weaponCtrl, uiFont);
            var (pauseObj, resumeBtn, pauseLobbyBtn) = BuildPauseOverlay(canvasGo.transform, uiFont);
            var (summaryObj, summaryTitle, summaryStats, playAgainBtn, summaryLobbyBtn) = BuildSummaryOverlay(canvasGo.transform, uiFont);

            hud.ConfigureReferences(
                weaponCtrl, matchCtrl, timerText, elimsText, healthText, ammoText,
                reloadPrompt, unclearPrompt, crosshairText, hitMarker, vignette, popupContainer.transform,
                hpSegs, ammoSegs, pauseBtn, adsBtn, reloadBtn, fireTrigger,
                calibrateBtn, swatch, visionDetector, uiFont,
                lobbyObj, pauseObj, resumeBtn, pauseLobbyBtn,
                summaryObj, summaryTitle, summaryStats, playAgainBtn, summaryLobbyBtn
            );
        }

        private static GameObject BuildLobbyOverlay(Transform canvasRoot, PvPRelayClient relayClient, PvPMatchController matchCtrl, WeaponController weaponCtrl, Font uiFont)
        {
            GameObject cardGo = new GameObject("LobbyOverlay");
            cardGo.transform.SetParent(canvasRoot, false);
            Image overlay = cardGo.AddComponent<Image>();
            overlay.color = new Color(0.06f, 0.08f, 0.12f, 0.88f);
            RectTransform rt = overlay.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(820f, 600f);

            LobbyMenuUI lobby = cardGo.AddComponent<LobbyMenuUI>();

            CreateUIText("Title", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 240f), new Vector2(720f, 65f), "AR TACTICAL SHOOTER", 42, Color.white, uiFont);
            Button soloBtn = CreateRoundButton("SoloBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(480f, 72f), "SOLO TARGET PRACTICE", new Color(0.18f, 0.58f, 0.36f), uiFont);

            // Weapon & Team Selector Row
            Button weaponBtn = CreateRoundButton("WeaponToggleBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(-135f, 70f), new Vector2(250f, 56f), "WEAPON: RIFLE (20)", new Color(0.22f, 0.26f, 0.34f), uiFont);
            Button teamBtn = CreateRoundButton("TeamToggleBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(135f, 70f), new Vector2(250f, 56f), "TEAM: RED", new Color(0.75f, 0.22f, 0.22f), uiFont);

            InputField urlInput = CreateInputField("RelayUrlInput", overlay.transform, new Vector2(0f, -5f), new Vector2(560f, 54f), "wss://ar-shooter-relay.onrender.com", uiFont);
            InputField codeInput = CreateInputField("RoomCodeInput", overlay.transform, new Vector2(-135f, -78f), new Vector2(260f, 60f), "CODE", uiFont);
            Button createBtn = CreateRoundButton("CreateRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(135f, -78f), new Vector2(240f, 60f), "CREATE TDM", new Color(0.2f, 0.44f, 0.85f), uiFont);
            Button joinBtn = CreateRoundButton("JoinRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -155f), new Vector2(480f, 62f), "JOIN ROOM", new Color(0.26f, 0.32f, 0.44f), uiFont);
            Text statusText = CreateUIText("LobbyStatus", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(760f, 50f), "Select Weapon / Team and start Solo or PvP", 24, new Color(0.85f, 0.9f, 1f), uiFont);

            lobby.ConfigureReferences(
                cardGo, relayClient, matchCtrl, weaponCtrl,
                soloBtn, createBtn, joinBtn,
                weaponBtn, weaponBtn.GetComponentInChildren<Text>(),
                teamBtn, teamBtn.GetComponentInChildren<Text>(),
                codeInput, urlInput, statusText
            );
            return cardGo;
        }

        private static (GameObject root, Button resume, Button toLobby) BuildPauseOverlay(Transform canvasRoot, Font uiFont)
        {
            GameObject card = new GameObject("PauseOverlay");
            card.transform.SetParent(canvasRoot, false);
            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.9f);
            bg.rectTransform.sizeDelta = new Vector2(480f, 340f);

            CreateUIText("PauseTitle", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(400f, 60f), "PAUSED", 40, Color.white, uiFont);
            Button resume = CreateRoundButton("ResumeBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(340f, 68f), "RESUME", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button toLobby = CreateRoundButton("PauseLobbyBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -75f), new Vector2(340f, 68f), "MAIN LOBBY", new Color(0.3f, 0.34f, 0.42f), uiFont);
            return (card, resume, toLobby);
        }

        private static (GameObject root, Text title, Text stats, Button again, Button toLobby) BuildSummaryOverlay(Transform canvasRoot, Font uiFont)
        {
            GameObject card = new GameObject("SummaryOverlay");
            card.transform.SetParent(canvasRoot, false);
            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.92f);
            bg.rectTransform.sizeDelta = new Vector2(720f, 400f);

            Text title = CreateUIText("SummaryTitle", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 125f), new Vector2(640f, 65f), "MATCH COMPLETE", 42, Color.white, uiFont);
            Text stats = CreateUIText("SummaryStats", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 35f), new Vector2(660f, 60f), "KILLS: 0 | HEADSHOTS: 0 | ACCURACY: 0%", 26, new Color(0.9f, 0.95f, 1f), uiFont);
            Button again = CreateRoundButton("PlayAgainBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -85f), new Vector2(250f, 70f), "PLAY AGAIN", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button toLobby = CreateRoundButton("SummaryLobbyBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(140f, -85f), new Vector2(250f, 70f), "LOBBY", new Color(0.3f, 0.34f, 0.42f), uiFont);
            return (card, title, stats, again, toLobby);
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

            int fontSize = label.Length > 10 ? 20 : 26;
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
