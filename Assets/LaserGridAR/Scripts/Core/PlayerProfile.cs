using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LaserGridAR.Core
{
    [Serializable]
    public class WeaponLoadoutConfig
    {
        public string WeaponId;
        public string OpticId;
        public string LaserId;
        public string FlashlightId;
        public string BarrelId;
        public string GripId;
        public string SkinId = "skin_obsidian";
        public string CharmId = "";
        public string TracerId = "tracer_cyan";

        public List<string> GetAttachmentIds()
        {
            var list = new List<string>(5);
            if (!string.IsNullOrEmpty(OpticId)) list.Add(OpticId);
            if (!string.IsNullOrEmpty(LaserId)) list.Add(LaserId);
            if (!string.IsNullOrEmpty(FlashlightId)) list.Add(FlashlightId);
            if (!string.IsNullOrEmpty(BarrelId)) list.Add(BarrelId);
            if (!string.IsNullOrEmpty(GripId)) list.Add(GripId);
            return list;
        }

        public void SetAttachment(AttachmentSlot slot, string id)
        {
            switch (slot)
            {
                case AttachmentSlot.Optic: OpticId = id; break;
                case AttachmentSlot.Laser: LaserId = id; break;
                case AttachmentSlot.Flashlight: FlashlightId = id; break;
                case AttachmentSlot.Barrel: BarrelId = id; break;
                case AttachmentSlot.Grip: GripId = id; break;
            }
        }

        public string GetAttachment(AttachmentSlot slot)
        {
            return slot switch
            {
                AttachmentSlot.Optic => OpticId,
                AttachmentSlot.Laser => LaserId,
                AttachmentSlot.Flashlight => FlashlightId,
                AttachmentSlot.Barrel => BarrelId,
                AttachmentSlot.Grip => GripId,
                _ => null
            };
        }
    }

    [Serializable]
    public class PlayerProfileData
    {
        public string PlayerName = "Operative";
        public int LBucks = 500;
        public int TotalXP = 0;
        public int SupplyDropsCount = 2;
        public long LastDailySpinUtcTicks = 0;
        public int HighestWaveReached = 0;
        public int TotalEliminations = 0;
        public int MatchesPlayed = 0;
        public int Wins = 0;

        public string PrimaryWeaponId = "wpn_vector_smg";
        public string SecondaryWeaponId = "wpn_pulse_pistol";
        public TacticalType EquippedTactical = TacticalType.FragGrenade;
        public string EquippedCallingCardId = "card_grid_runner";
        public string EquippedBadgeId = "badge_rookie";

        public List<string> UnlockedIds = new List<string>();
        public List<WeaponLoadoutConfig> WeaponConfigs = new List<WeaponLoadoutConfig>();
    }

    public static class ProgressionSystem
    {
        private static readonly string[] RankTitles =
        {
            "Grid Recruit", "Photon Scout", "Prism Striker", "Laser Marksman", "Vector Operative",
            "Arena Vanguard", "Holo Tactician", "Overclock Ace", "Grid Commander", "Apex Grandmaster"
        };

        public static int GetLevelFromXP(int totalXp)
        {
            // Smooth curve: Level 1 at 0 XP, +250*level per rank
            int level = 1;
            int remaining = Mathf.Max(0, totalXp);
            while (level < 50)
            {
                int needed = 200 + level * 120;
                if (remaining < needed) break;
                remaining -= needed;
                level++;
            }
            return level;
        }

        public static float GetLevelProgress01(int totalXp)
        {
            int level = 1;
            int remaining = Mathf.Max(0, totalXp);
            while (level < 50)
            {
                int needed = 200 + level * 120;
                if (remaining < needed) return Mathf.Clamp01((float)remaining / needed);
                remaining -= needed;
                level++;
            }
            return 1f;
        }

        public static string GetRankTitle(int level)
        {
            int idx = Mathf.Clamp((level - 1) / 5, 0, RankTitles.Length - 1);
            return RankTitles[idx];
        }

        public struct SupplyDropReward
        {
            public string Title;
            public CosmeticRarity Rarity;
            public int BonusLBucks;
            public bool WasDuplicate;
        }

        public static SupplyDropReward OpenSupplyDrop(PlayerProfileData profile)
        {
            if (profile.SupplyDropsCount <= 0)
            {
                return new SupplyDropReward { Title = "No Drops Left", Rarity = CosmeticRarity.Common, BonusLBucks = 0 };
            }

            profile.SupplyDropsCount--;

            float roll = UnityEngine.Random.value;
            CosmeticRarity targetRarity = roll > 0.90f ? CosmeticRarity.Legendary
                : roll > 0.68f ? CosmeticRarity.Epic
                : roll > 0.35f ? CosmeticRarity.Rare
                : CosmeticRarity.Common;

            var pool = new List<CosmeticItemDefinition>();
            foreach (var c in WeaponCatalog.Cosmetics)
            {
                if (c.Rarity == targetRarity) pool.Add(c);
            }
            if (pool.Count == 0) pool.AddRange(WeaponCatalog.Cosmetics);

            var picked = pool[UnityEngine.Random.Range(0, pool.Count)];
            bool alreadyOwned = profile.UnlockedIds.Contains(picked.Id);
            if (!alreadyOwned)
            {
                profile.UnlockedIds.Add(picked.Id);
                return new SupplyDropReward
                {
                    Title = $"{picked.DisplayName} ({picked.Category})",
                    Rarity = picked.Rarity,
                    BonusLBucks = 50,
                    WasDuplicate = false
                };
            }

            int dupValue = 75 + ((int)picked.Rarity * 75);
            profile.LBucks += dupValue;
            return new SupplyDropReward
            {
                Title = $"Duplicate {picked.DisplayName} (+{dupValue} L-Bucks)",
                Rarity = picked.Rarity,
                BonusLBucks = dupValue,
                WasDuplicate = true
            };
        }

        public static bool CanClaimDailySpin(PlayerProfileData profile, out TimeSpan remaining)
        {
            if (profile.LastDailySpinUtcTicks <= 0)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            DateTime last = new DateTime(profile.LastDailySpinUtcTicks, DateTimeKind.Utc);
            DateTime next = last.AddHours(24);
            DateTime now = DateTime.UtcNow;
            if (now >= next)
            {
                remaining = TimeSpan.Zero;
                return true;
            }
            remaining = next - now;
            return false;
        }
    }

    public static class SaveSystem
    {
        private static PlayerProfileData _cached;
        private static string SavePath => Path.Combine(Application.persistentDataPath, "lasergrid_profile.json");

        public static PlayerProfileData Load()
        {
            if (_cached != null) return _cached;

            if (File.Exists(SavePath))
            {
                try
                {
                    string json = File.ReadAllText(SavePath);
                    _cached = JsonUtility.FromJson<PlayerProfileData>(json);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveSystem] Failed to parse save file, creating fresh profile: {e.Message}");
                }
            }

            if (_cached == null)
            {
                _cached = CreateDefaultProfile();
                Save();
            }

            EnsureDefaults(_cached);
            return _cached;
        }

        public static void Save()
        {
            if (_cached == null) return;
            try
            {
                string json = JsonUtility.ToJson(_cached, true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Failed to save profile: {e.Message}");
            }
        }

        public static WeaponLoadoutConfig GetOrCreateWeaponConfig(PlayerProfileData profile, string weaponId)
        {
            var cfg = profile.WeaponConfigs.Find(c => c.WeaponId == weaponId);
            if (cfg == null)
            {
                cfg = new WeaponLoadoutConfig { WeaponId = weaponId };
                profile.WeaponConfigs.Add(cfg);
            }
            return cfg;
        }

        private static PlayerProfileData CreateDefaultProfile()
        {
            var p = new PlayerProfileData
            {
                PlayerName = "Player_" + UnityEngine.Random.Range(100, 999),
                LBucks = 600,
                SupplyDropsCount = 2
            };
            EnsureDefaults(p);
            return p;
        }

        private static void EnsureDefaults(PlayerProfileData p)
        {
            string[] starterIds =
            {
                "wpn_pulse_pistol", "wpn_vector_smg",
                "att_optic_reddot", "skin_obsidian", "tracer_cyan",
                "card_grid_runner", "badge_rookie"
            };
            foreach (string id in starterIds)
            {
                if (!p.UnlockedIds.Contains(id)) p.UnlockedIds.Add(id);
            }
            GetOrCreateWeaponConfig(p, p.PrimaryWeaponId);
            GetOrCreateWeaponConfig(p, p.SecondaryWeaponId);
        }
    }
}
