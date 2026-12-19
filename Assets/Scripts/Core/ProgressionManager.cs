using System;
using System.Collections.Generic;
using UnityEngine;
using ARShooter.Weapon;

namespace ARShooter.Core
{
    /// <summary>
    /// Manages L-Bucks currency, unlocked guns, Gunsmith parts, finishes, Supply Drops, Daily Spin, and Career Rank.
    /// </summary>
    public class ProgressionManager : MonoBehaviour
    {
        public static ProgressionManager Instance { get; private set; }

        public int LBucks { get; private set; }
        public int SquadWins { get; private set; }
        public int SupplyDropsAvailable { get; private set; }
        public int PassXP { get; private set; }
        public int GrenadeTier { get; private set; }
        public int FlashbangTier { get; private set; }
        public int SmokeTier { get; private set; }

        public GunLoadout ActiveLoadout { get; private set; } = new GunLoadout();
        private readonly HashSet<string> _unlockedGuns = new HashSet<string>();
        private readonly HashSet<string> _unlockedFinishes = new HashSet<string>();
        private readonly HashSet<string> _unlockedParts = new HashSet<string>();
        private readonly HashSet<string> _unlockedTracers = new HashSet<string>();
        private readonly HashSet<string> _unlockedTagCards = new HashSet<string>();

        public string EquippedTagCard { get; private set; } = "GRID";

        public event Action OnProgressionChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Load();
        }

        public void Load()
        {
            LBucks = PlayerPrefs.GetInt("prog_lbucks", 350); // Starter L-Bucks to try Gunsmith & guns right away
            SquadWins = PlayerPrefs.GetInt("prog_wins", 0);
            SupplyDropsAvailable = PlayerPrefs.GetInt("prog_drops", 2);
            PassXP = PlayerPrefs.GetInt("prog_passxp", 0);
            GrenadeTier = PlayerPrefs.GetInt("prog_grenade", 1);
            FlashbangTier = PlayerPrefs.GetInt("prog_flash", 1);
            SmokeTier = PlayerPrefs.GetInt("prog_smoke", 1);
            EquippedTagCard = PlayerPrefs.GetString("prog_tagcard", "GRID");

            string loadoutJson = PlayerPrefs.GetString("prog_loadout", "");
            if (!string.IsNullOrEmpty(loadoutJson))
            {
                ActiveLoadout = JsonUtility.FromJson<GunLoadout>(loadoutJson) ?? new GunLoadout();
            }

            LoadSet("prog_guns", _unlockedGuns, new[] { "viper", "onyx" });
            LoadSet("prog_finishes", _unlockedFinishes, new[] { "factory", "graphite", "desert", "glacier" });
            LoadSet("prog_parts", _unlockedParts, new string[0]);
            LoadSet("prog_tracers", _unlockedTracers, new[] { "gold" });
            LoadSet("prog_tagcards", _unlockedTagCards, new[] { "GRID", "SKYLINE" });
        }

        public void Save()
        {
            PlayerPrefs.SetInt("prog_lbucks", LBucks);
            PlayerPrefs.SetInt("prog_wins", SquadWins);
            PlayerPrefs.SetInt("prog_drops", SupplyDropsAvailable);
            PlayerPrefs.SetInt("prog_passxp", PassXP);
            PlayerPrefs.SetInt("prog_grenade", GrenadeTier);
            PlayerPrefs.SetInt("prog_flash", FlashbangTier);
            PlayerPrefs.SetInt("prog_smoke", SmokeTier);
            PlayerPrefs.SetString("prog_tagcard", EquippedTagCard);
            PlayerPrefs.SetString("prog_loadout", JsonUtility.ToJson(ActiveLoadout));
            SaveSet("prog_guns", _unlockedGuns);
            SaveSet("prog_finishes", _unlockedFinishes);
            SaveSet("prog_parts", _unlockedParts);
            SaveSet("prog_tracers", _unlockedTracers);
            SaveSet("prog_tagcards", _unlockedTagCards);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
        }

        public bool IsGunUnlocked(string id) => _unlockedGuns.Contains(id);
        public bool IsFinishUnlocked(string id) => _unlockedFinishes.Contains(id);
        public bool IsPartUnlocked(string key) => _unlockedParts.Contains(key);
        public bool IsTracerUnlocked(string id) => _unlockedTracers.Contains(id);

        public string GetRankTitle()
        {
            if (SquadWins >= 30) return "APEX COMMANDER";
            if (SquadWins >= 15) return "VETERAN";
            if (SquadWins >= 5) return "OPERATIVE";
            return "RECRUIT";
        }

        public void AddLBucks(int amount)
        {
            LBucks += Mathf.Max(0, amount);
            Save();
        }

        public void AddSupplyDrop(int count = 1)
        {
            SupplyDropsAvailable += Mathf.Max(1, count);
            Save();
        }

        public void RecordMatchFinish(bool isSquadWin, int soloWave)
        {
            PassXP += 120;
            if (isSquadWin)
            {
                SquadWins++;
                LBucks += 45;
                SupplyDropsAvailable++;
            }
            else if (soloWave >= 1)
            {
                LBucks += soloWave * 8;
            }
            Save();
        }

