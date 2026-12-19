using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ARShooter.AR;
using ARShooter.Core;
using ARShooter.Networking;
using ARShooter.Targets;
using ARShooter.Vision;
using ARShooter.Weapon;

namespace ARShooter.UI
{
    /// <summary>
    /// Full Light Wars AR-inspired tactical HUD with Android Back (Escape) navigation,
    /// rounded-card styling, 500 HP left gauge, ammo + spare mags right gauge,
    /// bottom-left Throwable + AIM, bottom-right Reload + FIRE, and Victory Podium.
    /// </summary>
    public class ARShooterHUD : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private WeaponController weapon;
        [SerializeField] private ThrowableSystem throwables;
        [SerializeField] private PvPMatchController matchController;
        [SerializeField] private SafetyMonitor safetyMonitor;
        [SerializeField] private OpponentVisionDetector visionDetector;
        [SerializeField] private ARCameraPermissionHelper cameraHelper;
        [SerializeField] private DroneSpawner droneSpawner;
        [SerializeField] private ArmoryAndMetaUI metaUI;

        [Header("HUD Elements")]
        [SerializeField] private Text timerText;
        [SerializeField] private Text feedPillText;
        [SerializeField] private Text lBucksHudText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text ammoText;
        [SerializeField] private Text spareMagsText;
        [SerializeField] private Text reloadPromptText;
        [SerializeField] private Text safetyAlertText;
        [SerializeField] private Text crosshairText;
        [SerializeField] private Text datascopeText;
        [SerializeField] private Image hitMarkerImage;
        [SerializeField] private Image damageVignetteImage;
        [SerializeField] private Image flashOverlayImage;
        [SerializeField] private Transform damagePopupContainer;
        [SerializeField] private Font popupFont;

        [Header("Segmented Bars")]
        [SerializeField] private List<Image> healthSegments = new List<Image>();
        [SerializeField] private List<Image> ammoSegments = new List<Image>();

        [Header("Touch Controls")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button aimButton;
        [SerializeField] private Button reloadButton;
        [SerializeField] private Button throwableButton;
        [SerializeField] private Text throwableButtonText;
        [SerializeField] private Button calibrateButton;
        [SerializeField] private Image calibrateColorSwatch;
        [SerializeField] private EventTrigger fireButtonTrigger;

        [Header("Overlays")]
        [SerializeField] private GameObject combatHudGroup;
        [SerializeField] private GameObject lobbyOverlay;
        [SerializeField] private GameObject safetyConfirmModal;
        [SerializeField] private GameObject tagCardBanner;
        [SerializeField] private Text tagCardTitleText;
        [SerializeField] private Text tagCardSubText;
        [SerializeField] private Image eliminatedGrayscaleOverlay;
        [SerializeField] private GameObject pauseOverlay;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button recenterGyroButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseLobbyButton;
        [SerializeField] private GameObject summaryOverlay;
        [SerializeField] private Text summaryTitleText;
        [SerializeField] private Text summaryStatsText;
        [SerializeField] private Text podiumText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button summaryLobbyButton;

        private Coroutine _hitMarkerRoutine;
        private Coroutine _vignetteRoutine;
        private Coroutine _alertRoutine;
        private Coroutine _flashRoutine;
        private float _crosshairScale = 1f;

        private void Start()
        {
            if (popupFont == null) popupFont = LoadDefaultFont();
            ApplyTacticalSprites();
            BindEvents();
            HideTransientElements();
            if (combatHudGroup != null) combatHudGroup.SetActive(false);
            RefreshSettingsVisuals();
            RefreshCurrency();
        }

        private void Update()
        {
            HandleAndroidBackButton();

            if (crosshairText != null && crosshairText.gameObject.activeSelf)
            {
                _crosshairScale = Mathf.Lerp(_crosshairScale, 1f, Time.deltaTime * 12f);
                crosshairText.rectTransform.localScale = Vector3.one * _crosshairScale;
            }

            if (safetyMonitor != null && !string.IsNullOrEmpty(safetyMonitor.ActiveSafetyBanner))
            {
                if (safetyAlertText != null && !safetyAlertText.gameObject.activeSelf)
                {
                    safetyAlertText.text = safetyMonitor.ActiveSafetyBanner;
                    safetyAlertText.gameObject.SetActive(true);
                }
            }

            UpdateDatascope();
        }

        private void HandleAndroidBackButton()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;

            if (metaUI != null && metaUI.IsAnyPanelOpen)
            {
                metaUI.CloseAll();
                return;
            }

            if (safetyConfirmModal != null && safetyConfirmModal.activeSelf)
            {
                safetyConfirmModal.SetActive(false);
                return;
            }

            if (summaryOverlay != null && summaryOverlay.activeSelf)
            {
                ReturnToLobby();
                return;
            }

            if (pauseOverlay != null && pauseOverlay.activeSelf)
            {
                ReturnToLobby();
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.IsMatchActive)
            {
                GameManager.Instance.TogglePause();
            }
        }

