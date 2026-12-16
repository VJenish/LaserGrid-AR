using System.Collections.Generic;
using UnityEngine;

namespace LaserGridAR.Core
{
    public static class GunsmithCalculator
    {
        public static WeaponComputedStats ComputeStats(
            WeaponDefinition weapon,
            IEnumerable<string> equippedAttachmentIds,
            string tracerCosmeticId,
            bool armoryRulesEnabled)
        {
            var stats = new WeaponComputedStats
            {
                Damage = weapon.Damage,
                HeadshotMultiplier = weapon.HeadshotMultiplier,
                FireRateRPM = weapon.FireRateRPM,
                MagazineSize = weapon.MagazineSize,
                StartingReserveMags = weapon.StartingReserveMags,
                ReloadTimeSeconds = weapon.ReloadTimeSeconds,
                RecoilKick = weapon.RecoilKick,
                RecoilSpread = weapon.RecoilSpread,
                EffectiveRangeMeters = weapon.EffectiveRangeMeters,
                AdsZoomFov = weapon.DefaultAdsZoomFov,
                HeatPerShot = weapon.HeatPerShot,
                CooldownPerSecond = weapon.CooldownPerSecond,
                IsExplosive = weapon.IsExplosive,
                BlastRadius = weapon.BlastRadius,
                TracerColor = weapon.DefaultTracerColor
            };

            if (!string.IsNullOrEmpty(tracerCosmeticId))
            {
                var tracer = WeaponCatalog.GetCosmetic(tracerCosmeticId);
                if (tracer != null && tracer.Category == "Tracer")
                {
                    stats.TracerColor = tracer.PrimaryColor;
                }
            }

            // When Armory Rules are disabled in a multiplayer match, all players fight with standardized base stats.
            if (!armoryRulesEnabled || equippedAttachmentIds == null)
            {
                return stats;
            }

            foreach (string attId in equippedAttachmentIds)
            {
                AttachmentDefinition att = WeaponCatalog.GetAttachment(attId);
                if (att == null) continue;

                stats.Damage *= att.DamageMultiplier;
                stats.EffectiveRangeMeters *= att.RangeMultiplier;
                stats.RecoilKick *= att.RecoilMultiplier;
                stats.RecoilSpread *= att.SpreadMultiplier;
                stats.ReloadTimeSeconds *= att.ReloadMultiplier;
                if (att.AdsFovOverride > 0f)
                {
                    stats.AdsZoomFov = Mathf.Min(stats.AdsZoomFov, att.AdsFovOverride);
                }
            }

            return stats;
        }
    }
}
