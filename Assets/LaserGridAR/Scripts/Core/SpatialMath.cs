using UnityEngine;

namespace LaserGridAR.Core
{
    /// <summary>
    /// Converts between each device's local AR session space and the shared Arena Origin space
    /// established during spatial calibration, and projects coordinates for the live 2D radar map.
    /// </summary>
    public static class SpatialMath
    {
        public static Vector3 WorldToArenaPoint(Transform arenaOrigin, Vector3 worldPos)
        {
            return arenaOrigin == null ? worldPos : arenaOrigin.InverseTransformPoint(worldPos);
        }

        public static Vector3 ArenaToWorldPoint(Transform arenaOrigin, Vector3 arenaPos)
        {
            return arenaOrigin == null ? arenaPos : arenaOrigin.TransformPoint(arenaPos);
        }

        public static Quaternion WorldToArenaRotation(Transform arenaOrigin, Quaternion worldRot)
        {
            return arenaOrigin == null ? worldRot : Quaternion.Inverse(arenaOrigin.rotation) * worldRot;
        }

        public static Quaternion ArenaToWorldRotation(Transform arenaOrigin, Quaternion arenaRot)
        {
            return arenaOrigin == null ? arenaRot : arenaOrigin.rotation * arenaRot;
        }

        public static float WorldYawToArenaYaw(Transform arenaOrigin, Vector3 worldForward)
        {
            Vector3 arenaForward = arenaOrigin == null
                ? worldForward
                : arenaOrigin.InverseTransformDirection(worldForward);
            arenaForward.y = 0f;
            if (arenaForward.sqrMagnitude < 0.0001f) return 0f;
            return Mathf.Atan2(arenaForward.x, arenaForward.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Projects a target's arena-space position onto normalized [-1, 1] radar coordinates
        /// relative to the local player's position and heading (player-up radar).
        /// </summary>
        public static Vector2 ProjectToPlayerRadar(
            Vector3 selfArenaPos,
            float selfArenaYawDeg,
            Vector3 targetArenaPos,
            float radarRangeMeters,
            out bool clampedToEdge)
        {
            Vector3 delta = targetArenaPos - selfArenaPos;
            Vector2 flatDelta = new Vector2(delta.x, delta.z);

            float rad = selfArenaYawDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            // Rotate into player's local forward = +Y, right = +X frame
            Vector2 rotated = new Vector2(
                flatDelta.x * cos - flatDelta.y * sin,
                flatDelta.x * sin + flatDelta.y * cos
            );

            Vector2 normalized = rotated / Mathf.Max(1f, radarRangeMeters);
            float mag = normalized.magnitude;
            if (mag > 0.94f)
            {
                normalized = (normalized / mag) * 0.94f;
                clampedToEdge = true;
            }
            else
            {
                clampedToEdge = false;
            }

            return normalized;
        }

        /// <summary>
        /// Projects an arena-space point onto an origin-centered full tactical map [-1, 1].
        /// </summary>
        public static Vector2 ProjectToArenaMap(Vector3 arenaPos, float arenaRadiusMeters)
        {
            float r = Mathf.Max(1f, arenaRadiusMeters);
            Vector2 norm = new Vector2(arenaPos.x / r, arenaPos.z / r);
            if (norm.magnitude > 0.96f)
            {
                norm = norm.normalized * 0.96f;
            }
            return norm;
        }
    }
}