        public static Font LoadDefaultFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 32);
            return f;
        }

        public void ConfigureTagCardAndElimOverlay(GameObject tagBanner, Text tagTitle, Text tagSub, Image grayOverlay)
        {
            tagCardBanner = tagBanner;
            tagCardTitleText = tagTitle;
            tagCardSubText = tagSub;
            eliminatedGrayscaleOverlay = grayOverlay;
        }
        public void ConfigureReferences(
            WeaponController weaponCtrl, ThrowableSystem throwSys, PvPMatchController matchCtrl,
            SafetyMonitor safety, OpponentVisionDetector vision, ARCameraPermissionHelper camHelper,
            DroneSpawner spawner, ArmoryAndMetaUI meta,
            Text timer, Text feedPill, Text bucksHud, Text hp, Text ammo, Text spareMags,
            Text reloadPrompt, Text safetyAlert, Text crosshair, Text datascope,
            Image hitMarker, Image vignette, Image flashOverlay, Transform popupParent,
            List<Image> hpSegs, List<Image> ammoSegs,
            Button pauseBtn, Button aimBtn, Button reloadBtn, Button throwBtn, Text throwTxt,
            Button calibrateBtn, Image swatch, EventTrigger fireTrigger, Font uiFont,
            GameObject combatGroup, GameObject lobbyObj, GameObject safetyModal, GameObject pauseObj,
            Button resumeBtn, Button recenterBtn, Button pauseRestartBtn, Button pauseLobbyBtn,
            GameObject summaryObj, Text summaryTitle, Text summaryStats, Text podiumTxt,
            Button playAgainBtn, Button summaryLobbyBtn)
        {
            weapon = weaponCtrl;
            throwables = throwSys;
            matchController = matchCtrl;
            safetyMonitor = safety;
            visionDetector = vision;
            cameraHelper = camHelper;
            droneSpawner = spawner;
            metaUI = meta;
            timerText = timer;
            feedPillText = feedPill;
            lBucksHudText = bucksHud;
            healthText = hp;
            ammoText = ammo;
            spareMagsText = spareMags;
            reloadPromptText = reloadPrompt;
            safetyAlertText = safetyAlert;
            crosshairText = crosshair;
            datascopeText = datascope;
            hitMarkerImage = hitMarker;
            damageVignetteImage = vignette;
            flashOverlayImage = flashOverlay;
            damagePopupContainer = popupParent;
            healthSegments = hpSegs;
            ammoSegments = ammoSegs;
            pauseButton = pauseBtn;
            aimButton = aimBtn;
            reloadButton = reloadBtn;
            throwableButton = throwBtn;
            throwableButtonText = throwTxt;
            calibrateButton = calibrateBtn;
            calibrateColorSwatch = swatch;
            fireButtonTrigger = fireTrigger;
            popupFont = uiFont;
            combatHudGroup = combatGroup;
            lobbyOverlay = lobbyObj;
            safetyConfirmModal = safetyModal;
            pauseOverlay = pauseObj;
            resumeButton = resumeBtn;
            recenterGyroButton = recenterBtn;
            pauseRestartButton = pauseRestartBtn;
            pauseLobbyButton = pauseLobbyBtn;
            summaryOverlay = summaryObj;
            summaryTitleText = summaryTitle;
            summaryStatsText = summaryStats;
            podiumText = podiumTxt;
            playAgainButton = playAgainBtn;
            summaryLobbyButton = summaryLobbyBtn;
        }

        private void ApplyTacticalSprites()
        {
            Sprite circle = CreateCircleSprite();
            SetBtnSprite(pauseButton, circle);
            SetBtnSprite(aimButton, circle);
            SetBtnSprite(reloadButton, circle);
            SetBtnSprite(throwableButton, circle);
            if (fireButtonTrigger != null)
            {
                Image fireImg = fireButtonTrigger.GetComponent<Image>();
                if (fireImg != null) fireImg.sprite = circle;
            }

            Sprite rounded = CreateRoundedRectSprite(48, 14);
            foreach (Button btn in GetComponentsInChildren<Button>(true))
            {
                if (btn.image != null && btn.image.sprite == null)
                {
                    btn.image.sprite = rounded;
                    btn.image.type = Image.Type.Sliced;
                }
            }
            foreach (Image img in GetComponentsInChildren<Image>(true))
            {
                string n = img.gameObject.name;
                if (img.sprite == null && (n.EndsWith("Panel") || n.EndsWith("Overlay") || n.EndsWith("Modal") || n == "FeedPillBg" || n == "TagCardBanner") && n != "LobbyOverlay" && n != "ArmoryPanel")
                {
                    img.sprite = rounded;
                    img.type = Image.Type.Sliced;
                }
            }
        }

        private static void SetBtnSprite(Button btn, Sprite sprite)
        {
            if (btn != null && btn.image != null) btn.image.sprite = sprite;
        }

        private static Sprite CreateCircleSprite()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            float rInner = r - 5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - r + 0.5f;
                    float dy = y - r + 0.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist <= r)
                    {
                        float alpha = dist > rInner ? 0.98f : 0.78f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRoundedRectSprite(int size, int radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    int dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist <= radius)
                    {
                        bool border = x == 0 || y == 0 || x == size - 1 || y == size - 1 || dist > radius - 1.5f;
                        tex.SetPixel(x, y, border ? new Color(1f, 1f, 1f, 0.92f) : Color.white);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private void BindEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnHealthChanged += UpdateHealth;
                GameManager.Instance.OnTimerUpdated += UpdateTimer;
                GameManager.Instance.OnWaveChanged += w => SetFeedPill($"WAVE {w}");
                GameManager.Instance.OnFeedBanner += SetFeedPill;
                GameManager.Instance.OnPlayerDamaged += FlashDamageVignette;
                GameManager.Instance.OnPauseChanged += HandlePauseChanged;
                GameManager.Instance.OnMatchStarted += () =>
                {
                    if (combatHudGroup != null) combatHudGroup.SetActive(true);
                    if (tagCardBanner != null) tagCardBanner.SetActive(false);
                    SetAlpha(eliminatedGrayscaleOverlay, 0f);
                };
                GameManager.Instance.OnPlayerEliminated += () =>
                {
                    SetAlpha(eliminatedGrayscaleOverlay, 0.55f);
                    ShowSummary("ELIMINATED");
                };
                GameManager.Instance.OnMatchEnded += () => ShowSummary("VICTORY");
            }

            if (matchController != null)
            {
                matchController.OnTaggedByCard += caller => StartCoroutine(ShowTagCardRoutine(caller));
            }

            if (GameSettings.Instance != null) GameSettings.Instance.OnSettingsChanged += RefreshSettingsVisuals;
            if (ProgressionManager.Instance != null) ProgressionManager.Instance.OnProgressionChanged += RefreshCurrency;

            if (weapon != null)
            {
                weapon.OnAmmoChanged += UpdateAmmo;
                weapon.OnTargetHit += HandleTargetHit;
                weapon.OnTargetUnclear += () => ShowAlert("TARGET IDENTITY UNCLEAR — CHANGE ANGLE");
                weapon.OnBlockedBySafety += () =>
                {
                    string msg = (safetyMonitor != null && safetyMonitor.PersonDetectedInSolo)
                        ? "NO SHOOTING PEOPLE IN SOLO MODE"
                        : "TOO FAST — STAND STILL";
                    ShowAlert(msg);
                };
                weapon.OnADSChanged += HandleADSChanged;
                weapon.OnWeaponFired += () => _crosshairScale = 1.45f;
            }

            if (throwables != null)
            {
                throwables.OnThrowableChanged += (type, count) =>
                {
                    if (throwableButtonText != null)
                    {
                        string shortName = type == ThrowableType.FragGrenade ? "FRAG"
                                         : type == ThrowableType.Flashbang   ? "FLASH" : "SMOKE";
                        throwableButtonText.text = $"{shortName}\nx{count}";
                    }
                };
                throwables.OnFlashbangTriggered += TriggerFlashOverlay;
            }

            if (pauseButton != null && GameManager.Instance != null)
                pauseButton.onClick.AddListener(() => GameManager.Instance.TogglePause());
            if (resumeButton != null && GameManager.Instance != null)
                resumeButton.onClick.AddListener(() => GameManager.Instance.SetPaused(false));
            if (recenterGyroButton != null)
                recenterGyroButton.onClick.AddListener(() =>
                {
                    cameraHelper?.RecenterGyro();
                    droneSpawner?.ClearAndRespawn();
                    GameManager.Instance?.SetPaused(false);
                    ShowAlert("GYRO RECENTERED");
                });
            if (pauseRestartButton != null)
                pauseRestartButton.onClick.AddListener(() =>
                {
                    if (pauseOverlay != null) pauseOverlay.SetActive(false);
                    matchController?.RestartCurrentMode();
                });
            if (pauseLobbyButton != null)
                pauseLobbyButton.onClick.AddListener(ReturnToLobby);
            if (playAgainButton != null)
                playAgainButton.onClick.AddListener(() =>
                {
                    if (summaryOverlay != null) summaryOverlay.SetActive(false);
                    matchController?.RestartCurrentMode();
                });
            if (summaryLobbyButton != null)
                summaryLobbyButton.onClick.AddListener(ReturnToLobby);

            if (aimButton != null && weapon != null)
                aimButton.onClick.AddListener(() => weapon.ToggleADS());
            if (reloadButton != null && weapon != null)
                reloadButton.onClick.AddListener(() => weapon.StartReload());
            if (throwableButton != null && throwables != null)
                throwableButton.onClick.AddListener(() => throwables.ThrowEquipped());

            if (calibrateButton != null && visionDetector != null)
            {
                calibrateButton.onClick.AddListener(() =>
                {
                    if (visionDetector.CalibrateAtReticle() && calibrateColorSwatch != null)
                    {
                        var cal = visionDetector.GetComponent<ShirtColorCalibrator>();
                        if (cal != null) calibrateColorSwatch.color = cal.CalibratedPreviewColor;
                    }
                });
            }

            if (fireButtonTrigger != null && weapon != null)
            {
                var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                downEntry.callback.AddListener(_ => weapon.SetFireHeld(true));
                fireButtonTrigger.triggers.Add(downEntry);

                var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                upEntry.callback.AddListener(_ => weapon.SetFireHeld(false));
                fireButtonTrigger.triggers.Add(upEntry);
            }
        }

        private void RefreshSettingsVisuals()
        {
            bool showCross = GameSettings.Instance != null && GameSettings.Instance.ShowCrosshair;
            bool isAds = weapon != null && weapon.IsADS;
            if (crosshairText != null) crosshairText.gameObject.SetActive(showCross && !isAds);
        }

        private void RefreshCurrency()
        {
            if (lBucksHudText != null && ProgressionManager.Instance != null)
            {
                lBucksHudText.text = $"L$ {ProgressionManager.Instance.LBucks}";
            }
        }

        public void ReturnToLobby()
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (summaryOverlay != null) summaryOverlay.SetActive(false);
            if (combatHudGroup != null) combatHudGroup.SetActive(false);
            if (droneSpawner != null) droneSpawner.gameObject.SetActive(false);
            GameManager.Instance?.StopToLobby();
            if (lobbyOverlay != null) lobbyOverlay.SetActive(true);
        }

        private void HandlePauseChanged(bool paused)
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(paused);
        }

        private void HandleADSChanged(bool isADS)
        {
            bool showCross = GameSettings.Instance != null && GameSettings.Instance.ShowCrosshair;
            if (crosshairText != null) crosshairText.gameObject.SetActive(showCross && !isADS);
        }

        private void UpdateDatascope()
        {
            if (datascopeText == null || weapon == null || GameManager.Instance == null) return;
            bool useData = weapon.IsADS && weapon.ActiveLoadout != null && weapon.ActiveLoadout.optic == OpticType.Datascope;
            datascopeText.gameObject.SetActive(useData);
            if (useData)
            {
                datascopeText.text = $"HP {GameManager.Instance.CurrentHealth}  |  AMMO {weapon.CurrentAmmo}/{weapon.MagazineSize}";
            }
        }

        private void SetFeedPill(string text)
        {
            if (feedPillText != null) feedPillText.text = text;
        }

        private void ShowSummary(string title)
        {
            if (summaryOverlay == null) return;
            summaryOverlay.SetActive(true);
            if (summaryTitleText != null) summaryTitleText.text = title;

            int kills = GameManager.Instance != null ? GameManager.Instance.Eliminations : 0;
            int heads = GameManager.Instance != null ? GameManager.Instance.Headshots : 0;
            int wave = GameManager.Instance != null ? GameManager.Instance.CurrentWave : 1;
            int fired = weapon != null ? weapon.ShotsFired : 0;
            int hit = weapon != null ? weapon.ShotsHit : 0;
            int acc = fired > 0 ? Mathf.RoundToInt((float)hit / fired * 100f) : 0;

            if (summaryStatsText != null)
                summaryStatsText.text = $"WAVE: {wave}   |   KILLS: {kills}   |   HEADSHOTS: {heads}   |   ACC: {acc}%";

            if (podiumText != null)
            {
                string you = GameSettings.Instance != null ? GameSettings.Instance.PlayerCallsign : "YOU";
                string gun = weapon?.ActiveGun?.displayName ?? "VIPER";
                string tagCard = ProgressionManager.Instance != null ? ProgressionManager.Instance.EquippedTagCard : "GRID";
                podiumText.text = $"PODIUM  [1st] {you} ({gun} · {tagCard})   |   [2nd] RECON-7   |   [3rd] VANGUARD";
            }
        }

        private IEnumerator ShowTagCardRoutine(string caller)
        {
            if (tagCardBanner == null) yield break;
            if (tagCardTitleText != null) tagCardTitleText.text = $"TAGGED BY {caller}";
            if (tagCardSubText != null) tagCardSubText.text = "RESPAWNING / MATCH SUMMARY";
            tagCardBanner.SetActive(true);
            yield return new WaitForSeconds(2.0f);
            tagCardBanner.SetActive(false);
        }

        private void HideTransientElements()
        {
            if (reloadPromptText != null) reloadPromptText.gameObject.SetActive(false);
            if (safetyAlertText != null) safetyAlertText.gameObject.SetActive(false);
            if (datascopeText != null) datascopeText.gameObject.SetActive(false);
            if (hitMarkerImage != null) hitMarkerImage.gameObject.SetActive(false);
            if (tagCardBanner != null) tagCardBanner.SetActive(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (summaryOverlay != null) summaryOverlay.SetActive(false);
            SetAlpha(damageVignetteImage, 0f);
            SetAlpha(flashOverlayImage, 0f);
            SetAlpha(eliminatedGrayscaleOverlay, 0f);
        }

        private static void SetAlpha(Image img, float a)
        {
            if (img == null) return;
            Color c = img.color;
            c.a = a;
            img.color = c;
        }

        private void UpdateTimer(float remainingSeconds)
        {
            if (timerText == null) return;
            bool showClock = GameManager.Instance == null || (!GameManager.Instance.IsSoloMode && GameManager.Instance.ActiveMode != MatchMode.Practice);
            timerText.gameObject.SetActive(showClock);
            int mins = Mathf.FloorToInt(remainingSeconds / 60f);
            int secs = Mathf.FloorToInt(remainingSeconds % 60f);
            timerText.text = $"{mins:00}:{secs:00}";
        }

        private void UpdateHealth(int current, int max)
        {
            if (healthText != null) healthText.text = current.ToString();
            UpdateSegmentedBar(healthSegments, current, max, new Color(0.92f, 0.95f, 1f), new Color(1f, 0.25f, 0.25f));
        }

        private void UpdateAmmo(int current, int max)
        {
            if (ammoText != null) ammoText.text = $"{current}/{max}";
            if (spareMagsText != null) spareMagsText.text = "MAGS ∞";

            bool lowAmmo = current <= Mathf.CeilToInt(max * 0.25f);
            Color activeColor = lowAmmo ? new Color(1f, 0.78f, 0.2f) : Color.white;
            UpdateSegmentedBar(ammoSegments, current, max, activeColor, new Color(1f, 0.22f, 0.22f));

            if (reloadPromptText != null)
                reloadPromptText.gameObject.SetActive(current <= Mathf.Max(1, max / 5));
        }

        private static void UpdateSegmentedBar(List<Image> segments, int current, int max, Color normalColor, Color criticalColor)
        {
            if (segments == null || segments.Count == 0 || max <= 0) return;

            float ratio = (float)current / max;
            int activeCount = Mathf.CeilToInt(ratio * segments.Count);
            Color fill = ratio <= 0.2f ? criticalColor : normalColor;

            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i] == null) continue;
                segments[i].color = i < activeCount ? fill : new Color(1f, 1f, 1f, 0.18f);
            }
        }

        private void HandleTargetHit(int damage, Vector3 worldPos, bool isCritical)
        {
            if (_hitMarkerRoutine != null) StopCoroutine(_hitMarkerRoutine);
            _hitMarkerRoutine = StartCoroutine(FlashHitMarkerRoutine());
            SpawnDamagePopup(damage, worldPos, isCritical);
        }

        private IEnumerator FlashHitMarkerRoutine()
        {
            if (hitMarkerImage == null) yield break;
            hitMarkerImage.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.12f);
            hitMarkerImage.gameObject.SetActive(false);
        }

        private void SpawnDamagePopup(int damage, Vector3 worldPos, bool isCritical)
        {
            if (damagePopupContainer == null || Camera.main == null) return;

            GameObject go = new GameObject("DamagePopup");
            go.transform.SetParent(damagePopupContainer, false);
            Text txt = go.AddComponent<Text>();
            txt.font = popupFont != null ? popupFont : LoadDefaultFont();
            txt.text = damage.ToString();
            txt.fontSize = isCritical ? 46 : 36;
            txt.fontStyle = FontStyle.Bold;
            txt.color = isCritical ? new Color(1f, 0.85f, 0.2f) : Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            go.GetComponent<RectTransform>().position = Camera.main.WorldToScreenPoint(worldPos);
            StartCoroutine(AnimatePopupRoutine(go, txt));
        }

        private static IEnumerator AnimatePopupRoutine(GameObject go, Text txt)
        {
            float duration = 0.65f;
            float elapsed = 0f;
            RectTransform rt = go.GetComponent<RectTransform>();
            Vector3 startPos = rt.position;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                rt.position = startPos + Vector3.up * (t * 60f);
                Color c = txt.color;
                c.a = 1f - t;
                txt.color = c;
                yield return null;
            }
            Destroy(go);
        }

        private void FlashDamageVignette()
        {
            if (_vignetteRoutine != null) StopCoroutine(_vignetteRoutine);
            _vignetteRoutine = StartCoroutine(FadeOverlayRoutine(damageVignetteImage, new Color(0.85f, 0.05f, 0.05f), 0.48f, 6f));
        }

        private void TriggerFlashOverlay(bool darkMode)
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            Color baseCol = darkMode ? Color.black : Color.white;
            _flashRoutine = StartCoroutine(FadeOverlayRoutine(flashOverlayImage, baseCol, 0.92f, 1.4f));
        }

        private static IEnumerator FadeOverlayRoutine(Image img, Color rgb, float startAlpha, float speed)
        {
            if (img == null) yield break;
            float a = startAlpha;
            while (a > 0.01f)
            {
                img.color = new Color(rgb.r, rgb.g, rgb.b, a);
                a = Mathf.Lerp(a, 0f, Time.deltaTime * speed);
                yield return null;
            }
            img.color = new Color(rgb.r, rgb.g, rgb.b, 0f);
        }

        public void ShowAlert(string message)
        {
            if (_alertRoutine != null) StopCoroutine(_alertRoutine);
            _alertRoutine = StartCoroutine(AlertRoutine(message));
        }

        private IEnumerator AlertRoutine(string message)
        {
            if (safetyAlertText == null) yield break;
            safetyAlertText.text = message;
            safetyAlertText.gameObject.SetActive(true);
            yield return new WaitForSeconds(1.25f);
            safetyAlertText.gameObject.SetActive(false);
        }
    }
}
