using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaserGridAR.Core
{
    [Serializable]
    public class WeaponDefinition
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public WeaponSlot AllowedSlot;
        public WeaponClass Class;
        public int UnlockCostLBucks;
        public int UnlockLevel;

        public float Damage;
        public float HeadshotMultiplier = 1.5f;
        public float FireRateRPM;
        public int MagazineSize;
        public int StartingReserveMags = 4;
        public float ReloadTimeSeconds = 1.6f;
        public float RecoilKick = 1.4f;
        public float RecoilSpread = 0.8f;
        public float EffectiveRangeMeters = 28f;
        public float DefaultAdsZoomFov = 48f;
        public float HeatPerShot = 0.04f;
        public float CooldownPerSecond = 0.35f;
        public bool IsAutomatic = true;
        public bool IsExplosive = false;
        public float BlastRadius = 0f;
        public Color DefaultTracerColor = new Color(0.15f, 0.9f, 1f);
    }

    [Serializable]
    public class AttachmentDefinition
    {
        public string Id;
        public string DisplayName;
        public AttachmentSlot Slot;
        public int UnlockCostLBucks;
        public CosmeticRarity Rarity;
        public string Summary;

        // Multipliers / deltas applied on top of weapon base stats
        public float DamageMultiplier = 1f;
        public float RangeMultiplier = 1f;
        public float RecoilMultiplier = 1f;
        public float SpreadMultiplier = 1f;
        public float ReloadMultiplier = 1f;
        public float AdsFovOverride = 0f; // 0 = keep base
        public bool EnablesLaserSight = false;
        public bool EnablesFlashlight = false;
    }

    [Serializable]
    public class TacticalDefinition
    {
        public TacticalType Type;
        public string Id;
        public string DisplayName;
        public string Description;
        public int MaxCharges = 2;
        public float CooldownSeconds = 14f;
        public float RadiusMeters = 3.5f;
        public float Damage = 160f;
        public float DurationSeconds = 4f;
    }

    [Serializable]
    public class CosmeticItemDefinition
    {
        public string Id;
        public string DisplayName;
        public string Category; // "Skin", "Charm", "Tracer", "CallingCard", "Badge"
        public CosmeticRarity Rarity;
        public int CostLBucks;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public string Tagline;
    }

    public static class WeaponCatalog
    {
        private static readonly List<WeaponDefinition> _weapons = new List<WeaponDefinition>
        {
            new WeaponDefinition
            {
                Id = "wpn_pulse_pistol",
                DisplayName = "LX-9 Pulse Sidearm",
                Description = "Crisp semi-auto laser pistol with fast draw and pinpoint hipfire.",
                AllowedSlot = WeaponSlot.Secondary,
                Class = WeaponClass.Sidearm,
                UnlockCostLBucks = 0,
                UnlockLevel = 1,
                Damage = 65f,
                HeadshotMultiplier = 1.6f,
                FireRateRPM = 380f,
                MagazineSize = 15,
                StartingReserveMags = 5,
                ReloadTimeSeconds = 1.15f,
                RecoilKick = 1.1f,
                RecoilSpread = 0.45f,
                EffectiveRangeMeters = 24f,
                DefaultAdsZoomFov = 50f,
                HeatPerShot = 0.05f,
                CooldownPerSecond = 0.45f,
                IsAutomatic = false,
                DefaultTracerColor = new Color(0.1f, 0.95f, 1f)
            },
            new WeaponDefinition
            {
                Id = "wpn_vector_smg",
                DisplayName = "Vector-X Photon SMG",
                Description = "High-cadence close-quarters laser SMG built for tight room pushes.",
                AllowedSlot = WeaponSlot.Primary,
                Class = WeaponClass.SMG,
                UnlockCostLBucks = 0,
                UnlockLevel = 1,
                Damage = 42f,
                HeadshotMultiplier = 1.4f,
                FireRateRPM = 820f,
                MagazineSize = 32,
                StartingReserveMags = 5,
                ReloadTimeSeconds = 1.45f,
                RecoilKick = 1.05f,
                RecoilSpread = 1.1f,
                EffectiveRangeMeters = 20f,
                DefaultAdsZoomFov = 48f,
                HeatPerShot = 0.025f,
                CooldownPerSecond = 0.40f,
                IsAutomatic = true,
                DefaultTracerColor = new Color(0.25f, 1f, 0.55f)
            },
            new WeaponDefinition
            {
                Id = "wpn_vanguard_ar",
                DisplayName = "Vanguard M4-L Rifle",
                Description = "Balanced tactical laser carbine with controllable kick and strong mid-range beam.",
                AllowedSlot = WeaponSlot.Primary,
                Class = WeaponClass.AssaultRifle,
                UnlockCostLBucks = 350,
                UnlockLevel = 3,
                Damage = 62f,
                HeadshotMultiplier = 1.55f,
                FireRateRPM = 620f,
                MagazineSize = 30,
                StartingReserveMags = 4,
                ReloadTimeSeconds = 1.7f,
                RecoilKick = 1.45f,
                RecoilSpread = 0.65f,
                EffectiveRangeMeters = 36f,
                DefaultAdsZoomFov = 42f,
                HeatPerShot = 0.032f,
                CooldownPerSecond = 0.36f,
                IsAutomatic = true,
                DefaultTracerColor = new Color(0.2f, 0.65f, 1f)
            },
            new WeaponDefinition
            {
                Id = "wpn_judge_revolver",
                DisplayName = "Judge .44 Arc Revolver",
                Description = "Heavy high-caliber photon revolver. Punishing recoil, devastating headshots.",
                AllowedSlot = WeaponSlot.Secondary,
                Class = WeaponClass.Revolver,
                UnlockCostLBucks = 450,
                UnlockLevel = 5,
                Damage = 135f,
                HeadshotMultiplier = 1.85f,
                FireRateRPM = 165f,
                MagazineSize = 6,
                StartingReserveMags = 5,
                ReloadTimeSeconds = 1.95f,
                RecoilKick = 3.2f,
                RecoilSpread = 0.35f,
                EffectiveRangeMeters = 32f,
                DefaultAdsZoomFov = 44f,
                HeatPerShot = 0.14f,
                CooldownPerSecond = 0.35f,
                IsAutomatic = false,
                DefaultTracerColor = new Color(1f, 0.72f, 0.15f)
            },
            new WeaponDefinition
            {
                Id = "wpn_longshot_sniper",
                DisplayName = "Longshot Rail-Sniper",
                Description = "Precision high-energy railgun with variable optic zoom for outdoor yards.",
                AllowedSlot = WeaponSlot.Primary,
                Class = WeaponClass.Sniper,
                UnlockCostLBucks = 750,
                UnlockLevel = 8,
                Damage = 240f,
                HeadshotMultiplier = 2.1f,
                FireRateRPM = 52f,
                MagazineSize = 5,
                StartingReserveMags = 4,
                ReloadTimeSeconds = 2.35f,
                RecoilKick = 4.2f,
                RecoilSpread = 0.1f,
                EffectiveRangeMeters = 75f,
                DefaultAdsZoomFov = 22f,
                HeatPerShot = 0.28f,
                CooldownPerSecond = 0.32f,
                IsAutomatic = false,
                DefaultTracerColor = new Color(1f, 0.2f, 0.5f)
            },
            new WeaponDefinition
            {
                Id = "wpn_nova_launcher",
                DisplayName = "Nova Plasma Launcher",
                Description = "Heavy anti-armor launcher firing explosive plasma bolts with 3D blast radius.",
                AllowedSlot = WeaponSlot.Primary,
                Class = WeaponClass.HeavyLauncher,
                UnlockCostLBucks = 950,
                UnlockLevel = 11,
                Damage = 210f,
                HeadshotMultiplier = 1.0f,
                FireRateRPM = 45f,
                MagazineSize = 3,
                StartingReserveMags = 3,
                ReloadTimeSeconds = 2.6f,
                RecoilKick = 4.8f,
                RecoilSpread = 0.5f,
                EffectiveRangeMeters = 45f,
                DefaultAdsZoomFov = 46f,
                HeatPerShot = 0.35f,
                CooldownPerSecond = 0.28f,
                IsAutomatic = false,
                IsExplosive = true,
                BlastRadius = 3.2f,
                DefaultTracerColor = new Color(1f, 0.35f, 0.1f)
            }
        };

        private static readonly List<AttachmentDefinition> _attachments = new List<AttachmentDefinition>
        {
            // Optics
            new AttachmentDefinition { Id = "att_optic_reddot", DisplayName = "Prism Red-Dot", Slot = AttachmentSlot.Optic, UnlockCostLBucks = 0, Rarity = CosmeticRarity.Common, Summary = "Clean 1.3x ADS sight", AdsFovOverride = 44f, SpreadMultiplier = 0.92f },
            new AttachmentDefinition { Id = "att_optic_holo", DisplayName = "Grid Holo-Sight", Slot = AttachmentSlot.Optic, UnlockCostLBucks = 150, Rarity = CosmeticRarity.Rare, Summary = "1.6x tactical holographic ring", AdsFovOverride = 36f, SpreadMultiplier = 0.85f, RecoilMultiplier = 0.95f },
            new AttachmentDefinition { Id = "att_optic_acog", DisplayName = "Valkyrie 3x Scope", Slot = AttachmentSlot.Optic, UnlockCostLBucks = 280, Rarity = CosmeticRarity.Epic, Summary = "3.0x long-range precision optic", AdsFovOverride = 20f, RangeMultiplier = 1.25f, SpreadMultiplier = 0.78f },
            // Lasers
            new AttachmentDefinition { Id = "att_laser_tactical", DisplayName = "Emerald Targeting Laser", Slot = AttachmentSlot.Laser, UnlockCostLBucks = 120, Rarity = CosmeticRarity.Common, Summary = "Visible green beam; -22% hip spread", SpreadMultiplier = 0.78f, EnablesLaserSight = true },
            new AttachmentDefinition { Id = "att_laser_overclock", DisplayName = "IR Pulse Stabilizer", Slot = AttachmentSlot.Laser, UnlockCostLBucks = 260, Rarity = CosmeticRarity.Epic, Summary = "-30% spread, -10% recoil", SpreadMultiplier = 0.70f, RecoilMultiplier = 0.90f, EnablesLaserSight = true },
            // Flashlights
            new AttachmentDefinition { Id = "att_light_strobe", DisplayName = "Tactical Floodlight", Slot = AttachmentSlot.Flashlight, UnlockCostLBucks = 100, Rarity = CosmeticRarity.Common, Summary = "Illuminates dark rooms & tightens aim", EnablesFlashlight = true, RangeMultiplier = 1.08f },
            // Barrels
            new AttachmentDefinition { Id = "att_barrel_comp", DisplayName = "Ion Compensator", Slot = AttachmentSlot.Barrel, UnlockCostLBucks = 180, Rarity = CosmeticRarity.Rare, Summary = "-22% vertical recoil kick", RecoilMultiplier = 0.78f },
            new AttachmentDefinition { Id = "att_barrel_long", DisplayName = "Extended Rail Barrel", Slot = AttachmentSlot.Barrel, UnlockCostLBucks = 240, Rarity = CosmeticRarity.Epic, Summary = "+25% range, +8% damage", RangeMultiplier = 1.25f, DamageMultiplier = 1.08f, RecoilMultiplier = 1.06f },
            // Grips
            new AttachmentDefinition { Id = "att_grip_angled", DisplayName = "Carbon Angled Grip", Slot = AttachmentSlot.Grip, UnlockCostLBucks = 150, Rarity = CosmeticRarity.Rare, Summary = "-18% reload time & faster recovery", ReloadMultiplier = 0.82f, RecoilMultiplier = 0.90f },
            new AttachmentDefinition { Id = "att_grip_vertical", DisplayName = "Gyro Vertical Foregrip", Slot = AttachmentSlot.Grip, UnlockCostLBucks = 210, Rarity = CosmeticRarity.Epic, Summary = "-25% recoil, -12% spread", RecoilMultiplier = 0.75f, SpreadMultiplier = 0.88f }
        };

        private static readonly List<TacticalDefinition> _tacticals = new List<TacticalDefinition>
        {
            new TacticalDefinition { Type = TacticalType.FragGrenade, Id = "tac_frag", DisplayName = "Photon Frag", Description = "Bouncing AR grenade with 3.5m laser shrapnel blast.", MaxCharges = 2, CooldownSeconds = 12f, RadiusMeters = 3.5f, Damage = 210f, DurationSeconds = 1.8f },
            new TacticalDefinition { Type = TacticalType.PlasmaRocket, Id = "tac_rocket", DisplayName = "Micro-Rocket Pod", Description = "Fires a fast straight-line warhead that detonates on impact.", MaxCharges = 1, CooldownSeconds = 16f, RadiusMeters = 3.8f, Damage = 250f, DurationSeconds = 4f },
            new TacticalDefinition { Type = TacticalType.Flashbang, Id = "tac_flash", DisplayName = "Arc Flashbang", Description = "Whites out opponent screens within 6m when facing the blast.", MaxCharges = 2, CooldownSeconds = 14f, RadiusMeters = 6.0f, Damage = 20f, DurationSeconds = 3.2f },
            new TacticalDefinition { Type = TacticalType.SmokeGrenade, Id = "tac_smoke", DisplayName = "Volumetric Smoke", Description = "Deploys a dense AR smoke cloud blocking vision and radar pings.", MaxCharges = 2, CooldownSeconds = 15f, RadiusMeters = 3.4f, Damage = 0f, DurationSeconds = 10f },
            new TacticalDefinition { Type = TacticalType.CooldownDevice, Id = "tac_cooldown", DisplayName = "Cryo Cooldown Cell", Description = "Instantly vents weapon heat, finishes reload, and refills energy.", MaxCharges = 2, CooldownSeconds = 15f, RadiusMeters = 0f, Damage = 0f, DurationSeconds = 4f }
        };

        private static readonly List<CosmeticItemDefinition> _cosmetics = new List<CosmeticItemDefinition>
        {
            // Skins
            new CosmeticItemDefinition { Id = "skin_obsidian", DisplayName = "Obsidian Carbon", Category = "Skin", Rarity = CosmeticRarity.Common, CostLBucks = 0, PrimaryColor = new Color(0.14f, 0.16f, 0.2f), SecondaryColor = new Color(0.05f, 0.85f, 1f), Tagline = "Standard-issue matte stealth." },
            new CosmeticItemDefinition { Id = "skin_cyber_gold", DisplayName = "Solaris Gold", Category = "Skin", Rarity = CosmeticRarity.Legendary, CostLBucks = 600, PrimaryColor = new Color(0.88f, 0.68f, 0.18f), SecondaryColor = new Color(0.12f, 0.12f, 0.14f), Tagline = "Anodized championship finish." },
            new CosmeticItemDefinition { Id = "skin_crimson_pulse", DisplayName = "Crimson Overdrive", Category = "Skin", Rarity = CosmeticRarity.Epic, CostLBucks = 400, PrimaryColor = new Color(0.72f, 0.1f, 0.18f), SecondaryColor = new Color(1f, 0.45f, 0.15f), Tagline = "Thermal reactive plating." },
            new CosmeticItemDefinition { Id = "skin_arctic_prism", DisplayName = "Arctic Prism", Category = "Skin", Rarity = CosmeticRarity.Rare, CostLBucks = 250, PrimaryColor = new Color(0.86f, 0.92f, 0.98f), SecondaryColor = new Color(0.15f, 0.72f, 1f), Tagline = "Glacier white composite." },
            // Charms
            new CosmeticItemDefinition { Id = "charm_drone_core", DisplayName = "Mini Drone Core", Category = "Charm", Rarity = CosmeticRarity.Rare, CostLBucks = 180, PrimaryColor = new Color(0.2f, 0.9f, 1f), SecondaryColor = Color.white, Tagline = "Trophy from Wave 10." },
            new CosmeticItemDefinition { Id = "charm_prism_cube", DisplayName = "Prism Hypercube", Category = "Charm", Rarity = CosmeticRarity.Epic, CostLBucks = 320, PrimaryColor = new Color(0.8f, 0.3f, 1f), SecondaryColor = Color.cyan, Tagline = "Spinning holographic cube." },
            // Tracers
            new CosmeticItemDefinition { Id = "tracer_cyan", DisplayName = "Cyan Ion Beam", Category = "Tracer", Rarity = CosmeticRarity.Common, CostLBucks = 0, PrimaryColor = new Color(0.1f, 0.95f, 1f), SecondaryColor = Color.white },
            new CosmeticItemDefinition { Id = "tracer_magenta", DisplayName = "Hyper Magenta", Category = "Tracer", Rarity = CosmeticRarity.Rare, CostLBucks = 200, PrimaryColor = new Color(1f, 0.18f, 0.78f), SecondaryColor = Color.white },
            new CosmeticItemDefinition { Id = "tracer_emerald", DisplayName = "Venom Emerald", Category = "Tracer", Rarity = CosmeticRarity.Rare, CostLBucks = 200, PrimaryColor = new Color(0.18f, 1f, 0.42f), SecondaryColor = Color.white },
            new CosmeticItemDefinition { Id = "tracer_solar", DisplayName = "Solar Flare Gold", Category = "Tracer", Rarity = CosmeticRarity.Legendary, CostLBucks = 450, PrimaryColor = new Color(1f, 0.82f, 0.12f), SecondaryColor = Color.white },
            // Calling Cards
            new CosmeticItemDefinition { Id = "card_grid_runner", DisplayName = "Grid Runner", Category = "CallingCard", Rarity = CosmeticRarity.Common, CostLBucks = 0, PrimaryColor = new Color(0.08f, 0.25f, 0.45f), SecondaryColor = Color.cyan, Tagline = "LASERGRID OPERATIVE" },
            new CosmeticItemDefinition { Id = "card_boss_slayer", DisplayName = "Titan Breaker", Category = "CallingCard", Rarity = CosmeticRarity.Epic, CostLBucks = 350, PrimaryColor = new Color(0.45f, 0.08f, 0.18f), SecondaryColor = new Color(1f, 0.7f, 0.2f), Tagline = "BOSS WAVE SURVIVOR" },
            new CosmeticItemDefinition { Id = "card_apex_prism", DisplayName = "Apex Prism", Category = "CallingCard", Rarity = CosmeticRarity.Legendary, CostLBucks = 550, PrimaryColor = new Color(0.25f, 0.08f, 0.52f), SecondaryColor = new Color(0.2f, 1f, 0.85f), Tagline = "ARENA CHAMPION" },
            // Badges
            new CosmeticItemDefinition { Id = "badge_rookie", DisplayName = "Grid Initiate", Category = "Badge", Rarity = CosmeticRarity.Common, CostLBucks = 0, PrimaryColor = Color.cyan, SecondaryColor = Color.white },
            new CosmeticItemDefinition { Id = "badge_sharpshooter", DisplayName = "Deadeye Lens", Category = "Badge", Rarity = CosmeticRarity.Rare, CostLBucks = 220, PrimaryColor = new Color(1f, 0.75f, 0.2f), SecondaryColor = Color.white },
            new CosmeticItemDefinition { Id = "badge_wave100", DisplayName = "Centurion Drone Hunter", Category = "Badge", Rarity = CosmeticRarity.Legendary, CostLBucks = 700, PrimaryColor = new Color(1f, 0.25f, 0.45f), SecondaryColor = Color.yellow }
        };

        public static IReadOnlyList<WeaponDefinition> Weapons => _weapons;
        public static IReadOnlyList<AttachmentDefinition> Attachments => _attachments;
        public static IReadOnlyList<TacticalDefinition> Tacticals => _tacticals;
        public static IReadOnlyList<CosmeticItemDefinition> Cosmetics => _cosmetics;

        public static WeaponDefinition GetWeapon(string id)
        {
            return _weapons.Find(w => w.Id == id) ?? _weapons[0];
        }

        public static AttachmentDefinition GetAttachment(string id)
        {
            return string.IsNullOrEmpty(id) ? null : _attachments.Find(a => a.Id == id);
        }

        public static TacticalDefinition GetTactical(TacticalType type)
        {
            return _tacticals.Find(t => t.Type == type) ?? _tacticals[0];
        }

        public static CosmeticItemDefinition GetCosmetic(string id)
        {
            return _cosmetics.Find(c => c.Id == id) ?? _cosmetics[0];
        }
    }
}
