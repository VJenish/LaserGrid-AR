using LaserGridAR.AR;
using LaserGridAR.Core;
using UnityEngine;

namespace LaserGridAR.Visuals
{
    /// <summary>
    /// Generates clean, lit 3D sci-fi viewmodels (hands + modular gun + Gunsmith attachments),
    /// flying AR drones, 4 Boss silhouettes, and the post-match 3D Podium stage.
    /// </summary>
    public static class ProceduralModelFactory
    {
        public static GameObject CreateFirstPersonWeaponWithHands(
            WeaponDefinition weapon,
            WeaponLoadoutConfig config,
            out Transform muzzlePoint,
            out Light muzzleFlashLight,
            out LineRenderer tacticalLaserLine)
        {
            var root = new GameObject($"VM_{weapon.Id}");
            var skin = WeaponCatalog.GetCosmetic(config.SkinId);

            Material bodyMat = CreateLitMaterial(skin.PrimaryColor, 0.55f);
            Material accentMat = CreateLitMaterial(skin.SecondaryColor, 0.8f, true);
            Material gloveMat = CreateLitMaterial(new Color(0.12f, 0.14f, 0.17f), 0.25f);
            Material sleeveMat = CreateLitMaterial(new Color(0.18f, 0.24f, 0.32f), 0.2f);

            // Virtual right forearm & gloved grip hand
            var forearm = CreatePart(PrimitiveType.Cube, root.transform, "RightForearm", new Vector3(0.06f, -0.09f, -0.22f), new Vector3(0.065f, 0.06f, 0.30f), sleeveMat);
            forearm.transform.localRotation = Quaternion.Euler(14f, -10f, 0f);
            CreatePart(PrimitiveType.Cube, root.transform, "RightHand", new Vector3(0f, -0.045f, -0.05f), new Vector3(0.052f, 0.065f, 0.075f), gloveMat);

            float barrelLen = weapon.Class switch
            {
                WeaponClass.Sniper => 0.48f,
                WeaponClass.HeavyLauncher => 0.42f,
                WeaponClass.AssaultRifle => 0.34f,
                WeaponClass.SMG => 0.24f,
                _ => 0.18f
            };
            float bodyWidth = weapon.Class == WeaponClass.HeavyLauncher ? 0.09f : 0.052f;

            // Receiver + Barrel + Grip + Magazine
            CreatePart(PrimitiveType.Cube, root.transform, "Receiver", new Vector3(0f, 0.01f, 0.04f), new Vector3(bodyWidth, 0.075f, 0.24f), bodyMat);
            CreatePart(PrimitiveType.Cylinder, root.transform, "Barrel", new Vector3(0f, 0.025f, 0.15f + barrelLen * 0.5f),
                new Vector3(bodyWidth * 0.55f, barrelLen * 0.5f, bodyWidth * 0.55f), bodyMat, Quaternion.Euler(90f, 0f, 0f));
            CreatePart(PrimitiveType.Cube, root.transform, "Grip", new Vector3(0f, -0.055f, -0.03f), new Vector3(0.038f, 0.095f, 0.048f), gloveMat, Quaternion.Euler(14f, 0f, 0f));
            CreatePart(PrimitiveType.Cube, root.transform, "EnergyMag", new Vector3(0f, -0.075f, 0.07f), new Vector3(0.032f, 0.10f, 0.042f), accentMat, Quaternion.Euler(-8f, 0f, 0f));

            // Glowing rail strip
            CreatePart(PrimitiveType.Cube, root.transform, "RailGlow", new Vector3(0f, 0.05f, 0.06f), new Vector3(0.016f, 0.008f, 0.20f), accentMat);

            // Gunsmith: Optic attachment
            if (!string.IsNullOrEmpty(config.OpticId))
            {
                var optic = WeaponCatalog.GetAttachment(config.OpticId);
                CreatePart(PrimitiveType.Cube, root.transform, "OpticFrame", new Vector3(0f, 0.072f, 0.02f), new Vector3(0.036f, 0.036f, 0.065f), bodyMat);
                CreatePart(PrimitiveType.Sphere, root.transform, "OpticDot", new Vector3(0f, 0.074f, 0.02f), Vector3.one * 0.008f,
                    CreateLitMaterial(optic.Id.Contains("holo") ? Color.cyan : Color.red, 0.9f, true));
            }

            // Gunsmith: Grip attachment
            if (!string.IsNullOrEmpty(config.GripId))
            {
                CreatePart(PrimitiveType.Cube, root.transform, "Foregrip", new Vector3(0f, -0.048f, 0.16f), new Vector3(0.03f, 0.075f, 0.032f), accentMat);
            }

            // Gunsmith: Barrel attachment
            float muzzleZ = 0.16f + barrelLen;
            if (!string.IsNullOrEmpty(config.BarrelId))
            {
                CreatePart(PrimitiveType.Cylinder, root.transform, "BarrelMod", new Vector3(0f, 0.025f, muzzleZ + 0.035f),
                    new Vector3(0.038f, 0.05f, 0.038f), accentMat, Quaternion.Euler(90f, 0f, 0f));
                muzzleZ += 0.08f;
            }

            // Gunsmith: Charm
            if (!string.IsNullOrEmpty(config.CharmId))
            {
                var charm = WeaponCatalog.GetCosmetic(config.CharmId);
                CreatePart(PrimitiveType.Cube, root.transform, "Charm", new Vector3(-0.034f, -0.01f, 0.03f), Vector3.one * 0.022f,
                    CreateLitMaterial(charm.PrimaryColor, 0.9f, true), Quaternion.Euler(25f, 35f, 15f));
            }

            // Muzzle & Flash Light
            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.025f, muzzleZ);
            muzzlePoint = muzzleGo.transform;

