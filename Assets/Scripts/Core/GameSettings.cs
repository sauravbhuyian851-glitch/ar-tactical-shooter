using System;
using UnityEngine;

namespace ARShooter.Core
{
    /// <summary>
    /// Persistent player settings for Light Wars-style safety, visual comfort, and universal Android 11+ performance.
    /// </summary>
    public class GameSettings : MonoBehaviour
    {
        public static GameSettings Instance { get; private set; }

        public bool HideFlashes { get; private set; }
        public bool VibrationEnabled { get; private set; }
        public int TargetFps { get; private set; }
        public bool HighQuality { get; private set; }
        public bool ShowCrosshair { get; private set; }
        public bool SafetyAcknowledgedThisSession { get; set; }
        public string PlayerCallsign { get; private set; }

        public event Action OnSettingsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Load();
            ApplyRuntimeSettings();
        }

        public void Load()
        {
            HideFlashes = PlayerPrefs.GetInt("set_hide_flashes", 0) == 1;
            VibrationEnabled = PlayerPrefs.GetInt("set_vibration", 1) == 1;
            TargetFps = PlayerPrefs.GetInt("set_fps", 60);
            HighQuality = PlayerPrefs.GetInt("set_hq", 1) == 1;
            ShowCrosshair = PlayerPrefs.GetInt("set_crosshair", 0) == 1; // Light Wars default: no center crosshair
            PlayerCallsign = PlayerPrefs.GetString("set_callsign", "OPERATOR-" + UnityEngine.Random.Range(10, 99));
        }

        public void SetHideFlashes(bool value)
        {
            HideFlashes = value;
            PlayerPrefs.SetInt("set_hide_flashes", value ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void SetVibration(bool value)
        {
            VibrationEnabled = value;
            PlayerPrefs.SetInt("set_vibration", value ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void SetTargetFps(int fps)
        {
            TargetFps = fps == 30 ? 30 : 60;
            PlayerPrefs.SetInt("set_fps", TargetFps);
            PlayerPrefs.Save();
            ApplyRuntimeSettings();
            OnSettingsChanged?.Invoke();
        }

        public void SetHighQuality(bool high)
        {
            HighQuality = high;
            PlayerPrefs.SetInt("set_hq", high ? 1 : 0);
            PlayerPrefs.Save();
            ApplyRuntimeSettings();
            OnSettingsChanged?.Invoke();
        }

        public void SetShowCrosshair(bool show)
        {
            ShowCrosshair = show;
            PlayerPrefs.SetInt("set_crosshair", show ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void SetCallsign(string callsign)
        {
            if (string.IsNullOrWhiteSpace(callsign)) return;
            PlayerCallsign = callsign.Trim().ToUpperInvariant();
            PlayerPrefs.SetString("set_callsign", PlayerCallsign);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void TriggerHaptic()
        {
            if (!VibrationEnabled) return;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        private void ApplyRuntimeSettings()
        {
            Application.targetFrameRate = TargetFps;
            QualitySettings.vSyncCount = 0;
        }
    }
}
