using System;
using UnityEngine;
using UnityEngine.UI;
using ARShooter.Core;
using ARShooter.Weapon;

namespace ARShooter.UI
{
    /// <summary>
    /// Manages the Light Wars-inspired Armory/Gunsmith (17 guns, 6 part slots, Finishes, Tracers, Throwables),
    /// Supply Drops (4-tap rarity chest) + Daily Spin, and Settings/Safety panels.
    /// </summary>
    public class ArmoryAndMetaUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private ThrowableSystem throwableSystem;

        [Header("Armory Panel")]
        [SerializeField] private GameObject armoryPanel;
        [SerializeField] private Text armoryTitleText;
        [SerializeField] private Text armoryStatsText;
        [SerializeField] private Text armoryActionText;
        [SerializeField] private Text finishLabelText;
        [SerializeField] private Text opticLabelText;
        [SerializeField] private Text muzzleLabelText;
        [SerializeField] private Text magLabelText;
        [SerializeField] private Text tracerLabelText;
        [SerializeField] private Text throwableLabelText;

        [Header("Supply Drop Panel")]
        [SerializeField] private GameObject supplyPanel;
        [SerializeField] private Text supplyCountText;
        [SerializeField] private Text supplyResultText;
        [SerializeField] private Text chestButtonText;

