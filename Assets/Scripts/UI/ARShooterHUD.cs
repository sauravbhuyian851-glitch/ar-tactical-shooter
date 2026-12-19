using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ARShooter.Core;
using ARShooter.Networking;
using ARShooter.Vision;
using ARShooter.Weapon;

namespace ARShooter.UI
{
    /// <summary>
    /// Tactical AR HUD with segmented bars, dynamic crosshair bloom, ADS hiding,
    /// floating damage popups, pause menu, and end-of-match summary.
    /// </summary>
    public class ARShooterHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WeaponController weapon;
        [SerializeField] private PvPMatchController matchController;
        [SerializeField] private Text timerText;
        [SerializeField] private Text eliminationsText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text ammoText;
        [SerializeField] private Text reloadPromptText;
        [SerializeField] private Text unclearTargetText;
        [SerializeField] private Text crosshairText;
        [SerializeField] private Image hitMarkerImage;
        [SerializeField] private Image damageVignetteImage;
        [SerializeField] private Transform damagePopupContainer;
        [SerializeField] private Font popupFont;

        [Header("Overlays")]
        [SerializeField] private GameObject lobbyOverlay;
        [SerializeField] private GameObject pauseOverlay;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseLobbyButton;
        [SerializeField] private GameObject summaryOverlay;
        [SerializeField] private Text summaryTitleText;
        [SerializeField] private Text summaryStatsText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button summaryLobbyButton;

        [Header("Segmented Bars")]
        [SerializeField] private List<Image> healthSegments = new List<Image>();
        [SerializeField] private List<Image> ammoSegments = new List<Image>();

        [Header("Touch Controls")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button adsButton;
        [SerializeField] private Button reloadButton;
        [SerializeField] private Button calibrateButton;
        [SerializeField] private Image calibrateColorSwatch;
        [SerializeField] private OpponentVisionDetector visionDetector;
        [SerializeField] private EventTrigger fireButtonTrigger;

        private Coroutine _hitMarkerRoutine;
        private Coroutine _vignetteRoutine;
        private Coroutine _unclearRoutine;
        private float _crosshairScale = 1f;

        private void Start()
        {
            if (popupFont == null) popupFont = LoadDefaultFont();
            ApplyCircularButtonSprites();
            BindEvents();
            HideTransientElements();
        }

        private void ApplyCircularButtonSprites()
        {
            Sprite circle = CreateCircleSprite();
            SetBtnSprite(pauseButton, circle);
            SetBtnSprite(adsButton, circle);
            SetBtnSprite(reloadButton, circle);
            if (fireButtonTrigger != null)
            {
                Image fireImg = fireButtonTrigger.GetComponent<Image>();
                if (fireImg != null) fireImg.sprite = circle;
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
            float rInner = r - 4f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - r + 0.5f;
                    float dy = y - r + 0.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist <= r)
                    {
                        float alpha = dist > rInner ? 0.95f : 0.78f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private void Update()
        {
            if (crosshairText != null && crosshairText.gameObject.activeSelf)
            {
                _crosshairScale = Mathf.Lerp(_crosshairScale, 1f, Time.deltaTime * 12f);
                crosshairText.rectTransform.localScale = Vector3.one * _crosshairScale;
            }
        }

        public static Font LoadDefaultFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 32);
            return f;
        }

        public void ConfigureReferences(
            WeaponController weaponCtrl,
            PvPMatchController matchCtrl,
            Text timer,
            Text elims,
            Text hp,
            Text ammo,
            Text reloadPrompt,
            Text unclearPrompt,
            Text crosshair,
            Image hitMarker,
            Image vignette,
            Transform popupParent,
            List<Image> hpSegs,
            List<Image> ammoSegs,
            Button pauseBtn,
            Button adsBtn,
            Button reloadBtn,
            EventTrigger fireTrigger,
            Button calibrateBtn,
            Image swatch,
            OpponentVisionDetector vision,
            Font uiFont,
            GameObject lobbyObj,
            GameObject pauseObj,
            Button resumeBtn,
            Button pauseLobbyBtn,
            GameObject summaryObj,
            Text summaryTitle,
            Text summaryStats,
            Button playAgainBtn,
            Button summaryLobbyBtn)
        {
            weapon = weaponCtrl;
            matchController = matchCtrl;
            timerText = timer;
            eliminationsText = elims;
            healthText = hp;
            ammoText = ammo;
            reloadPromptText = reloadPrompt;
            unclearTargetText = unclearPrompt;
            crosshairText = crosshair;
            hitMarkerImage = hitMarker;
            damageVignetteImage = vignette;
            damagePopupContainer = popupParent;
            healthSegments = hpSegs;
            ammoSegments = ammoSegs;
            pauseButton = pauseBtn;
            adsButton = adsBtn;
            reloadButton = reloadBtn;
            fireButtonTrigger = fireTrigger;
            calibrateButton = calibrateBtn;
            calibrateColorSwatch = swatch;
            visionDetector = vision;
            popupFont = uiFont;
            lobbyOverlay = lobbyObj;
            pauseOverlay = pauseObj;
            resumeButton = resumeBtn;
            pauseLobbyButton = pauseLobbyBtn;
            summaryOverlay = summaryObj;
            summaryTitleText = summaryTitle;
            summaryStatsText = summaryStats;
            playAgainButton = playAgainBtn;
            summaryLobbyButton = summaryLobbyBtn;
        }

        private void BindEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnHealthChanged += UpdateHealth;
                GameManager.Instance.OnTimerUpdated += UpdateTimer;
                GameManager.Instance.OnEliminationScored += UpdateEliminations;
                GameManager.Instance.OnPlayerDamaged += FlashDamageVignette;
                GameManager.Instance.OnPauseChanged += HandlePauseChanged;
                GameManager.Instance.OnPlayerEliminated += () => ShowSummary("ELIMINATED");
                GameManager.Instance.OnMatchEnded += () => ShowSummary("MATCH COMPLETE");
            }

