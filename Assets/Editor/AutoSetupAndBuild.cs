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
using TMPro;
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
    /// Automatically configures URP, PlayerSettings, builds the SoloPractice AR scene,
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

            // Ensure ARBackgroundRendererFeature is attached for live camera passthrough
            bool hasARFeature = false;
            foreach (var feature in rendererData.rendererFeatures)
            {
                if (feature is ARBackgroundRendererFeature)
                {
                    hasARFeature = true;
                    break;
                }
            }
            if (!hasARFeature)
            {
                var arFeature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                arFeature.name = "ARBackgroundRendererFeature";
                AssetDatabase.AddObjectToAsset(arFeature, rendererData);
                rendererData.rendererFeatures.Add(arFeature);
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

            // Android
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

            if (general.Manager == null)
            {
                XRManagerSettings manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = $"{group}_XRManagerSettings";
                AssetDatabase.AddObjectToAsset(manager, general);
                general.Manager = manager;
            }

            XRPackageMetadataStore.AssignLoader(general.Manager, loaderTypeName, group);
            EditorUtility.SetDirty(perBuildTarget);
        }

        private static void CreateSoloPracticeScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional Light
            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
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

            // Procedural 3D Rifle Viewmodel
            var (weaponRoot, muzzlePoint, muzzleFlash) = BuildProceduralRifle(arCamGo.transform);

            // Core Managers & Phase 2 Vision
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameManager>();
            var permHelper = systemsGo.AddComponent<ARCameraPermissionHelper>();
            SerializedObject permSo = new SerializedObject(permHelper);
            permSo.FindProperty("arSession").objectReferenceValue = arSession;
            permSo.ApplyModifiedPropertiesWithoutUndo();

            ARCameraFrameSampler frameSampler = systemsGo.AddComponent<ARCameraFrameSampler>();
            frameSampler.SetCameraManager(arCamManager);
            ShirtColorCalibrator calibrator = systemsGo.AddComponent<ShirtColorCalibrator>();
            OpponentVisionDetector visionDetector = systemsGo.AddComponent<OpponentVisionDetector>();
            visionDetector.SetReferences(frameSampler, calibrator);

            DroneSpawner spawner = systemsGo.AddComponent<DroneSpawner>();

            WeaponController weaponCtrl = systemsGo.AddComponent<WeaponController>();
            weaponCtrl.SetReferences(cam, weaponRoot, muzzlePoint, muzzleFlash, visionDetector);

            PvPRelayClient relayClient = systemsGo.AddComponent<PvPRelayClient>();
            PvPMatchController matchCtrl = systemsGo.AddComponent<PvPMatchController>();
            matchCtrl.SetReferences(relayClient, weaponCtrl, spawner);

            // HUD + Lobby + EventSystem
            BuildHUDCanvas(weaponCtrl, visionDetector, relayClient, matchCtrl);

            GameObject eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<EventSystem>();
            eventSysGo.AddComponent<StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static (Transform root, Transform muzzle, GameObject flash) BuildProceduralRifle(Transform parentCam)
        {
            GameObject root = new GameObject("RifleViewmodel");
            root.transform.SetParent(parentCam, false);
            root.transform.localPosition = new Vector3(0.18f, -0.18f, 0.42f);

            Material darkMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.13f, 0.14f, 0.16f) };
            Material gunMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.24f, 0.27f) };

            CreatePart("Receiver", root.transform, new Vector3(0f, 0f, 0f), new Vector3(0.055f, 0.075f, 0.28f), darkMetal);
            CreatePart("Barrel", root.transform, new Vector3(0f, 0.015f, 0.24f), new Vector3(0.022f, 0.022f, 0.26f), gunMetal);
            CreatePart("Handguard", root.transform, new Vector3(0f, 0.01f, 0.17f), new Vector3(0.048f, 0.052f, 0.18f), darkMetal);
            CreatePart("Magazine", root.transform, new Vector3(0f, -0.08f, 0.04f), new Vector3(0.032f, 0.12f, 0.06f), gunMetal);

            // Rear Iron Sight (Left/Right posts)
            CreatePart("RearSightLeft", root.transform, new Vector3(-0.014f, 0.055f, -0.08f), new Vector3(0.006f, 0.028f, 0.015f), darkMetal);
            CreatePart("RearSightRight", root.transform, new Vector3(0.014f, 0.055f, -0.08f), new Vector3(0.006f, 0.028f, 0.015f), darkMetal);
            // Front Iron Sight Post
            CreatePart("FrontSightPost", root.transform, new Vector3(0f, 0.055f, 0.22f), new Vector3(0.005f, 0.028f, 0.01f), darkMetal);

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
            Button pauseBtn = CreateRoundButton("PauseButton", canvasGo.transform, new Vector2(0f, 1f), new Vector2(70f, -70f), new Vector2(84f, 84f), "||", new Color(0.1f, 0.1f, 0.12f, 0.65f));
            TextMeshProUGUI timerText = CreateTMP("TimerText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(210f, -70f), new Vector2(180f, 60f), "02:00", 38, Color.white);
            TextMeshProUGUI elimsText = CreateTMP("ElimsText", canvasGo.transform, new Vector2(0f, 1f), new Vector2(400f, -70f), new Vector2(180f, 50f), "KILLS: 0", 28, new Color(0.85f, 0.95f, 1f));

            // Left Health Bar (20 segments)
            TextMeshProUGUI healthText = CreateTMP("HealthText", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 250f), new Vector2(100f, 50f), "100", 34, Color.white);
            List<Image> hpSegs = CreateSegmentedColumn("HealthSegments", canvasGo.transform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), 20);

            // Right Ammo Bar (20 segments)
            TextMeshProUGUI ammoText = CreateTMP("AmmoText", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-90f, 250f), new Vector2(140f, 50f), "20 / 20", 30, Color.white);
            List<Image> ammoSegs = CreateSegmentedColumn("AmmoSegments", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(-70f, 0f), 20);

            // Center Reticle, HitMarker, Prompts
            CreateTMP("CrosshairDot", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), "+", 32, new Color(1f, 1f, 1f, 0.7f));
            Image hitMarker = CreatePanel("HitMarker", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white);
            hitMarker.rectTransform.sizeDelta = new Vector2(36f, 36f);
            hitMarker.raycastTarget = false;

            TextMeshProUGUI reloadPrompt = CreateTMP("ReloadPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(300f, 50f), "RELOAD", 34, new Color(1f, 0.25f, 0.25f));
            TextMeshProUGUI unclearPrompt = CreateTMP("UnclearTargetPrompt", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(800f, 60f), "TARGET IDENTITY UNCLEAR — CHANGE ANGLE", 32, new Color(1f, 0.2f, 0.2f));

            // Bottom-Left Fire Button
            Button fireBtn = CreateRoundButton("FireButton", canvasGo.transform, new Vector2(0f, 0f), new Vector2(140f, 140f), new Vector2(160f, 160f), "FIRE", new Color(0.85f, 0.2f, 0.2f, 0.7f));
            EventTrigger fireTrigger = fireBtn.gameObject.AddComponent<EventTrigger>();

            // Bottom-Right ADS & Reload Buttons
            Button adsBtn = CreateRoundButton("ADSButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-140f, 140f), new Vector2(150f, 150f), "ADS", new Color(0.15f, 0.18f, 0.24f, 0.75f));
            Button reloadBtn = CreateRoundButton("ReloadButton", canvasGo.transform, new Vector2(1f, 0f), new Vector2(-140f, 310f), new Vector2(110f, 110f), "↻", new Color(0.15f, 0.18f, 0.24f, 0.75f));

            // Top-Right Lock Target Shirt Color Button
            Button calibrateBtn = CreateRoundButton("CalibrateButton", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-130f, -70f), new Vector2(190f, 64f), "LOCK SHIRT", new Color(0.15f, 0.18f, 0.24f, 0.75f));
            Image swatch = CreatePanel("ShirtSwatch", calibrateBtn.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.red);
            swatch.rectTransform.anchoredPosition = new Vector2(-75f, 0f);
            swatch.rectTransform.sizeDelta = new Vector2(28f, 28f);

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
                calibrateBtn, swatch, visionDetector
            );

            BuildLobbyOverlay(canvasGo.transform, relayClient, matchCtrl);
        }

        private static void BuildLobbyOverlay(Transform canvasRoot, PvPRelayClient relayClient, PvPMatchController matchCtrl)
        {
            Image overlay = CreatePanel("LobbyOverlay", canvasRoot, Vector2.zero, Vector2.one, new Color(0.05f, 0.07f, 0.1f, 0.88f));
            LobbyMenuUI lobby = overlay.gameObject.AddComponent<LobbyMenuUI>();

            CreateTMP("Title", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(700f, 70f), "AR TACTICAL SHOOTER", 48, Color.white);
            Button soloBtn = CreateRoundButton("SoloBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(380f, 76f), "SOLO TARGET PRACTICE", new Color(0.18f, 0.55f, 0.35f));

            TMP_InputField urlInput = CreateInputField("RelayUrlInput", overlay.transform, new Vector2(0f, 10f), new Vector2(520f, 54f), "wss://ar-shooter-relay.onrender.com");
            TMP_InputField codeInput = CreateInputField("RoomCodeInput", overlay.transform, new Vector2(-120f, -65f), new Vector2(240f, 60f), "CODE");
            Button createBtn = CreateRoundButton("CreateRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(120f, -65f), new Vector2(210f, 60f), "CREATE 1v1", new Color(0.2f, 0.42f, 0.8f));
            Button joinBtn = CreateRoundButton("JoinRoomBtn", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -145f), new Vector2(380f, 64f), "JOIN 1v1 ROOM", new Color(0.25f, 0.3f, 0.4f));
            TextMeshProUGUI statusText = CreateTMP("LobbyStatus", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -220f), new Vector2(750f, 50f), "Choose Solo Practice or 1v1 Online PvP", 26, new Color(0.85f, 0.9f, 1f));

            lobby.ConfigureReferences(overlay.gameObject, relayClient, matchCtrl, soloBtn, createBtn, joinBtn, codeInput, urlInput, statusText);
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, Vector2 anchoredPos, Vector2 size, string defaultText)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);

            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI textComp = CreateTMP("Text", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 10f), defaultText, 24, Color.white);
            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textViewport = textComp.rectTransform;
            input.textComponent = textComp;
            input.text = defaultText;
            return input;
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

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, string text, int fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return tmp;
        }

        private static Button CreateRoundButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bg)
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

            CreateTMP("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, label, 28, Color.white);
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