            muzzleFlashLight = muzzleGo.AddComponent<Light>();
            muzzleFlashLight.type = LightType.Point;
            muzzleFlashLight.range = 3.5f;
            muzzleFlashLight.intensity = 4f;
            muzzleFlashLight.color = accentMat.color;
            muzzleFlashLight.enabled = false;

            // Gunsmith: Tactical Laser
            tacticalLaserLine = null;
            if (!string.IsNullOrEmpty(config.LaserId))
            {
                var laserGo = new GameObject("TacticalLaser");
                laserGo.transform.SetParent(root.transform, false);
                tacticalLaserLine = laserGo.AddComponent<LineRenderer>();
                tacticalLaserLine.positionCount = 2;
                tacticalLaserLine.startWidth = 0.004f;
                tacticalLaserLine.endWidth = 0.002f;
                tacticalLaserLine.material = new Material(Shader.Find("Sprites/Default"));
                Color laserCol = config.LaserId.Contains("overclock") ? new Color(1f, 0.2f, 0.4f, 0.65f) : new Color(0.15f, 1f, 0.35f, 0.65f);
                tacticalLaserLine.startColor = laserCol;
                tacticalLaserLine.endColor = laserCol;
            }

            // Gunsmith: Tactical Flashlight
            if (!string.IsNullOrEmpty(config.FlashlightId))
            {
                var spotGo = new GameObject("FlashlightSpot");
                spotGo.transform.SetParent(root.transform, false);
                spotGo.transform.localPosition = new Vector3(0.035f, 0.01f, 0.16f);
                var spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 16f;
                spot.spotAngle = 42f;
                spot.intensity = 3.2f;
            }

            return root;
        }

