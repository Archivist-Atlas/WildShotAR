using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.ShootingRange
{
    /// <summary>
    /// Builds a realistic enclosed tactical 3D indoor Shooting Range ("Stand de Tir"):
    /// - Dark rubberized lane floor (y = 0.00m) with painted distance stripes at 5M, 10M, 25M, 50M.
    /// - Concrete side walls lined with dark acoustic baffle panels & yellow/black safety stripe.
    /// - Wood-grain shooting booth counter, steel privacy dividers, ammo box & ear-muff props.
    /// - Steel ceiling trusses, cool fluorescent light fixtures & downrange illumination.
    /// - Overhead motorized target rail (y = 3.85m) & hanging distance placards at 5M/10M/25M/50M.
    /// - Angled steel/sand bullet-trap backstop berm at z = 56.5m.
    /// - ZERO colliders on all architecture so pure Physics.Raycast hits ONLY the bullseye target!
    /// </summary>
    public static class ShootingRangeBuilder
    {
        public const float LaneLengthMeters = 58.0f;
        public const float CeilingHeightMeters = 4.40f;
        public const float RailY = 3.85f;
        public const float TargetCenterY = 1.60f;
        public const float CloseInspectDistanceMeters = 1.48f;
        public const float CounterTopY = 1.00f;
        public const float CounterCenterZ = 0.98f;

        public static void BuildShootingRange(Transform root, out Transform skyDomeTransform)
        {
            BuildShootingRange(root, out skyDomeTransform, null);
        }

        public static void BuildShootingRange(Transform root, out Transform skyDomeTransform, System.Collections.Generic.List<Material> createdMaterials)
        {
            _createdMats = createdMaterials;
            skyDomeTransform = null;
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material rubberFloorMat = CreateLitMat(litShader, new Color(0.16f, 0.17f, 0.19f, 1f), 0.08f, 0.28f);
            Material concreteWallMat = CreateLitMat(litShader, new Color(0.42f, 0.43f, 0.45f, 1f), 0.03f, 0.20f);
            Material baffleMat = CreateLitMat(litShader, new Color(0.18f, 0.20f, 0.24f, 1f), 0.02f, 0.12f);
            Material ceilingMat = CreateLitMat(litShader, new Color(0.26f, 0.27f, 0.30f, 1f), 0.05f, 0.18f);
            Material steelMat = CreateLitMat(litShader, new Color(0.32f, 0.34f, 0.38f, 1f), 0.80f, 0.56f);
            Material woodMat = CreateLitMat(litShader, new Color(0.44f, 0.28f, 0.15f, 1f), 0.04f, 0.38f);
            Material dividerMat = CreateLitMat(litShader, new Color(0.22f, 0.26f, 0.30f, 1f), 0.12f, 0.26f);
            Material yellowStripeMat = CreateUnlitMat(unlitShader, new Color(0.95f, 0.72f, 0.12f, 1f));
            Material whiteLineMat = CreateUnlitMat(unlitShader, new Color(0.92f, 0.94f, 0.96f, 1f));
            Material redSafetyMat = CreateUnlitMat(unlitShader, new Color(0.92f, 0.16f, 0.12f, 1f));
            Material sandMat = CreateLitMat(litShader, new Color(0.56f, 0.46f, 0.32f, 1f), 0.0f, 0.10f);
            Material lightTubeMat = CreateUnlitMat(unlitShader, new Color(0.94f, 0.98f, 1.0f, 1f));
            Material oliveMat = CreateLitMat(litShader, new Color(0.24f, 0.30f, 0.19f, 1f), 0.25f, 0.30f);

            // 1. Enclosed range shell (floor, ceiling, side walls, rear wall, end wall)
            CreateNoCol(PrimitiveType.Cube, "RangeFloor", root,
                new Vector3(0f, -0.05f, 27.0f), new Vector3(11.0f, 0.10f, 62.0f), Vector3.zero, rubberFloorMat);
            CreateNoCol(PrimitiveType.Cube, "RangeCeiling", root,
                new Vector3(0f, CeilingHeightMeters + 0.05f, 27.0f), new Vector3(11.0f, 0.10f, 62.0f), Vector3.zero, ceilingMat);
            CreateNoCol(PrimitiveType.Cube, "WallLeft", root,
                new Vector3(-5.2f, CeilingHeightMeters * 0.5f, 27.0f), new Vector3(0.25f, CeilingHeightMeters, 62.0f), Vector3.zero, concreteWallMat);
            CreateNoCol(PrimitiveType.Cube, "WallRight", root,
                new Vector3(5.2f, CeilingHeightMeters * 0.5f, 27.0f), new Vector3(0.25f, CeilingHeightMeters, 62.0f), Vector3.zero, concreteWallMat);
            CreateNoCol(PrimitiveType.Cube, "WallRear", root,
                new Vector3(0f, CeilingHeightMeters * 0.5f, -3.8f), new Vector3(11.0f, CeilingHeightMeters, 0.25f), Vector3.zero, concreteWallMat);
            CreateNoCol(PrimitiveType.Cube, "WallEnd", root,
                new Vector3(0f, CeilingHeightMeters * 0.5f, 57.6f), new Vector3(11.0f, CeilingHeightMeters, 0.25f), Vector3.zero, concreteWallMat);

            // Firing line red safety stripe & lane side stripes
            CreateNoCol(PrimitiveType.Cube, "FiringLineRed", root,
                new Vector3(0f, 0.008f, 1.35f), new Vector3(10.0f, 0.01f, 0.12f), Vector3.zero, redSafetyMat);
            CreateNoCol(PrimitiveType.Cube, "LaneBorderLeft", root,
                new Vector3(-1.45f, 0.008f, 28.5f), new Vector3(0.08f, 0.01f, 54.0f), Vector3.zero, whiteLineMat);
            CreateNoCol(PrimitiveType.Cube, "LaneBorderRight", root,
                new Vector3(1.45f, 0.008f, 28.5f), new Vector3(0.08f, 0.01f, 54.0f), Vector3.zero, whiteLineMat);

            // Yellow lower wall safety stripes
            CreateNoCol(PrimitiveType.Cube, "SafetyStripeL", root,
                new Vector3(-5.04f, 0.95f, 27.0f), new Vector3(0.04f, 0.16f, 60.0f), Vector3.zero, yellowStripeMat);
            CreateNoCol(PrimitiveType.Cube, "SafetyStripeR", root,
                new Vector3(5.04f, 0.95f, 27.0f), new Vector3(0.04f, 0.16f, 60.0f), Vector3.zero, yellowStripeMat);

            // 2. Acoustic baffle wall panels + steel ceiling trusses + fluorescent fixtures
            for (float z = 0f; z <= 54f; z += 4.5f)
            {
                CreateNoCol(PrimitiveType.Cube, $"BaffleL_{z}", root,
                    new Vector3(-4.98f, 2.35f, z), new Vector3(0.18f, 2.1f, 2.8f), Vector3.zero, baffleMat);
                CreateNoCol(PrimitiveType.Cube, $"BaffleR_{z}", root,
                    new Vector3(4.98f, 2.35f, z), new Vector3(0.18f, 2.1f, 2.8f), Vector3.zero, baffleMat);
            }

            for (float z = 2f; z <= 54f; z += 6.5f)
            {
                CreateNoCol(PrimitiveType.Cube, $"Truss_{z}", root,
                    new Vector3(0f, CeilingHeightMeters - 0.18f, z), new Vector3(10.3f, 0.22f, 0.20f), Vector3.zero, steelMat);
                CreateNoCol(PrimitiveType.Cube, $"LightBarL_{z}", root,
                    new Vector3(-1.8f, CeilingHeightMeters - 0.34f, z), new Vector3(0.28f, 0.06f, 2.2f), Vector3.zero, lightTubeMat);
                CreateNoCol(PrimitiveType.Cube, $"LightBarR_{z}", root,
                    new Vector3(1.8f, CeilingHeightMeters - 0.34f, z), new Vector3(0.28f, 0.06f, 2.2f), Vector3.zero, lightTubeMat);
            }

            // Bright overhead illumination spaced down the entire 50m lane so targets look razor sharp
            float[] lightZs = { 2.5f, 10f, 25f, 50f };
            for (int i = 0; i < lightZs.Length; i++)
            {
                GameObject lGo = new GameObject($"RangePointLight_{lightZs[i]}m");
                lGo.transform.SetParent(root, false);
                lGo.transform.localPosition = new Vector3(0f, 3.6f, lightZs[i] - 0.8f);
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.96f, 0.98f, 1.0f);
                l.range = i == 0 ? 14f : 20f;
                l.intensity = 3.2f;
            }

            // 3. Distance markers (painted floor bars + crisp overhead hanging placards) at 5M, 10M, 25M, 50M
            int[] distances = { 5, 10, 25, 50 };
            for (int i = 0; i < distances.Length; i++)
            {
                float dz = distances[i];
                CreateNoCol(PrimitiveType.Cube, $"FloorMark_{dz}M", root,
                    new Vector3(0f, 0.010f, dz), new Vector3(3.1f, 0.012f, 0.14f), Vector3.zero, yellowStripeMat);

                BuildDistancePlacard(root, $"{dz}M", new Vector3(-2.15f, 3.22f, dz), steelMat, baffleMat, unlitShader);
                BuildDistancePlacard(root, $"{dz}M", new Vector3(2.15f, 3.22f, dz), steelMat, baffleMat, unlitShader);
            }

            // 4. Overhead motorized target trolley rail (extends right to front edge of counter so target can be retrieved up close!)
            CreateNoCol(PrimitiveType.Cube, "TargetOverheadRail", root,
                new Vector3(0f, RailY, 27.6f), new Vector3(0.14f, 0.12f, 52.8f), Vector3.zero, steelMat);
            for (float z = 2f; z <= 54f; z += 10f)
            {
                CreateNoCol(PrimitiveType.Cube, $"RailHanger_{z}", root,
                    new Vector3(0f, 4.14f, z), new Vector3(0.08f, 0.56f, 0.08f), Vector3.zero, steelMat);
            }

            // 5. Widened shooter booth counter around player (top surface exact y = 1.00m, spacious for 4 weapons + ammo crates!)
            CreateNoCol(PrimitiveType.Cube, "BoothCounterTop", root,
                new Vector3(0f, CounterTopY - 0.04f, CounterCenterZ), new Vector3(3.50f, 0.08f, 0.82f), Vector3.zero, woodMat);
            CreateNoCol(PrimitiveType.Cube, "BoothFrontSkirt", root,
                new Vector3(0f, 0.46f, 1.32f), new Vector3(3.46f, 0.92f, 0.10f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "BoothDividerL", root,
                new Vector3(-1.78f, 1.25f, 0.50f), new Vector3(0.10f, 2.50f, 1.78f), Vector3.zero, dividerMat);
            CreateNoCol(PrimitiveType.Cube, "BoothDividerR", root,
                new Vector3(1.78f, 1.25f, 0.50f), new Vector3(0.10f, 2.50f, 1.78f), Vector3.zero, dividerMat);

            // Realistic textured ammo boxes & ear-muffs neatly arranged along rear rim and corners
            Texture2D tex9mm = Resources.Load<Texture2D>("Props/Tex_AmmoBox_9mm");
            Texture2D tex12G = Resources.Load<Texture2D>("Props/Tex_AmmoBox_12G");
            Texture2D texUzi = Resources.Load<Texture2D>("Props/Tex_AmmoBox_Uzi");
            Texture2D texAk47 = Resources.Load<Texture2D>("Props/Tex_AmmoCrate_AK47");

            Material boxBlueMat = CreateTexturedLitMat(litShader, tex9mm, new Color(0.14f, 0.34f, 0.62f, 1f), 0.06f, 0.30f);
            Material boxRedMat = CreateTexturedLitMat(litShader, tex12G, new Color(0.76f, 0.14f, 0.12f, 1f), 0.06f, 0.28f);
            Material boxUziMat = CreateTexturedLitMat(litShader, texUzi, new Color(0.16f, 0.18f, 0.22f, 1f), 0.14f, 0.32f);
            Material crateAkMat = CreateTexturedLitMat(litShader, texAk47, new Color(0.24f, 0.30f, 0.19f, 1f), 0.38f, 0.34f);
            Material hullRedMat = CreateLitMat(litShader, new Color(0.78f, 0.12f, 0.10f, 1f), 0.08f, 0.45f);
            Material brassMat = CreateLitMat(litShader, new Color(0.92f, 0.72f, 0.22f, 1f), 0.90f, 0.72f);

            // Far-left: Stacked 9mm pistol ammo boxes + upright brass cartridges in tray + ear muffs
            CreateNoCol(PrimitiveType.Cube, "AmmoBox_9mm_Bottom", root,
                new Vector3(-1.46f, CounterTopY + 0.055f, 1.24f), new Vector3(0.22f, 0.11f, 0.14f), new Vector3(0f, 12f, 0f), boxBlueMat);
            CreateNoCol(PrimitiveType.Cube, "AmmoBox_9mm_Top", root,
                new Vector3(-1.45f, CounterTopY + 0.165f, 1.23f), new Vector3(0.22f, 0.11f, 0.14f), new Vector3(0f, 4f, 0f), boxBlueMat);
            CreateNoCol(PrimitiveType.Cube, "BrassTray_9mm", root,
                new Vector3(-1.48f, CounterTopY + 0.012f, 1.03f), new Vector3(0.16f, 0.024f, 0.10f), new Vector3(0f, 6f, 0f), baffleMat);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    CreateNoCol(PrimitiveType.Cylinder, $"Cartridge9mm_{r}_{c}", root,
                        new Vector3(-1.53f + c * 0.032f, CounterTopY + 0.036f, 1.015f + r * 0.030f),
                        new Vector3(0.012f, 0.020f, 0.012f), Vector3.zero, brassMat);
                }
            }
            CreateNoCol(PrimitiveType.Cylinder, "EarMuffL", root,
                new Vector3(-1.54f, CounterTopY + 0.032f, 0.78f), new Vector3(0.095f, 0.028f, 0.095f), new Vector3(90f, 22f, 0f), baffleMat);
            CreateNoCol(PrimitiveType.Cylinder, "EarMuffR", root,
                new Vector3(-1.42f, CounterTopY + 0.032f, 0.74f), new Vector3(0.095f, 0.028f, 0.095f), new Vector3(90f, 22f, 0f), baffleMat);

            // Left-center rear rim: Red 12G shotgun shell box + two-piece realistic red-hull/brass-base shells
            CreateNoCol(PrimitiveType.Cube, "AmmoBox_12G", root,
                new Vector3(-0.74f, CounterTopY + 0.080f, 1.25f), new Vector3(0.26f, 0.16f, 0.16f), new Vector3(0f, -8f, 0f), boxRedMat);
            for (int si = 0; si < 4; si++)
            {
                float sx = -0.54f + si * 0.038f;
                CreateNoCol(PrimitiveType.Cylinder, $"LooseShellBase_{si}", root,
                    new Vector3(sx, CounterTopY + 0.012f, 1.25f), new Vector3(0.024f, 0.012f, 0.024f), Vector3.zero, brassMat);
                CreateNoCol(PrimitiveType.Cylinder, $"LooseShellHull_{si}", root,
                    new Vector3(sx, CounterTopY + 0.044f, 1.25f), new Vector3(0.022f, 0.022f, 0.022f), Vector3.zero, hullRedMat);
            }

            // Right-center rear rim: Textured tactical 9x19mm UZI SMG ammo box
            CreateNoCol(PrimitiveType.Cube, "AmmoBox_Uzi", root,
                new Vector3(0.72f, CounterTopY + 0.080f, 1.25f), new Vector3(0.26f, 0.16f, 0.16f), new Vector3(0f, 10f, 0f), boxUziMat);

            // Far-right: Textured olive military 7.62x39mm AK-47 steel ammo crate + latch, lid & handle
            GameObject crateRoot = new GameObject("AmmoCrate_AK47_Group");
            crateRoot.transform.SetParent(root, false);
            crateRoot.transform.localPosition = new Vector3(1.46f, CounterTopY, 1.20f);
            crateRoot.transform.localRotation = Quaternion.Euler(0f, -15f, 0f);
            CreateNoCol(PrimitiveType.Cube, "CrateBody", crateRoot.transform,
                new Vector3(0f, 0.105f, 0f), new Vector3(0.32f, 0.21f, 0.20f), Vector3.zero, crateAkMat);
            CreateNoCol(PrimitiveType.Cube, "CrateLid", crateRoot.transform,
                new Vector3(0f, 0.216f, 0f), new Vector3(0.338f, 0.024f, 0.218f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "CrateLatchL", crateRoot.transform,
                new Vector3(-0.168f, 0.165f, 0f), new Vector3(0.018f, 0.085f, 0.050f), Vector3.zero, brassMat);
            CreateNoCol(PrimitiveType.Cube, "CrateLatchR", crateRoot.transform,
                new Vector3(0.168f, 0.165f, 0f), new Vector3(0.018f, 0.085f, 0.050f), Vector3.zero, brassMat);
            CreateNoCol(PrimitiveType.Cube, "CrateHandle", crateRoot.transform,
                new Vector3(0f, 0.242f, 0f), new Vector3(0.14f, 0.020f, 0.028f), Vector3.zero, steelMat);

            // 6. Bullet-trap backstop berm & angled steel deflector at z = 56.2m
            CreateNoCol(PrimitiveType.Cube, "BackstopSand", root,
                new Vector3(0f, 0.85f, 56.2f), new Vector3(10.6f, 1.8f, 2.4f), new Vector3(-22f, 0f, 0f), sandMat);
            CreateNoCol(PrimitiveType.Cube, "BackstopSteelPlate", root,
                new Vector3(0f, 2.7f, 56.8f), new Vector3(10.6f, 3.0f, 0.3f), Vector3.zero, baffleMat);
        }

        private static void BuildDistancePlacard(Transform root, string label, Vector3 pos, Material steelMat, Material boardMat, Shader unlitShader)
        {
            GameObject p = new GameObject($"Placard_{label}");
            p.transform.SetParent(root, false);
            p.transform.localPosition = pos;

            CreateNoCol(PrimitiveType.Cube, "Rod", p.transform,
                new Vector3(0f, 0.65f, 0f), new Vector3(0.05f, 1.1f, 0.05f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "Board", p.transform,
                new Vector3(0f, 0f, 0f), new Vector3(1.18f, 0.56f, 0.06f), Vector3.zero, boardMat);

            GameObject textGo = new GameObject("Text");
            textGo.transform.SetParent(p.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.045f);
            textGo.transform.localRotation = Quaternion.identity;

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = label;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.82f, 0.24f, 1f);
            tmp.rectTransform.sizeDelta = new Vector2(1.15f, 0.52f);
        }

        private static GameObject CreateNoCol(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        private static System.Collections.Generic.List<Material> _createdMats;

        private static Material CreateLitMat(Shader shader, Color col, float metallic, float smoothness)
        {
            Material m = new Material(shader) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            _createdMats?.Add(m);
            return m;
        }

        private static Material CreateTexturedLitMat(Shader shader, Texture2D tex, Color fallbackCol, float metallic, float smoothness)
        {
            if (tex == null) return CreateLitMat(shader, fallbackCol, metallic, smoothness);
            Material m = CreateLitMat(shader, Color.white, metallic, smoothness);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            return m;
        }

        private static Material CreateEmissiveMat(Shader shader, Color col, Color emission)
        {
            Material m = CreateLitMat(shader, col, 0f, 0.35f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        private static Material CreateUnlitMat(Shader shader, Color col)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            _createdMats?.Add(m);
            return m;
        }
    }
}
