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
    /// Automatically configures URP, Optional ARCore + ARKit loaders, Android 11+ PlayerSettings,
    /// and builds the full Light Wars-inspired scene & APK in headless cloud CI.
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
            CreateMainScene();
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
            PlayerSettings.productName = "Light Wars Tactical AR";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android 11 (API 30) minimum through latest Android version + OpenGLES3
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.arshooter.tactical");
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)30;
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

            // Make ARCore Optional so phones without Google Play Services for AR still install & run via WebCam fallback
            var arCoreSettingsType = System.Type.GetType("UnityEditor.XR.ARCore.ARCoreSettings, Unity.XR.ARCore.Editor");
            if (arCoreSettingsType != null)
            {
                const string arCorePath = "Assets/Settings/ARCoreSettings.asset";
                var arCoreSettings = AssetDatabase.LoadAssetAtPath(arCorePath, arCoreSettingsType);
                if (arCoreSettings == null)
                {
                    arCoreSettings = ScriptableObject.CreateInstance(arCoreSettingsType);
                    AssetDatabase.CreateAsset(arCoreSettings, arCorePath);
                }
                var reqProp = arCoreSettingsType.GetProperty("requirement");
                if (reqProp != null && reqProp.CanWrite)
                {
                    var optionalVal = System.Enum.Parse(reqProp.PropertyType, "Optional");
                    reqProp.SetValue(arCoreSettings, optionalVal);
                }
                EditorUtility.SetDirty(arCoreSettings);
                EditorBuildSettings.AddConfigObject("Unity.XR.ARCore.ARCoreSettings", arCoreSettings, true);
            }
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

        private static void CreateMainScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject arSessionGo = new GameObject("AR Session");
            ARSession arSession = arSessionGo.AddComponent<ARSession>();
            arSessionGo.AddComponent<ARInputManager>();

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

            var (fallbackQuad, fallbackRenderer) = BuildFallbackCameraQuad(arCamGo.transform);

            // Weapon Viewmodel Root with dynamic WeaponModelBuilder
            GameObject weaponRootGo = new GameObject("WeaponViewmodel");
            weaponRootGo.transform.SetParent(arCamGo.transform, false);
            weaponRootGo.transform.localPosition = new Vector3(0.16f, -0.17f, 0.40f);
            WeaponModelBuilder modelBuilder = weaponRootGo.AddComponent<WeaponModelBuilder>();

            // Core Systems
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameSettings>();
            systemsGo.AddComponent<ProgressionManager>();
            systemsGo.AddComponent<GameManager>();
            systemsGo.AddComponent<ProceduralSFX>();

            ARCameraPermissionHelper permHelper = systemsGo.AddComponent<ARCameraPermissionHelper>();
            permHelper.Configure(arSession, arCamManager, cam, fallbackQuad, fallbackRenderer);

            ARCameraFrameSampler frameSampler = systemsGo.AddComponent<ARCameraFrameSampler>();
            frameSampler.SetCameraManager(arCamManager, permHelper);
            ShirtColorCalibrator calibrator = systemsGo.AddComponent<ShirtColorCalibrator>();
            OpponentVisionDetector visionDetector = systemsGo.AddComponent<OpponentVisionDetector>();
            visionDetector.SetReferences(frameSampler, calibrator);

            SafetyMonitor safetyMonitor = systemsGo.AddComponent<SafetyMonitor>();
            safetyMonitor.SetFrameSampler(frameSampler);

            WeaponController weaponCtrl = systemsGo.AddComponent<WeaponController>();
            weaponCtrl.SetReferences(cam, weaponRootGo.transform, modelBuilder, visionDetector, safetyMonitor);

            ThrowableSystem throwSys = systemsGo.AddComponent<ThrowableSystem>();
            throwSys.SetCamera(cam);

            DroneSpawner spawner = systemsGo.AddComponent<DroneSpawner>();
            spawner.SetWeapon(weaponCtrl);
            spawner.gameObject.SetActive(false);

            PvPRelayClient relayClient = systemsGo.AddComponent<PvPRelayClient>();
            PvPMatchController matchCtrl = systemsGo.AddComponent<PvPMatchController>();
            matchCtrl.SetReferences(relayClient, weaponCtrl, throwSys, spawner, permHelper);

            BuildHUDCanvas(weaponCtrl, throwSys, matchCtrl, safetyMonitor, visionDetector, relayClient, permHelper, spawner);

            GameObject eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<EventSystem>();
            eventSysGo.AddComponent<StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static (GameObject quad, Renderer quadRenderer) BuildFallbackCameraQuad(Transform parentCam)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FallbackCameraQuad";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parentCam, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 75f);
            quad.transform.localScale = new Vector3(120f, 70f, 1f);

            Renderer r = quad.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
            quad.SetActive(false);
            return (quad, r);
        }

        private static void BuildHUDCanvas(
            WeaponController weaponCtrl,
            ThrowableSystem throwSys,
            PvPMatchController matchCtrl,
            SafetyMonitor safety,
            OpponentVisionDetector visionDetector,
            PvPRelayClient relayClient,
            ARCameraPermissionHelper permHelper,
            DroneSpawner spawner)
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
            ArmoryAndMetaUI metaUI = canvasGo.AddComponent<ArmoryAndMetaUI>();

            // Vignette & Flashbang Overlay
            Image vignette = CreatePanel("DamageVignette", canvasGo.transform, Vector2.zero, Vector2.one, new Color(0.85f, 0.05f, 0.05f, 0f));
            vignette.raycastTarget = false;
            Image flashOverlay = CreatePanel("FlashOverlay", canvasGo.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
            flashOverlay.raycastTarget = false;

            // Top-Left Pause & Timer
            Button pauseBtn = CreateRoundButton("PauseButton", canvasGo.transform, new Vector2(0f, 1f), new Vector2(70f, -70f), new Vector2(84f, 84f), "||", new Color(0.1f, 0.12f, 0.16f, 0.78f), uiFont);
            Text timerText = CreateUIText("TimerText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(215f, -70f), new Vector2(180f, 60f), "03:00", 38, Color.white, uiFont);

            // Top-Center Feed / Wave Pill
            Image feedBg = CreatePanel("FeedPillBg", canvasGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Color(0.08f, 0.10f, 0.14f, 0.75f));
            feedBg.rectTransform.anchoredPosition = new Vector2(0f, -58f);
            feedBg.rectTransform.sizeDelta = new Vector2(420f, 48f);
            feedBg.raycastTarget = false;
            Text feedPillText = CreateUIText("FeedPillText", feedBg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 44f), "WAVE 1", 24, new Color(0.9f, 0.96f, 1f), uiFont);

            // Top-Right L-Bucks & Shirt Calibration
            Text bucksHudText = CreateUIText("LBucksHudText", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-340f, -70f), new Vector2(180f, 50f), "L$ 350", 28, new Color(1f, 0.85f, 0.22f), uiFont);
            Button calibrateBtn = CreateRoundButton("CalibrateButton", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-135f, -70f), new Vector2(210f, 64f), "LOCK SHIRT", new Color(0.15f, 0.18f, 0.24f, 0.82f), uiFont);
            Image swatch = CreatePanel("ShirtSwatch", calibrateBtn.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.red);
            swatch.rectTransform.anchoredPosition = new Vector2(22f, 0f);
            swatch.rectTransform.sizeDelta = new Vector2(22f, 22f);
            swatch.raycastTarget = false;

            // Left 500 HP Bar
            Text healthText = CreateUIText("HealthText", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(56f, 245f), new Vector2(120f, 50f), "500", 34, Color.white, uiFont);
            List<Image> hpSegs = CreateSegmentedColumn("HealthSegments", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(46f, 0f), 20);

            // Right Ammo Gauge & Spare Mags (spaced cleanly away from RELOAD/FIRE circles)
            Text ammoText = CreateUIText("AmmoText", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-56f, 245f), new Vector2(150f, 50f), "17/17", 30, Color.white, uiFont);
            List<Image> ammoSegs = CreateSegmentedColumn("AmmoSegments", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-42f, 0f), 20);
            Text spareMagsText = CreateUIText("SpareMagsText", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-56f, -230f), new Vector2(150f, 40f), "MAGS ∞", 22, new Color(0.8f, 0.88f, 1f), uiFont);

            // Center Crosshair, Datascope, X HitMarker, Safety & Reload Prompts
            Text crosshairText = CreateUIText("CrosshairDot", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), "+", 38, new Color(1f, 1f, 1f, 0.85f), uiFont);
            Text datascopeText = CreateUIText("DatascopeText", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -155f), new Vector2(360f, 44f), "HP 500 | AMMO 17/17", 24, new Color(0.25f, 1f, 0.55f), uiFont);
            Image hitMarker = CreateXHitMarker("HitMarker", canvasGo.transform);

            Text reloadPrompt = CreateUIText("ReloadPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(320f, 55f), "RELOAD", 34, new Color(1f, 0.25f, 0.25f), uiFont);
            Text safetyAlert = CreateUIText("SafetyAlertPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(920f, 65f), "TARGET IDENTITY UNCLEAR — CHANGE ANGLE", 30, new Color(1f, 0.22f, 0.22f), uiFont);

            // Bottom-Left: Throwable stacked above AIM (Light Wars layout)
            Button aimBtn = CreateRoundButton("AIMButton", canvasGo.transform, new Vector2(0f, 0f), new Vector2(165f, 140f), new Vector2(160f, 160f), "AIM", new Color(0.15f, 0.18f, 0.24f, 0.85f), uiFont);
            Button throwBtn = CreateRoundButton("ThrowableButton", canvasGo.transform, new Vector2(0f, 0f), new Vector2(165f, 315f), new Vector2(115f, 115f), "FRAG\nx2", new Color(0.20f, 0.35f, 0.24f, 0.85f), uiFont);
            Text throwTxt = throwBtn.GetComponentInChildren<Text>();

            // Bottom-Right: Reload stacked above FIRE (shifted left of ammo bar)
            Button fireBtn = CreateRoundButton("FireButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-180f, 145f), new Vector2(175f, 175f), "FIRE", new Color(0.88f, 0.22f, 0.22f, 0.86f), uiFont);
            EventTrigger fireTrigger = fireBtn.gameObject.AddComponent<EventTrigger>();
            Button reloadBtn = CreateRoundButton("ReloadButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-180f, 325f), new Vector2(115f, 115f), "RELOAD", new Color(0.15f, 0.18f, 0.24f, 0.85f), uiFont);

            GameObject popupContainer = new GameObject("DamagePopups");
            popupContainer.transform.SetParent(canvasGo.transform, false);
            RectTransform popupRt = popupContainer.AddComponent<RectTransform>();
            popupRt.anchorMin = Vector2.zero;
            popupRt.anchorMax = Vector2.one;
            popupRt.offsetMin = Vector2.zero;
            popupRt.offsetMax = Vector2.zero;

            BuildMetaPanels(canvasGo.transform, metaUI, weaponCtrl, throwSys, uiFont);
            var (lobbyObj, safetyModalObj) = BuildLobbyOverlay(canvasGo.transform, relayClient, matchCtrl, metaUI, uiFont);
            var (pauseObj, resumeBtn, recenterBtn, pauseRestartBtn, pauseLobbyBtn) = BuildPauseOverlay(canvasGo.transform, uiFont);
            var (summaryObj, summaryTitle, summaryStats, podiumTxt, playAgainBtn, summaryLobbyBtn) = BuildSummaryOverlay(canvasGo.transform, uiFont);

            hud.ConfigureReferences(
                weaponCtrl, throwSys, matchCtrl, safety, visionDetector, permHelper, spawner, metaUI,
                timerText, feedPillText, bucksHudText, healthText, ammoText, spareMagsText,
                reloadPrompt, safetyAlert, crosshairText, datascopeText,
                hitMarker, vignette, flashOverlay, popupContainer.transform,
                hpSegs, ammoSegs, pauseBtn, aimBtn, reloadBtn, throwBtn, throwTxt,
                calibrateBtn, swatch, fireTrigger, uiFont,
                lobbyObj, safetyModalObj, pauseObj, resumeBtn, recenterBtn, pauseRestartBtn, pauseLobbyBtn,
                summaryObj, summaryTitle, summaryStats, podiumTxt, playAgainBtn, summaryLobbyBtn
            );
        }

        private static (GameObject lobbyObj, GameObject safeModalObj) BuildLobbyOverlay(Transform canvasRoot, PvPRelayClient relayClient, PvPMatchController matchCtrl, ArmoryAndMetaUI metaUI, Font uiFont)
        {
            GameObject cardGo = new GameObject("LobbyOverlay");
            cardGo.transform.SetParent(canvasRoot, false);
            Image overlay = cardGo.AddComponent<Image>();
            overlay.color = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            RectTransform rt = overlay.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(900f, 670f);

            LobbyMenuUI lobby = cardGo.AddComponent<LobbyMenuUI>();

            CreateUIText("Title", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 280f), new Vector2(820f, 60f), "LIGHT WARS TACTICAL AR", 40, Color.white, uiFont);

            // Row 1: Solo & Practice
            Button soloBtn = CreateRoundButton("SoloBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(-150f, 195f), new Vector2(280f, 68f), "SOLO (WAVES)", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button practiceBtn = CreateRoundButton("PracticeBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(150f, 195f), new Vector2(280f, 68f), "PRACTICE", new Color(0.22f, 0.48f, 0.42f), uiFont);

            // Row 2: Armory / Gunsmith, Supply Drops, Settings
            Button armoryBtn = CreateRoundButton("ArmoryBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(-215f, 110f), new Vector2(200f, 56f), "GUNSMITH", new Color(0.32f, 0.28f, 0.52f), uiFont);
            Button supplyBtn = CreateRoundButton("SupplyBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(200f, 56f), "SUPPLY DROPS", new Color(0.68f, 0.46f, 0.14f), uiFont);
            Button settingsBtn = CreateRoundButton("SettingsBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(215f, 110f), new Vector2(200f, 56f), "SETTINGS", new Color(0.24f, 0.28f, 0.35f), uiFont);

            // Row 3: Rules & Team
            Button rulesBtn = CreateRoundButton("RulesToggleBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(-150f, 35f), new Vector2(280f, 52f), "RULES: GUNSMITH ON", new Color(0.22f, 0.26f, 0.34f), uiFont);
            Button teamBtn = CreateRoundButton("TeamToggleBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(150f, 35f), new Vector2(280f, 52f), "TEAM: RED", new Color(0.75f, 0.22f, 0.22f), uiFont);

            // Row 4: Relay & Squad Room
            InputField urlInput = CreateInputField("RelayUrlInput", overlay.transform, new Vector2(0f, -35f), new Vector2(580f, 50f), "wss://ar-shooter-relay.onrender.com", uiFont);
            InputField codeInput = CreateInputField("RoomCodeInput", overlay.transform, new Vector2(-180f, -105f), new Vector2(220f, 58f), "K7QX", uiFont);
            Button ffaBtn = CreateRoundButton("CreateFFABtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(45f, -105f), new Vector2(190f, 58f), "FFA (4P)", new Color(0.2f, 0.44f, 0.85f), uiFont);
            Button teamsBtn = CreateRoundButton("CreateTeamsBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(250f, -105f), new Vector2(190f, 58f), "3v3 TEAMS", new Color(0.28f, 0.36f, 0.78f), uiFont);
            Button joinBtn = CreateRoundButton("JoinRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(560f, 60f), "JOIN SQUAD BY CODE", new Color(0.26f, 0.32f, 0.44f), uiFont);
            Text statusText = CreateUIText("LobbyStatus", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -255f), new Vector2(820f, 50f), "500 HP · 17 Guns · Gunsmith · Solo Waves & Squad PvP", 22, new Color(0.85f, 0.9f, 1f), uiFont);

            // Check Your Surroundings Safety Modal
            GameObject safeModal = new GameObject("SafetyConfirmModal");
            safeModal.transform.SetParent(canvasRoot, false);
            Image safeBg = safeModal.AddComponent<Image>();
            safeBg.color = new Color(0.05f, 0.06f, 0.09f, 0.96f);
            safeBg.rectTransform.sizeDelta = new Vector2(760f, 400f);
            CreateUIText("SafeTitle", safeModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(680f, 60f), "CHECK YOUR SURROUNDINGS", 36, new Color(1f, 0.82f, 0.25f), uiFont);
            CreateUIText("SafeBody", safeModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(680f, 110f), "Play only indoors or in an enclosed private yard.\nTurn in place — do NOT walk, run, or climb while aiming.", 24, Color.white, uiFont);
            Button confirmSafeBtn = CreateRoundButton("ConfirmSafeBtn", safeModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(460f, 70f), "MY SPACE IS CLEAR — PLAY", new Color(0.18f, 0.58f, 0.36f), uiFont);

            lobby.ConfigureReferences(
                cardGo, safeModal, relayClient, matchCtrl, metaUI,
                soloBtn, practiceBtn, ffaBtn, teamsBtn, joinBtn,
                rulesBtn, rulesBtn.GetComponentInChildren<Text>(),
                teamBtn, teamBtn.GetComponentInChildren<Text>(),
                armoryBtn, supplyBtn, settingsBtn, confirmSafeBtn,
                codeInput, urlInput, statusText
            );
            return (cardGo, safeModal);
        }

        private static void BuildMetaPanels(Transform canvasRoot, ArmoryAndMetaUI metaUI, WeaponController weaponCtrl, ThrowableSystem throwSys, Font uiFont)
        {
            // 1. Armory / Gunsmith Panel
            GameObject armory = CreateModalCard("ArmoryPanel", canvasRoot, new Vector2(920f, 660f));
            Text aTitle = CreateUIText("ArmoryTitle", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 265f), new Vector2(860f, 55f), "VIPER [Pistol] | L$ 350", 30, Color.white, uiFont);
            Text aStats = CreateUIText("ArmoryStats", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 205f), new Vector2(860f, 45f), "DMG: 25 | RPM: 306 | MAG: 17", 24, new Color(0.8f, 0.9f, 1f), uiFont);

            Button prevBtn = CreateRoundButton("PrevGun", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(-280f, 130f), new Vector2(180f, 60f), "< PREV GUN", new Color(0.24f, 0.28f, 0.36f), uiFont);
            Button actionBtn = CreateRoundButton("BuyEquipGun", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(300f, 60f), "EQUIPPED", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button nextBtn = CreateRoundButton("NextGun", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(280f, 130f), new Vector2(180f, 60f), "NEXT GUN >", new Color(0.24f, 0.28f, 0.36f), uiFont);

            Button finishBtn = CreateRoundButton("FinishBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(-210f, 40f), new Vector2(380f, 56f), "FINISH: FACTORY", new Color(0.28f, 0.26f, 0.42f), uiFont);
            Button opticBtn = CreateRoundButton("OpticBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(210f, 40f), new Vector2(380f, 56f), "OPTIC: IRONS", new Color(0.22f, 0.28f, 0.38f), uiFont);
            Button muzzleBtn = CreateRoundButton("MuzzleBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(-210f, -35f), new Vector2(380f, 56f), "MUZZLE: FACTORY", new Color(0.22f, 0.28f, 0.38f), uiFont);
            Button magBtn = CreateRoundButton("MagBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(210f, -35f), new Vector2(380f, 56f), "MAG: FACTORY", new Color(0.22f, 0.28f, 0.38f), uiFont);
            Button tracerBtn = CreateRoundButton("TracerBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(-210f, -110f), new Vector2(380f, 56f), "TRACER: GOLD", new Color(0.22f, 0.28f, 0.38f), uiFont);
            Button throwBtn = CreateRoundButton("GearBtn", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(210f, -110f), new Vector2(380f, 56f), "GEAR: FRAG", new Color(0.22f, 0.34f, 0.28f), uiFont);

            Button closeArmory = CreateRoundButton("CloseArmory", armory.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -215f), new Vector2(320f, 64f), "BACK TO LOBBY", new Color(0.35f, 0.24f, 0.24f), uiFont);

            prevBtn.onClick.AddListener(metaUI.PrevGun);
            nextBtn.onClick.AddListener(metaUI.NextGun);
            actionBtn.onClick.AddListener(metaUI.BuyOrEquipSelectedGun);
            finishBtn.onClick.AddListener(metaUI.CycleFinish);
            opticBtn.onClick.AddListener(metaUI.CycleOptic);
            muzzleBtn.onClick.AddListener(metaUI.CycleMuzzle);
            magBtn.onClick.AddListener(metaUI.CycleMag);
            tracerBtn.onClick.AddListener(metaUI.CycleTracer);
            throwBtn.onClick.AddListener(metaUI.CycleThrowable);
            closeArmory.onClick.AddListener(metaUI.CloseAll);
            armory.SetActive(false);

            // 2. Supply Drops & Daily Spin Panel
            GameObject supply = CreateModalCard("SupplyPanel", canvasRoot, new Vector2(780f, 480f));
            CreateUIText("SupplyTitle", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(700f, 55f), "SUPPLY DROPS & DAILY SPIN", 34, new Color(1f, 0.85f, 0.25f), uiFont);
            Text sCount = CreateUIText("SupplyCount", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(720f, 45f), "DROPS: 2 | L$ 350", 24, Color.white, uiFont);
            Button chestBtn = CreateRoundButton("ChestBtn", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(-150f, 20f), new Vector2(280f, 76f), "TAP TO OPEN DROP", new Color(0.68f, 0.44f, 0.14f), uiFont);
            Button spinBtn = CreateRoundButton("SpinBtn", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(150f, 20f), new Vector2(260f, 76f), "DAILY SPIN (FREE)", new Color(0.22f, 0.48f, 0.82f), uiFont);
            Text sResult = CreateUIText("SupplyResult", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -75f), new Vector2(720f, 60f), "Tap chest 4x to boost rarity odds!", 24, new Color(0.85f, 0.96f, 1f), uiFont);
            Button closeSupply = CreateRoundButton("CloseSupply", supply.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -165f), new Vector2(300f, 60f), "BACK", new Color(0.32f, 0.34f, 0.40f), uiFont);

            chestBtn.onClick.AddListener(metaUI.TapSupplyChest);
            spinBtn.onClick.AddListener(metaUI.SpinDaily);
            closeSupply.onClick.AddListener(metaUI.CloseAll);
            supply.SetActive(false);

            // 3. Settings & Safety Panel
            GameObject settings = CreateModalCard("SettingsPanel", canvasRoot, new Vector2(780f, 540f));
            CreateUIText("SettingsTitle", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(680f, 55f), "SETTINGS & SAFETY", 34, Color.white, uiFont);
            Button hfBtn = CreateRoundButton("HideFlashesBtn", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(-180f, 115f), new Vector2(330f, 60f), "HIDE FLASHES: OFF", new Color(0.22f, 0.28f, 0.36f), uiFont);
            Button vibBtn = CreateRoundButton("VibrationBtn", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(180f, 115f), new Vector2(330f, 60f), "VIBRATION: ON", new Color(0.22f, 0.28f, 0.36f), uiFont);
            Button fpsBtn = CreateRoundButton("FpsBtn", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(-180f, 35f), new Vector2(330f, 60f), "TARGET FPS: 60", new Color(0.22f, 0.28f, 0.36f), uiFont);
            Button crossBtn = CreateRoundButton("CrossBtn", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(180f, 35f), new Vector2(330f, 60f), "CENTER CROSSHAIR: OFF", new Color(0.22f, 0.28f, 0.36f), uiFont);
            Text rulesTxt = CreateUIText("SafetyRulesText", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -75f), new Vector2(700f, 95f), "Safety rules", 22, new Color(0.88f, 0.92f, 1f), uiFont);
            Button closeSettings = CreateRoundButton("CloseSettings", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -195f), new Vector2(300f, 60f), "BACK", new Color(0.32f, 0.34f, 0.40f), uiFont);

            hfBtn.onClick.AddListener(metaUI.ToggleHideFlashes);
            vibBtn.onClick.AddListener(metaUI.ToggleVibration);
            fpsBtn.onClick.AddListener(metaUI.ToggleFps);
            crossBtn.onClick.AddListener(metaUI.ToggleCrosshair);
            closeSettings.onClick.AddListener(metaUI.CloseAll);
            settings.SetActive(false);

            metaUI.ConfigureReferences(
                weaponCtrl, throwSys,
                armory, aTitle, aStats, actionBtn.GetComponentInChildren<Text>(),
                finishBtn.GetComponentInChildren<Text>(), opticBtn.GetComponentInChildren<Text>(),
                muzzleBtn.GetComponentInChildren<Text>(), magBtn.GetComponentInChildren<Text>(),
                tracerBtn.GetComponentInChildren<Text>(), throwBtn.GetComponentInChildren<Text>(),
                supply, sCount, sResult, chestBtn.GetComponentInChildren<Text>(),
                settings, hfBtn.GetComponentInChildren<Text>(), vibBtn.GetComponentInChildren<Text>(),
                fpsBtn.GetComponentInChildren<Text>(), crossBtn.GetComponentInChildren<Text>(), rulesTxt
            );
        }

        private static GameObject CreateModalCard(string name, Transform parent, Vector2 size)
        {
            GameObject card = new GameObject(name);
            card.transform.SetParent(parent, false);
            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.11f, 0.96f);
            bg.rectTransform.sizeDelta = size;
            return card;
        }

        private static (GameObject root, Button resume, Button recenter, Button restart, Button toLobby) BuildPauseOverlay(Transform canvasRoot, Font uiFont)
        {
            GameObject card = CreateModalCard("PauseOverlay", canvasRoot, new Vector2(520f, 470f));
            CreateUIText("PauseTitle", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 175f), new Vector2(400f, 60f), "PAUSED", 40, Color.white, uiFont);
            Button resume = CreateRoundButton("ResumeBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(360f, 64f), "RESUME", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button recenter = CreateRoundButton("RecenterBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(360f, 64f), "RECENTER GYRO & DRONES", new Color(0.2f, 0.44f, 0.85f), uiFont);
            Button restart = CreateRoundButton("RestartBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(360f, 64f), "RESTART MATCH", new Color(0.28f, 0.32f, 0.42f), uiFont);
            Button toLobby = CreateRoundButton("PauseLobbyBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(360f, 64f), "EXIT TO LOBBY", new Color(0.55f, 0.22f, 0.24f), uiFont);
            return (card, resume, recenter, restart, toLobby);
        }

        private static (GameObject root, Text title, Text stats, Text podium, Button again, Button toLobby) BuildSummaryOverlay(Transform canvasRoot, Font uiFont)
        {
            GameObject card = CreateModalCard("SummaryOverlay", canvasRoot, new Vector2(820f, 440f));
            Text title = CreateUIText("SummaryTitle", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 145f), new Vector2(720f, 60f), "VICTORY", 42, new Color(1f, 0.85f, 0.25f), uiFont);
            Text stats = CreateUIText("SummaryStats", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 65f), new Vector2(760f, 50f), "WAVE: 1 | KILLS: 0 | HEADSHOTS: 0", 24, Color.white, uiFont);
            Text podium = CreateUIText("PodiumText", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(780f, 55f), "PODIUM", 22, new Color(0.85f, 0.95f, 1f), uiFont);
            Button again = CreateRoundButton("PlayAgainBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(-150f, -120f), new Vector2(260f, 68f), "PLAY AGAIN", new Color(0.18f, 0.58f, 0.36f), uiFont);
            Button toLobby = CreateRoundButton("SummaryLobbyBtn", card.transform, new Vector2(0.5f, 0.5f), new Vector2(150f, -120f), new Vector2(260f, 68f), "LOBBY", new Color(0.3f, 0.34f, 0.42f), uiFont);
            return (card, title, stats, podium, again, toLobby);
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

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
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

            int fontSize = label.Length > 10 ? 20 : 25;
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