            if (weapon != null)
            {
                weapon.OnAmmoChanged += UpdateAmmo;
                weapon.OnTargetHit += HandleTargetHit;
                weapon.OnTargetUnclear += ShowUnclearTargetWarning;
                weapon.OnADSChanged += HandleADSChanged;
                weapon.OnWeaponFired += () => _crosshairScale = 1.45f;
            }

            if (pauseButton != null && GameManager.Instance != null)
            {
                pauseButton.onClick.AddListener(() => GameManager.Instance.TogglePause());
            }

            if (resumeButton != null && GameManager.Instance != null)
            {
                resumeButton.onClick.AddListener(() => GameManager.Instance.SetPaused(false));
            }

            if (pauseLobbyButton != null)
            {
                pauseLobbyButton.onClick.AddListener(ReturnToLobby);
            }

            if (playAgainButton != null)
            {
                playAgainButton.onClick.AddListener(() =>
                {
                    if (summaryOverlay != null) summaryOverlay.SetActive(false);
                    matchController?.RestartCurrentMode();
                });
            }

            if (summaryLobbyButton != null)
            {
                summaryLobbyButton.onClick.AddListener(ReturnToLobby);
            }

            if (adsButton != null && weapon != null)
            {
                adsButton.onClick.AddListener(() => weapon.ToggleADS());
            }

            if (reloadButton != null && weapon != null)
            {
                reloadButton.onClick.AddListener(() => weapon.StartReload());
            }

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