        [Header("Settings & Safety Panel")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Text hideFlashesText;
        [SerializeField] private Text vibrationText;
        [SerializeField] private Text fpsText;
        [SerializeField] private Text crosshairSetText;
        [SerializeField] private Text safetyRulesText;

        private int _gunIdx;
        private int _finishIdx;
        private int _tracerIdx;
        private int _throwIdx;
        private int _chestTaps;

        private static readonly string[] TracerKeys = { "gold", "cobalt", "teal", "signal", "violet", "lime" };

        private void Start()
        {
            Sprite white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            if (dmgBarFill != null) dmgBarFill.sprite = white;
            if (rpmBarFill != null) rpmBarFill.sprite = white;
            if (magBarFill != null) magBarFill.sprite = white;
            if (passProgressFill != null) passProgressFill.sprite = white;
        }

        public void ConfigureReferences(
            WeaponController w, ThrowableSystem t,
            GameObject armory, Text aTitle, Text aStats, Text aAction,
            Text fLbl, Text oLbl, Text mLbl, Text magLbl, Text trLbl, Text thLbl,
            GameObject supply, Text sCount, Text sResult, Text chestTxt,
            GameObject settings, Text hfTxt, Text vibTxt, Text fpsTxt, Text crossTxt, Text rulesTxt)
        {
            weaponController = w;
            throwableSystem = t;
            armoryPanel = armory;
            armoryTitleText = aTitle;
            armoryStatsText = aStats;
            armoryActionText = aAction;
            finishLabelText = fLbl;
            opticLabelText = oLbl;
            muzzleLabelText = mLbl;
            magLabelText = magLbl;
            tracerLabelText = trLbl;
            throwableLabelText = thLbl;
            supplyPanel = supply;
            supplyCountText = sCount;
            supplyResultText = sResult;
            chestButtonText = chestTxt;
            settingsPanel = settings;
            hideFlashesText = hfTxt;
            vibrationText = vibTxt;
            fpsText = fpsTxt;
            crosshairSetText = crossTxt;
            safetyRulesText = rulesTxt;
        }

        [Header("Armory Stat Bars")]
        [SerializeField] private Image dmgBarFill;
        [SerializeField] private Image rpmBarFill;
        [SerializeField] private Image magBarFill;

        [Header("Squad & Pass Panels")]
        [SerializeField] private GameObject squadPanel;
        [SerializeField] private GameObject passPanel;
        [SerializeField] private Text passTierText;
        [SerializeField] private Image passProgressFill;

        public bool IsAnyPanelOpen =>
            (armoryPanel != null && armoryPanel.activeSelf) ||
            (supplyPanel != null && supplyPanel.activeSelf) ||
            (settingsPanel != null && settingsPanel.activeSelf) ||
            (squadPanel != null && squadPanel.activeSelf) ||
            (passPanel != null && passPanel.activeSelf);

        public void SetSquadPanel(GameObject squad) => squadPanel = squad;

        public void ConfigureExtraRefs(Image dmgBar, Image rpmBar, Image magBar, GameObject passObj, Text passTxt, Image passFill)
        {
            dmgBarFill = dmgBar;
            rpmBarFill = rpmBar;
            magBarFill = magBar;
            passPanel = passObj;
            passTierText = passTxt;
            passProgressFill = passFill;
        }

        public void OpenSquad()
        {
            CloseAll();
            if (squadPanel != null) squadPanel.SetActive(true);
        }

        public void OpenPass()
        {
            CloseAll();
            if (passPanel != null) passPanel.SetActive(true);
            RefreshPassView();
        }

        public void OpenArmory()
        {
            CloseAll();
            if (armoryPanel != null) armoryPanel.SetActive(true);
            RefreshArmoryView();
        }

        public void OpenSupplyDrops()
        {
            CloseAll();
            _chestTaps = 0;
            if (supplyPanel != null) supplyPanel.SetActive(true);
            RefreshSupplyView();
        }

        public void OpenSettings()
        {
            CloseAll();
            if (settingsPanel != null) settingsPanel.SetActive(true);
            RefreshSettingsView();
        }

        public void CloseAll()
        {
            if (armoryPanel != null) armoryPanel.SetActive(false);
            if (supplyPanel != null) supplyPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (squadPanel != null) squadPanel.SetActive(false);
            if (passPanel != null) passPanel.SetActive(false);
        }

        public void NextGun()
        {
            _gunIdx = (_gunIdx + 1) % WeaponCatalog.Guns.Count;
            RefreshArmoryView();
        }

        public void PrevGun()
        {
            _gunIdx = (_gunIdx - 1 + WeaponCatalog.Guns.Count) % WeaponCatalog.Guns.Count;
            RefreshArmoryView();
        }

        public void BuyOrEquipSelectedGun()
        {
            var g = WeaponCatalog.Guns[_gunIdx];
            if (ProgressionManager.Instance != null && ProgressionManager.Instance.TryBuyOrEquipGun(g.id))
            {
                weaponController?.ApplyActiveLoadout(false);
            }
            RefreshArmoryView();
        }

        public void CycleFinish()
        {
            _finishIdx = (_finishIdx + 1) % WeaponCatalog.Finishes.Count;
            var f = WeaponCatalog.Finishes[_finishIdx];
            if (ProgressionManager.Instance != null && ProgressionManager.Instance.IsFinishUnlocked(f.id))
            {
                ProgressionManager.Instance.EquipFinish(f.id);
                weaponController?.ApplyActiveLoadout(false);
            }
            RefreshArmoryView();
        }

        public void CycleOptic()
        {
            if (ProgressionManager.Instance == null) return;
            var lo = ProgressionManager.Instance.ActiveLoadout;
            OpticType next = (OpticType)(((int)lo.optic + 1) % 5);
            int cost = next == OpticType.Irons ? 0 : 45;
            ProgressionManager.Instance.TryBuyOrEquipPart($"optic_{next}", cost, () => lo.optic = next);
            weaponController?.ApplyActiveLoadout(false);
            RefreshArmoryView();
        }

        public void CycleMuzzle()
        {
            if (ProgressionManager.Instance == null) return;
            var lo = ProgressionManager.Instance.ActiveLoadout;
            MuzzleType next = (MuzzleType)(((int)lo.muzzle + 1) % 3);
            int cost = next == MuzzleType.Factory ? 0 : 60;
            ProgressionManager.Instance.TryBuyOrEquipPart($"muzzle_{next}", cost, () => lo.muzzle = next);
            weaponController?.ApplyActiveLoadout(false);
            RefreshArmoryView();
        }

        public void CycleMag()
        {
            if (ProgressionManager.Instance == null) return;
            var lo = ProgressionManager.Instance.ActiveLoadout;
            MagType next = (MagType)(((int)lo.magazine + 1) % 3);
            int cost = next == MagType.Factory ? 0 : 50;
            ProgressionManager.Instance.TryBuyOrEquipPart($"mag_{next}", cost, () => lo.magazine = next);
            weaponController?.ApplyActiveLoadout(false);
            RefreshArmoryView();
        }

        public void CycleTracer()
        {
            _tracerIdx = (_tracerIdx + 1) % TracerKeys.Length;
            string key = TracerKeys[_tracerIdx];
            if (ProgressionManager.Instance != null && ProgressionManager.Instance.IsTracerUnlocked(key))
            {
                ProgressionManager.Instance.EquipTracer(key);
            }
            RefreshArmoryView();
        }

        public void CycleThrowable()
        {
            _throwIdx = (_throwIdx + 1) % 3;
            throwableSystem?.SelectType((ThrowableType)_throwIdx);
            RefreshArmoryView();
        }

        public void TapSupplyChest()
        {
            if (ProgressionManager.Instance == null) return;
            if (ProgressionManager.Instance.SupplyDropsAvailable <= 0)
            {
                if (supplyResultText != null) supplyResultText.text = "Win Squad matches or Solo Bosses for more drops!";
                return;
            }

            _chestTaps++;
            if (_chestTaps < 4)
            {
                if (chestButtonText != null) chestButtonText.text = $"TAP TO CHARGE ({_chestTaps}/4)";
                return;
            }

            _chestTaps = 0;
            string reward = ProgressionManager.Instance.OpenSupplyDrop(4);
            if (supplyResultText != null) supplyResultText.text = reward;
            if (chestButtonText != null) chestButtonText.text = "TAP TO OPEN DROP";
            RefreshSupplyView();
        }

        public void SpinDaily()
        {
            if (ProgressionManager.Instance == null) return;
            if (supplyResultText != null) supplyResultText.text = ProgressionManager.Instance.ClaimDailySpin();
            RefreshSupplyView();
        }

        public void ToggleHideFlashes()
        {
            if (GameSettings.Instance == null) return;
            GameSettings.Instance.SetHideFlashes(!GameSettings.Instance.HideFlashes);
            RefreshSettingsView();
        }

        public void ToggleVibration()
        {
            if (GameSettings.Instance == null) return;
            GameSettings.Instance.SetVibration(!GameSettings.Instance.VibrationEnabled);
            RefreshSettingsView();
        }

        public void ToggleFps()
        {
            if (GameSettings.Instance == null) return;
            GameSettings.Instance.SetTargetFps(GameSettings.Instance.TargetFps == 60 ? 30 : 60);
            RefreshSettingsView();
        }

        public void ToggleCrosshair()
        {
            if (GameSettings.Instance == null) return;
            GameSettings.Instance.SetShowCrosshair(!GameSettings.Instance.ShowCrosshair);
            RefreshSettingsView();
        }

        private void RefreshArmoryView()
        {
            var g = WeaponCatalog.Guns[_gunIdx];
            var prog = ProgressionManager.Instance;
            int bucks = prog != null ? prog.LBucks : 0;
            bool unlocked = prog != null && prog.IsGunUnlocked(g.id);
            bool equipped = prog != null && prog.ActiveLoadout.gunId == g.id;

            if (armoryTitleText != null)
                armoryTitleText.text = $"{g.displayName}  [{g.gunClass} · {g.rarity}]   |   L$ {bucks}";
            if (armoryStatsText != null)
                armoryStatsText.text = $"DMG: {g.baseDamage}   |   RPM: {g.rpm}   |   MAG: {g.magSize}   |   MODE: {g.fireMode}";
            if (armoryActionText != null)
                armoryActionText.text = equipped ? "EQUIPPED" : (unlocked ? "EQUIP" : $"UNLOCK (L$ {g.costLBucks})");

            var f = WeaponCatalog.Finishes[_finishIdx];
            bool fOwned = prog != null && prog.IsFinishUnlocked(f.id);
            if (finishLabelText != null)
                finishLabelText.text = fOwned ? $"FINISH: {f.displayName}" : $"FINISH: {f.displayName} (LOCKED)";

            if (prog != null)
            {
                var lo = prog.ActiveLoadout;
                if (opticLabelText != null) opticLabelText.text = $"OPTIC: {lo.optic}";
                if (muzzleLabelText != null) muzzleLabelText.text = $"MUZZLE: {lo.muzzle}";
                if (magLabelText != null) magLabelText.text = $"MAG: {lo.magazine}";
                string trKey = TracerKeys[_tracerIdx];
                bool trOwned = prog.IsTracerUnlocked(trKey);
                if (tracerLabelText != null) tracerLabelText.text = trOwned ? $"TRACER: {trKey.ToUpper()}" : $"TRACER: {trKey.ToUpper()} (DROP)";
            }

            if (throwableLabelText != null && throwableSystem != null)
                throwableLabelText.text = $"GEAR: {throwableSystem.EquippedType}";

            if (dmgBarFill != null) dmgBarFill.fillAmount = Mathf.Clamp01(g.baseDamage / 188f);
            if (rpmBarFill != null) rpmBarFill.fillAmount = Mathf.Clamp01(g.rpm / 900f);
            if (magBarFill != null) magBarFill.fillAmount = Mathf.Clamp01(g.magSize / 46f);
        }

        private void RefreshPassView()
        {
            if (ProgressionManager.Instance == null) return;
            int xp = ProgressionManager.Instance.PassXP;
            int tier = Mathf.Clamp(1 + (xp / 100), 1, 50);
            if (passTierText != null)
                passTierText.text = $"SEASON 1 SHAKA PASS  ·  TIER {tier} / 50  ({xp % 100}/100 XP)\nTIER 50 ELITE UNLOCK: CARACAL CLASSIFIED RIFLE";
            if (passProgressFill != null)
                passProgressFill.fillAmount = tier / 50f;
        }

        private void RefreshSupplyView()
        {
            if (ProgressionManager.Instance == null) return;
            if (supplyCountText != null)
                supplyCountText.text = $"SUPPLY DROPS: {ProgressionManager.Instance.SupplyDropsAvailable}   |   L$ {ProgressionManager.Instance.LBucks}   |   RANK: {ProgressionManager.Instance.GetRankTitle()}";
        }

        private void RefreshSettingsView()
        {
            var s = GameSettings.Instance;
            if (s == null) return;
            if (hideFlashesText != null) hideFlashesText.text = $"HIDE FLASHES: {(s.HideFlashes ? "ON" : "OFF")}";
            if (vibrationText != null) vibrationText.text = $"VIBRATION: {(s.VibrationEnabled ? "ON" : "OFF")}";
            if (fpsText != null) fpsText.text = $"TARGET FPS: {s.TargetFps}";
            if (crosshairSetText != null) crosshairSetText.text = $"CENTER CROSSHAIR: {(s.ShowCrosshair ? "ON" : "OFF")}";
            if (safetyRulesText != null)
                safetyRulesText.text = "SAFETY: Play only indoors or in an enclosed private yard. Turn in place; never run or climb while aiming.";
        }
    }
}
