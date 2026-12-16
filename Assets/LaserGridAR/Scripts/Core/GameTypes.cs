using System;
using UnityEngine;

namespace LaserGridAR.Core
{
    public enum GameMode
    {
        SoloPvE = 0,
        FreeForAll = 1,
        Teams3v3 = 2
    }

    public enum TeamId : byte
    {
        None = 0,
        Cobalt = 1,
        Crimson = 2
    }

    public enum MatchPhase : byte
    {
        MainMenu = 0,
        Lobby = 1,
        SafetyChecklist = 2,
        SpatialCalibration = 3,
        Countdown = 4,
        InProgress = 5,
        PostMatchPodium = 6
    }

    public enum RadarVisibilityMode : byte
    {
        AlwaysVisible = 0,
        PingOnFire = 1,
        ProximityOnly = 2
    }

    public enum WeaponSlot : byte
    {
        Primary = 0,
        Secondary = 1
    }

    public enum WeaponClass : byte
    {
        Sidearm = 0,
        SMG = 1,
        AssaultRifle = 2,
        Revolver = 3,
        Sniper = 4,
        HeavyLauncher = 5
    }

    public enum AttachmentSlot : byte
    {
        Optic = 0,
        Laser = 1,
        Flashlight = 2,
        Barrel = 3,
        Grip = 4
    }

    public enum TacticalType : byte
    {
        FragGrenade = 0,
        PlasmaRocket = 1,
        Flashbang = 2,
        SmokeGrenade = 3,
        CooldownDevice = 4
    }

    public enum PickupType : byte
    {
        AmmoPack = 0,
        EnergyShield = 1,
        HealthPack = 2
    }

    public enum DroneArchetype : byte
    {
        Scout = 0,
        Interceptor = 1,
        Bomber = 2,
        Sniper = 3
    }

    public enum BossArchetype : byte
    {
        AegisTitan = 0,      // Heavy armored core + orbiting shield drones
        VortexPhantom = 1,   // High-speed blink strafer + burst plasma
        InfernoSiege = 2,    // Mortar/rocket barrage + hazard ring
        OverlordPrism = 3    // Sweeping laser beam + summons minion waves
    }

    public enum CosmeticRarity : byte
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    [Serializable]
    public struct MatchConfig
    {
        public GameMode Mode;
        public bool ArmoryRulesEnabled;
        public RadarVisibilityMode RadarMode;
        public float ArenaRadiusMeters;
        public int MatchDurationSeconds;
        public int ScoreLimit;
        public string RoomCode;

        public static MatchConfig Default(GameMode mode)
        {
            return new MatchConfig
            {
                Mode = mode,
                ArmoryRulesEnabled = true,
                RadarMode = RadarVisibilityMode.AlwaysVisible,
                ArenaRadiusMeters = 12f,
                MatchDurationSeconds = mode == GameMode.SoloPvE ? 0 : 300,
                ScoreLimit = mode == GameMode.FreeForAll ? 20 : (mode == GameMode.Teams3v3 ? 35 : 0),
                RoomCode = ""
            };
        }
    }

    [Serializable]
    public struct WeaponComputedStats
    {
        public float Damage;
        public float HeadshotMultiplier;
        public float FireRateRPM;
        public int MagazineSize;
        public int StartingReserveMags;
        public float ReloadTimeSeconds;
        public float RecoilKick;
        public float RecoilSpread;
        public float EffectiveRangeMeters;
        public float AdsZoomFov;
        public float HeatPerShot;
        public float CooldownPerSecond;
        public bool IsExplosive;
        public float BlastRadius;
        public Color TracerColor;
    }

    public enum RadarBlipKind : byte
    {
        Self = 0,
        Teammate = 1,
        Enemy = 2,
        Drone = 3,
        Boss = 4,
        Pickup = 5,
        Hazard = 6
    }

    public struct RadarBlipData
    {
        public string Id;
        public RadarBlipKind Kind;
        public Vector3 ArenaPosition;
        public float ArenaYawDegrees;
        public float PingAlpha;
        public Color CustomColor;
    }
}
