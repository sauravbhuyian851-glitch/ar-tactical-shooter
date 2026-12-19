using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARShooter.Weapon
{
    public enum GunClass { Pistol, SMG, Rifle, Marksman, Shotgun, Heavy }
    public enum FireMode { Semi, Auto, Burst, Rocket }
    public enum GunRarity { Common, Uncommon, Rare, Epic, Legendary, Classified }

    public enum OpticType { Irons, Pinpoint, Ranger3x, Longshot6x, Datascope }
    public enum MuzzleType { Factory, Suppressor, SideportBrake }
    public enum BarrelType { Factory, Short, Match }
    public enum GripType { None, Vertical, Laser }
    public enum MagType { Factory, FastMag, ExtendedMag }
    public enum ActionType { Factory, Tuned, Race }

    [Serializable]
    public class GunDefinition
    {
        public string id;
        public string displayName;
        public GunClass gunClass;
        public FireMode fireMode;
        public GunRarity rarity;
        public int baseDamage;
        public int rpm;
        public int magSize;
        public int costLBucks;
        public int pellets = 1;
        public float spreadAngle = 0.5f;
        public float barrelLength = 0.34f;
        public Color accentColor;
    }

    [Serializable]
    public class GunLoadout
    {
        public string gunId = "viper";
        public OpticType optic = OpticType.Irons;
        public MuzzleType muzzle = MuzzleType.Factory;
        public BarrelType barrel = BarrelType.Factory;
        public GripType grip = GripType.None;
        public MagType magazine = MagType.Factory;
        public ActionType action = ActionType.Factory;
        public string finishId = "factory";
        public string tracerId = "gold";
    }

    [Serializable]
    public class FinishDefinition
    {
        public string id;
        public string displayName;
        public Color primaryColor;
        public Color secondaryColor;
        public bool isAnimated;
        public bool unlockedByDefault;
    }

    /// <summary>
    /// Full catalog of Season 1-inspired guns (500 HP baseline), Gunsmith parts, finishes, and tracers.
    /// </summary>
    public static class WeaponCatalog
    {
        public static readonly List<GunDefinition> Guns = new List<GunDefinition>
        {
            // Pistols
            new GunDefinition { id="viper", displayName="VIPER", gunClass=GunClass.Pistol, fireMode=FireMode.Semi, rarity=GunRarity.Uncommon, baseDamage=25, rpm=306, magSize=17, costLBucks=0, barrelLength=0.18f, accentColor=new Color(0.25f,0.85f,0.45f) },
            new GunDefinition { id="onyx", displayName="ONYX", gunClass=GunClass.Pistol, fireMode=FireMode.Semi, rarity=GunRarity.Common, baseDamage=43, rpm=170, magSize=8, costLBucks=0, barrelLength=0.19f, accentColor=new Color(0.75f,0.78f,0.82f) },
            new GunDefinition { id="piranha", displayName="PIRANHA", gunClass=GunClass.Pistol, fireMode=FireMode.Auto, rarity=GunRarity.Uncommon, baseDamage=9, rpm=870, magSize=30, costLBucks=200, barrelLength=0.20f, accentColor=new Color(0.2f,0.75f,1f) },
            new GunDefinition { id="volt", displayName="VOLT", gunClass=GunClass.Pistol, fireMode=FireMode.Semi, rarity=GunRarity.Epic, baseDamage=58, rpm=144, magSize=6, costLBucks=1190, barrelLength=0.22f, accentColor=new Color(0.65f,0.35f,1f) },
            // SMGs
            new GunDefinition { id="hornet", displayName="HORNET", gunClass=GunClass.SMG, fireMode=FireMode.Auto, rarity=GunRarity.Uncommon, baseDamage=11, rpm=698, magSize=30, costLBucks=168, barrelLength=0.24f, accentColor=new Color(1f,0.78f,0.2f) },
            new GunDefinition { id="locust", displayName="LOCUST", gunClass=GunClass.SMG, fireMode=FireMode.Auto, rarity=GunRarity.Rare, baseDamage=10, rpm=750, magSize=40, costLBucks=600, barrelLength=0.25f, accentColor=new Color(0.2f,0.65f,1f) },
            new GunDefinition { id="mantis", displayName="MANTIS", gunClass=GunClass.SMG, fireMode=FireMode.Auto, rarity=GunRarity.Epic, baseDamage=9, rpm=896, magSize=32, costLBucks=900, barrelLength=0.26f, accentColor=new Color(0.8f,0.35f,1f) },
            // Rifles, Marksman, Sniper
            new GunDefinition { id="gepard", displayName="GEPARD", gunClass=GunClass.Rifle, fireMode=FireMode.Auto, rarity=GunRarity.Uncommon, baseDamage=13, rpm=588, magSize=30, costLBucks=84, barrelLength=0.34f, accentColor=new Color(0.3f,0.85f,0.45f) },
            new GunDefinition { id="rattler", displayName="RATTLER", gunClass=GunClass.Rifle, fireMode=FireMode.Burst, rarity=GunRarity.Rare, baseDamage=19, rpm=600, magSize=21, costLBucks=100, barrelLength=0.34f, accentColor=new Color(0.25f,0.6f,1f) },
            new GunDefinition { id="kodiak", displayName="KODIAK", gunClass=GunClass.Rifle, fireMode=FireMode.Auto, rarity=GunRarity.Rare, baseDamage=17, rpm=451, magSize=24, costLBucks=550, barrelLength=0.36f, accentColor=new Color(0.25f,0.6f,1f) },
            new GunDefinition { id="longbow", displayName="LONGBOW", gunClass=GunClass.Marksman, fireMode=FireMode.Semi, rarity=GunRarity.Epic, baseDamage=52, rpm=150, magSize=8, costLBucks=1400, barrelLength=0.42f, accentColor=new Color(0.7f,0.35f,1f) },
            new GunDefinition { id="kestrel", displayName="KESTREL", gunClass=GunClass.Marksman, fireMode=FireMode.Semi, rarity=GunRarity.Legendary, baseDamage=93, rpm=80, magSize=4, costLBucks=3360, barrelLength=0.48f, accentColor=new Color(1f,0.72f,0.18f) },
            new GunDefinition { id="caracal", displayName="CARACAL", gunClass=GunClass.Rifle, fireMode=FireMode.Auto, rarity=GunRarity.Classified, baseDamage=18, rpm=448, magSize=23, costLBucks=2200, barrelLength=0.35f, accentColor=new Color(1f,0.28f,0.35f) },
            // Shotguns
            new GunDefinition { id="squall", displayName="SQUALL", gunClass=GunClass.Shotgun, fireMode=FireMode.Semi, rarity=GunRarity.Rare, baseDamage=56, rpm=143, magSize=5, costLBucks=250, pellets=6, spreadAngle=3.5f, barrelLength=0.34f, accentColor=new Color(0.25f,0.65f,1f) },
            new GunDefinition { id="breaker", displayName="BREAKER", gunClass=GunClass.Shotgun, fireMode=FireMode.Semi, rarity=GunRarity.Epic, baseDamage=77, rpm=98, magSize=4, costLBucks=1050, pellets=8, spreadAngle=4.2f, barrelLength=0.36f, accentColor=new Color(0.75f,0.35f,1f) },
            // Heavy
            new GunDefinition { id="mammoth", displayName="MAMMOTH", gunClass=GunClass.Heavy, fireMode=FireMode.Auto, rarity=GunRarity.Legendary, baseDamage=9, rpm=896, magSize=46, costLBucks=1610, barrelLength=0.40f, accentColor=new Color(1f,0.72f,0.18f) },
            new GunDefinition { id="havoc", displayName="HAVOC", gunClass=GunClass.Heavy, fireMode=FireMode.Rocket, rarity=GunRarity.Legendary, baseDamage=188, rpm=45, magSize=1, costLBucks=1890, barrelLength=0.46f, accentColor=new Color(1f,0.45f,0.15f) }
        };

        public static readonly List<FinishDefinition> Finishes = new List<FinishDefinition>
        {
            new FinishDefinition { id="factory", displayName="FACTORY", primaryColor=new Color(0.14f,0.15f,0.18f), secondaryColor=new Color(0.24f,0.26f,0.30f), unlockedByDefault=true },
            new FinishDefinition { id="graphite", displayName="GRAPHITE", primaryColor=new Color(0.22f,0.23f,0.26f), secondaryColor=new Color(0.38f,0.40f,0.44f), unlockedByDefault=true },
            new FinishDefinition { id="desert", displayName="DESERT", primaryColor=new Color(0.68f,0.58f,0.42f), secondaryColor=new Color(0.45f,0.38f,0.28f), unlockedByDefault=true },
            new FinishDefinition { id="glacier", displayName="GLACIER", primaryColor=new Color(0.78f,0.88f,0.95f), secondaryColor=new Color(0.30f,0.52f,0.68f), unlockedByDefault=true },
            new FinishDefinition { id="carbon", displayName="CARBON WEAVE", primaryColor=new Color(0.08f,0.09f,0.11f), secondaryColor=new Color(0.90f,0.25f,0.20f), unlockedByDefault=false },
            new FinishDefinition { id="ember", displayName="EMBER", primaryColor=new Color(0.20f,0.08f,0.06f), secondaryColor=new Color(1f,0.42f,0.10f), unlockedByDefault=false },
            new FinishDefinition { id="nightwatch", displayName="NIGHTWATCH", primaryColor=new Color(0.08f,0.12f,0.20f), secondaryColor=new Color(0.20f,0.75f,1f), unlockedByDefault=false },
            new FinishDefinition { id="pulse", displayName="PULSE (ANIM)", primaryColor=new Color(0.12f,0.08f,0.24f), secondaryColor=new Color(0.85f,0.25f,1f), isAnimated=true, unlockedByDefault=false },
            new FinishDefinition { id="prism", displayName="PRISM (ANIM)", primaryColor=new Color(0.15f,0.22f,0.26f), secondaryColor=new Color(0.25f,1f,0.75f), isAnimated=true, unlockedByDefault=false }
        };

        public static readonly Dictionary<string, Color> TracerColors = new Dictionary<string, Color>
        {
            { "gold", new Color(1f, 0.90f, 0.42f) },
            { "cobalt", new Color(0.25f, 0.55f, 1f) },
            { "teal", new Color(0.15f, 0.95f, 0.82f) },
            { "signal", new Color(1f, 0.25f, 0.25f) },
            { "violet", new Color(0.75f, 0.35f, 1f) },
            { "lime", new Color(0.45f, 1f, 0.25f) }
        };

        public static GunDefinition GetGun(string id)
        {
            foreach (var g in Guns)
            {
                if (g.id == id) return g;
            }
            return Guns[0];
        }

        public static FinishDefinition GetFinish(string id)
        {
            foreach (var f in Finishes)
            {
                if (f.id == id) return f;
            }
            return Finishes[0];
        }

        public static Color GetTracerColor(string id)
        {
            return TracerColors.TryGetValue(id ?? "gold", out Color c) ? c : TracerColors["gold"];
        }
    }
}