        private void ReturnToLobby()
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (summaryOverlay != null) summaryOverlay.SetActive(false);
            GameManager.Instance?.StopToLobby();
            if (lobbyOverlay != null) lobbyOverlay.SetActive(true);
        }

        private void HandlePauseChanged(bool paused)
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(paused);
        }

        private void HandleADSChanged(bool isADS)
        {
            if (crosshairText != null) crosshairText.gameObject.SetActive(!isADS);
        }

        private void ShowSummary(string title)
        {
            if (summaryOverlay == null) return;
            summaryOverlay.SetActive(true);
            if (summaryTitleText != null) summaryTitleText.text = title;

            int kills = GameManager.Instance != null ? GameManager.Instance.Eliminations : 0;
            int heads = GameManager.Instance != null ? GameManager.Instance.Headshots : 0;
            int fired = weapon != null ? weapon.ShotsFired : 0;
            int hit = weapon != null ? weapon.ShotsHit : 0;
            int acc = fired > 0 ? Mathf.RoundToInt((float)hit / fired * 100f) : 0;

            if (summaryStatsText != null)
            {
                summaryStatsText.text = $"KILLS: {kills}   |   HEADSHOTS: {heads}   |   ACCURACY: {acc}%";
            }
        }

        private void HideTransientElements()
        {
            if (reloadPromptText != null) reloadPromptText.gameObject.SetActive(false);
            if (unclearTargetText != null) unclearTargetText.gameObject.SetActive(false);
            if (hitMarkerImage != null) hitMarkerImage.gameObject.SetActive(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (summaryOverlay != null) summaryOverlay.SetActive(false);
            if (damageVignetteImage != null)
            {
                Color c = damageVignetteImage.color;
                c.a = 0f;
                damageVignetteImage.color = c;
            }
        }

        private void UpdateTimer(float remainingSeconds)
        {
            if (timerText == null) return;
            int mins = Mathf.FloorToInt(remainingSeconds / 60f);
            int secs = Mathf.FloorToInt(remainingSeconds % 60f);
            timerText.text = $"{mins:00}:{secs:00}";
        }

        private void UpdateEliminations(int count)
        {
            if (eliminationsText != null)
            {
                eliminationsText.text = $"KILLS: {count}";
            }
        }

        private void UpdateHealth(int current, int max)
        {
            if (healthText != null) healthText.text = current.ToString();
            UpdateSegmentedBar(healthSegments, current, max, new Color(0.92f, 0.95f, 1f), new Color(1f, 0.3f, 0.3f));
        }

        private void UpdateAmmo(int current, int max)
        {
            if (ammoText != null) ammoText.text = $"{current} / {max}";

            bool lowAmmo = current <= Mathf.CeilToInt(max * 0.25f);
            Color activeColor = lowAmmo ? new Color(1f, 0.78f, 0.2f) : Color.white;
            UpdateSegmentedBar(ammoSegments, current, max, activeColor, new Color(1f, 0.22f, 0.22f));

            if (reloadPromptText != null)
            {
                reloadPromptText.gameObject.SetActive(current <= 4);
            }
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
                bool filled = i < activeCount;
                segments[i].color = filled ? fill : new Color(1f, 1f, 1f, 0.18f);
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

            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
            go.GetComponent<RectTransform>().position = screenPos;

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
            _vignetteRoutine = StartCoroutine(FlashVignetteRoutine());
        }

        private IEnumerator FlashVignetteRoutine()
        {
            if (damageVignetteImage == null) yield break;
            Color c = damageVignetteImage.color;
            c.a = 0.45f;
            damageVignetteImage.color = c;

            while (c.a > 0.01f)
            {
                c.a = Mathf.Lerp(c.a, 0f, Time.deltaTime * 6f);
                damageVignetteImage.color = c;
                yield return null;
            }

            c.a = 0f;
            damageVignetteImage.color = c;
        }

        public void ShowUnclearTargetWarning()
        {
            if (_unclearRoutine != null) StopCoroutine(_unclearRoutine);
            _unclearRoutine = StartCoroutine(UnclearTargetRoutine());
        }

        private IEnumerator UnclearTargetRoutine()
        {
            if (unclearTargetText == null) yield break;
            unclearTargetText.gameObject.SetActive(true);
            yield return new WaitForSeconds(1.2f);
            unclearTargetText.gameObject.SetActive(false);
        }
    }
}
