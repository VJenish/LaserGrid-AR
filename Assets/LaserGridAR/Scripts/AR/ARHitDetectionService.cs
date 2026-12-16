using UnityEngine;

namespace LaserGridAR.AR
{
    public interface IDamageableTarget
    {
        string TargetId { get; }
        bool IsAlive { get; }
        void ApplyDamage(float amount, string attackerId, bool isHeadshot, Vector3 hitPoint);
    }

    public enum HitZoneType
    {
        Body = 0,
        Head = 1,
        Environment = 2
    }

    public class HitZoneCollider : MonoBehaviour
    {
        public HitZoneType ZoneType = HitZoneType.Body;
        public MonoBehaviour TargetOwner;
    }

    public struct RaycastCombatResult
    {
        public bool DidHit;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public float Distance;
        public IDamageableTarget Damageable;
        public bool IsHeadshot;
        public bool HitSmokeCloud;
    }

    /// <summary>
    /// Performs combat raycasting against networked player capsule hitboxes,
    /// AR PvE drones/bosses, volumetric smoke clouds, and detected real-world walls/floors.
    /// </summary>
    public static class ARHitDetectionService
    {
        public static RaycastCombatResult FireRay(
            Ray ray,
            float maxRange,
            string localPlayerId,
            float spreadDegrees)
        {
            Vector3 dir = ApplySpread(ray.direction, spreadDegrees);
            Ray spreadRay = new Ray(ray.origin, dir);

            RaycastHit[] hits = Physics.RaycastAll(spreadRay, maxRange, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            var result = new RaycastCombatResult
            {
                DidHit = false,
                HitPoint = spreadRay.origin + spreadRay.direction * maxRange,
                HitNormal = -spreadRay.direction,
                Distance = maxRange
            };

            foreach (var h in hits)
            {
                if (h.collider.CompareTag("SmokeCloud"))
                {
                    result.HitSmokeCloud = true;
                    continue;
                }

                var zone = h.collider.GetComponent<HitZoneCollider>();
                if (zone != null && zone.TargetOwner is IDamageableTarget target)
                {
                    if (target.TargetId == localPlayerId || !target.IsAlive)
                    {
                        continue;
                    }

                    result.DidHit = true;
                    result.HitPoint = h.point;
                    result.HitNormal = h.normal;
                    result.Distance = h.distance;
                    result.Damageable = target;
                    result.IsHeadshot = zone.ZoneType == HitZoneType.Head;
                    return result;
                }

                // Direct IDamageableTarget without HitZoneCollider
                var directTarget = h.collider.GetComponentInParent<IDamageableTarget>();
                if (directTarget != null)
                {
                    if (directTarget.TargetId == localPlayerId || !directTarget.IsAlive)
                    {
                        continue;
                    }

                    result.DidHit = true;
                    result.HitPoint = h.point;
                    result.HitNormal = h.normal;
                    result.Distance = h.distance;
                    result.Damageable = directTarget;
                    result.IsHeadshot = h.collider.name.Contains("Head");
                    return result;
                }

                // Hit environment / AR plane collider (ignore trigger pickups)
                if (!h.collider.isTrigger)
                {
                    result.DidHit = true;
                    result.HitPoint = h.point;
                    result.HitNormal = h.normal;
                    result.Distance = h.distance;
                    return result;
                }
            }

            return result;
        }

        public static float ComputeFlashbangIntensity(Camera cam, Vector3 flashWorldPos, float maxRadius)
        {
            if (cam == null) return 0f;
            Vector3 toFlash = flashWorldPos - cam.transform.position;
            float dist = toFlash.magnitude;
            if (dist > maxRadius) return 0f;

            float distFactor = 1f - (dist / maxRadius);
            float facing = Vector3.Dot(cam.transform.forward, toFlash.normalized);
            float angleFactor = Mathf.Clamp01((facing + 0.25f) / 1.25f);

            // Check if wall/AR plane blocks line of sight
            if (Physics.Raycast(cam.transform.position, toFlash.normalized, out RaycastHit hit, dist - 0.1f))
            {
                if (!hit.collider.isTrigger && hit.collider.GetComponentInParent<IDamageableTarget>() == null)
                {
                    return 0f;
                }
            }

            return Mathf.Clamp01(distFactor * (0.25f + 0.75f * angleFactor));
        }

        private static Vector3 ApplySpread(Vector3 forward, float spreadDegrees)
        {
            if (spreadDegrees <= 0.001f) return forward.normalized;
            float yaw = Random.Range(-spreadDegrees, spreadDegrees);
            float pitch = Random.Range(-spreadDegrees, spreadDegrees);
            return (Quaternion.Euler(pitch, yaw, 0f) * forward).normalized;
        }
    }
}