        public static void BuildDroneVisuals(
            GameObject root,
            DroneArchetype type,
            bool isBoss,
            BossArchetype bossType,
            MonoBehaviour owner)
        {
            float scale = isBoss ? 2.1f : (type == DroneArchetype.Bomber ? 1.25f : 0.9f);
            Color coreColor = isBoss
                ? (bossType == BossArchetype.AegisTitan ? Color.cyan
                    : bossType == BossArchetype.VortexPhantom ? new Color(0.75f, 0.2f, 1f)
                    : bossType == BossArchetype.InfernoSiege ? new Color(1f, 0.3f, 0.1f)
                    : new Color(1f, 0.85f, 0.2f))
                : (type == DroneArchetype.Sniper ? new Color(1f, 0.2f, 0.6f)
                    : type == DroneArchetype.Bomber ? new Color(1f, 0.45f, 0.1f)
                    : new Color(0.15f, 0.9f, 1f));

            Material hullMat = CreateLitMaterial(new Color(0.14f, 0.17f, 0.22f), 0.65f);
            Material eyeMat = CreateLitMaterial(coreColor, 0.95f, true);

            // Crit Core (Head HitZone)
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "DroneCritCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = Vector3.one * (0.28f * scale);
            core.GetComponent<Renderer>().material = eyeMat;
            var coreZone = core.AddComponent<HitZoneCollider>();
            coreZone.ZoneType = HitZoneType.Head;
            coreZone.TargetOwner = owner;

            // Armored Chassis Wing Ring (Body HitZone)
            var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wing.name = "DroneChassis";
            wing.transform.SetParent(root.transform, false);
            wing.transform.localScale = new Vector3(0.68f * scale, 0.12f * scale, 0.32f * scale);
            wing.GetComponent<Renderer>().material = hullMat;
            var bodyZone = wing.AddComponent<HitZoneCollider>();
            bodyZone.ZoneType = HitZoneType.Body;
            bodyZone.TargetOwner = owner;

            if (isBoss)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                crown.name = "BossHaloRing";
                crown.transform.SetParent(root.transform, false);
                crown.transform.localPosition = new Vector3(0f, 0.36f * scale, 0f);
                crown.transform.localScale = new Vector3(0.75f * scale, 0.03f, 0.75f * scale);
                crown.GetComponent<Renderer>().material = eyeMat;
                Object.Destroy(crown.GetComponent<Collider>());
            }
        }

        public static GameObject CreatePostMatchPodium(Vector3 worldPos, Quaternion rot)
        {
            var stage = new GameObject("PostMatch3DPodium");
            stage.transform.SetPositionAndRotation(worldPos, rot);

            CreatePodiumColumn(stage.transform, "Rank1_Gold", Vector3.zero, 0.95f, new Color(1f, 0.82f, 0.18f));
            CreatePodiumColumn(stage.transform, "Rank2_Silver", new Vector3(-0.75f, 0f, 0f), 0.65f, new Color(0.75f, 0.82f, 0.9f));
            CreatePodiumColumn(stage.transform, "Rank3_Bronze", new Vector3(0.75f, 0f, 0f), 0.45f, new Color(0.85f, 0.48f, 0.22f));
            return stage;
        }

        private static void CreatePodiumColumn(Transform parent, string name, Vector3 pos, float height, Color color)
        {
            var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            col.name = name;
            col.transform.SetParent(parent, false);
            col.transform.localScale = new Vector3(0.55f, height * 0.5f, 0.55f);
            col.transform.localPosition = pos + new Vector3(0f, height * 0.5f, 0f);
            col.GetComponent<Renderer>().material = CreateLitMaterial(color, 0.7f);
            Object.Destroy(col.GetComponent<Collider>());

            var trophy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trophy.transform.SetParent(parent, false);
            trophy.transform.localScale = Vector3.one * 0.22f;
            trophy.transform.localPosition = pos + new Vector3(0f, height + 0.24f, 0f);
            trophy.transform.localRotation = Quaternion.Euler(25f, 45f, 25f);
            trophy.GetComponent<Renderer>().material = CreateLitMaterial(color, 0.9f, true);
            Object.Destroy(trophy.GetComponent<Collider>());
        }

        private static GameObject CreatePart(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 scale,
            Material mat,
            Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().material = mat;
            return go;
        }

        private static Material CreateLitMaterial(Color col, float smoothness, bool emissive = false)
        {
            Shader s = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(s);
            mat.color = col;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * 1.4f);
            }
            return mat;
        }
    }
}