        public bool TryBuyOrEquipGun(string gunId)
        {
            if (IsGunUnlocked(gunId))
            {
                ActiveLoadout.gunId = gunId;
                Save();
                return true;
            }

            GunDefinition def = WeaponCatalog.GetGun(gunId);
            if (LBucks < def.costLBucks) return false;

            LBucks -= def.costLBucks;
            _unlockedGuns.Add(gunId);
            ActiveLoadout.gunId = gunId;
            Save();
            return true;
        }

        public bool TryBuyOrEquipPart(string partKey, int cost, Action applyToLoadout)
        {
            if (IsPartUnlocked(partKey) || cost <= 0)
            {
                applyToLoadout?.Invoke();
                Save();
                return true;
            }
            if (LBucks < cost) return false;

            LBucks -= cost;
            _unlockedParts.Add(partKey);
            applyToLoadout?.Invoke();
            Save();
            return true;
        }

        public void EquipFinish(string finishId)
        {
            if (!IsFinishUnlocked(finishId)) return;
            ActiveLoadout.finishId = finishId;
            Save();
        }

        public void EquipTracer(string tracerId)
        {
            if (!IsTracerUnlocked(tracerId)) return;
            ActiveLoadout.tracerId = tracerId;
            Save();
        }

        /// <summary>
        /// Opens a Supply Drop using Light Wars rarity odds (Common/Rare/Epic/Mythic/Legendary).
        /// </summary>
        public string OpenSupplyDrop(int tapUpgrades)
        {
            if (SupplyDropsAvailable <= 0) return "No Supply Drops available!";
            SupplyDropsAvailable--;

            float roll = UnityEngine.Random.value * 100f - (tapUpgrades * 6f);
            string rarity;
            string rewardText;

            if (roll <= 2f)
            {
                rarity = "LEGENDARY";
                rewardText = GrantRandomFinishOrGun(true, 250);
            }
            else if (roll <= 7f)
            {
                rarity = "MYTHIC";
                rewardText = GrantRandomFinishOrGun(false, 120);
            }
            else if (roll <= 22f)
            {
                rarity = "EPIC";
                rewardText = GrantRandomTracerOrBucks(60);
            }
            else if (roll <= 50f)
            {
                rarity = "RARE";
                LBucks += 25;
                PassXP += 150;
                rewardText = "+25 L-BUCKS & +150 PASS XP";
            }
            else
            {
                rarity = "COMMON";
                LBucks += 10;
                PassXP += 50;
                rewardText = "+10 L-BUCKS & +50 PASS XP";
            }

            Save();
            return $"[{rarity}] {rewardText}";
        }

        public string ClaimDailySpin()
        {
            string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            if (PlayerPrefs.GetString("prog_lastspin", "") == today)
            {
                return "Daily Spin already claimed today!";
            }

            PlayerPrefs.SetString("prog_lastspin", today);
            float r = UnityEngine.Random.value;
            string msg;
            if (r < 0.15f)
            {
                msg = GrantRandomFinishOrGun(false, 100);
            }
            else if (r < 0.45f)
            {
                msg = GrantRandomTracerOrBucks(75);
            }
            else
            {
                LBucks += 50;
                msg = "DAILY SPIN: +50 L-BUCKS!";
            }
            Save();
            return msg;
        }

        private string GrantRandomFinishOrGun(bool allowGun, int fallbackBucks)
        {
            if (allowGun)
            {
                foreach (var g in WeaponCatalog.Guns)
                {
                    if (!IsGunUnlocked(g.id) && g.rarity != GunRarity.Classified)
                    {
                        _unlockedGuns.Add(g.id);
                        return $"NEW GUN UNLOCKED: {g.displayName}!";
                    }
                }
            }

            foreach (var f in WeaponCatalog.Finishes)
            {
                if (!IsFinishUnlocked(f.id))
                {
                    _unlockedFinishes.Add(f.id);
                    return $"NEW FINISH: {f.displayName}!";
                }
            }

            LBucks += fallbackBucks;
            return $"+{fallbackBucks} L-BUCKS (DUPLICATE)";
        }

        private string GrantRandomTracerOrBucks(int bucks)
        {
            foreach (var kv in WeaponCatalog.TracerColors)
            {
                if (!IsTracerUnlocked(kv.Key))
                {
                    _unlockedTracers.Add(kv.Key);
                    return $"NEW TRACER: {kv.Key.ToUpperInvariant()}!";
                }
            }
            LBucks += bucks;
            return $"+{bucks} L-BUCKS!";
        }

        private static void LoadSet(string key, HashSet<string> target, string[] defaults)
        {
            target.Clear();
            string raw = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(raw))
            {
                foreach (string d in defaults) target.Add(d);
                return;
            }
            foreach (string part in raw.Split('|'))
            {
                if (!string.IsNullOrEmpty(part)) target.Add(part);
            }
        }

        private static void SaveSet(string key, HashSet<string> source)
        {
            PlayerPrefs.SetString(key, string.Join("|", source));
        }
    }
}
