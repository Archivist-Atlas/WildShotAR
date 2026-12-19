using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.ZombieDefense
{
    /// <summary>
    /// Dedicated 100% FLAT (y = 0.00m) Apocalyptic City 3D world for Zombies 360°
    /// inspired by Resident Evil 2 / The Walking Dead.
    /// - ZERO hills or uneven slopes so zombies ALWAYS stand flat on asphalt.
    /// - ZERO colliders on scenery meshes so bullets never snag on cars/buildings.
    /// - Open 11.5m radius central intersection leaving generous room for 4.0m radius 6DoF walking.
    /// </summary>
    public static class ApocalypticCityBuilder
    {
        public static void BuildApocalypticCity(
            Transform root,
            out Transform skyDomeTransform,
            List<Light> animatedPoliceLights,
            List<Renderer> animatedPoliceBeacons)
        {
            animatedPoliceLights?.Clear();
            animatedPoliceBeacons?.Clear();

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            // 1. Stormy apocalyptic dusk sky dome
            skyDomeTransform = BuildApocalypticSkyDome(root, unlitShader);

            // 2. 100% FLAT cracked asphalt crossroads ground plane (y = 0.00m exact!)
            Texture2D asphaltTex = CreateCrackedAsphaltTexture(1024);
            Material asphaltMat = CreateTexturedLitMat(litShader, asphaltTex, new Color(0.76f, 0.76f, 0.80f, 1f), 0.04f, 0.22f);
            GameObject ground = CreateNoCol(PrimitiveType.Plane, "FlatAsphaltGround", root,
                new Vector3(0f, 0.00f, 0f), new Vector3(14f, 1f, 14f), Vector3.zero, asphaltMat);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            ground.GetComponent<MeshRenderer>().receiveShadows = true;

            // Shared materials
            Material concreteMat = CreateLitMat(litShader, new Color(0.32f, 0.31f, 0.33f, 1f), 0.04f, 0.20f);
            Material concreteDarkMat = CreateLitMat(litShader, new Color(0.20f, 0.19f, 0.22f, 1f), 0.05f, 0.18f);
            Material brickMat = CreateLitMat(litShader, new Color(0.36f, 0.23f, 0.20f, 1f), 0.02f, 0.16f);
            Material sidewalkMat = CreateLitMat(litShader, new Color(0.42f, 0.41f, 0.43f, 1f), 0.03f, 0.18f);
            Material rustMat = CreateLitMat(litShader, new Color(0.34f, 0.17f, 0.11f, 1f), 0.45f, 0.28f);
            Material glassDarkMat = CreateLitMat(litShader, new Color(0.08f, 0.10f, 0.14f, 1f), 0.65f, 0.78f);
            Material windowAmberMat = CreateEmissiveMat(litShader, new Color(0.95f, 0.62f, 0.24f, 1f), new Color(1.0f, 0.56f, 0.16f, 1f) * 1.4f);
            Material windowDeadMat = CreateLitMat(litShader, new Color(0.11f, 0.12f, 0.15f, 1f), 0.35f, 0.45f);
            Material tireMat = CreateLitMat(litShader, new Color(0.07f, 0.07f, 0.08f, 1f), 0.05f, 0.15f);
            Material steelMat = CreateLitMat(litShader, new Color(0.28f, 0.30f, 0.34f, 1f), 0.72f, 0.48f);
            Material hazardYellowMat = CreateLitMat(litShader, new Color(0.90f, 0.68f, 0.12f, 1f), 0.05f, 0.28f);
            Material hazardBlackMat = CreateLitMat(litShader, new Color(0.10f, 0.10f, 0.11f, 1f), 0.05f, 0.22f);
            Material sandbagMat = CreateLitMat(litShader, new Color(0.50f, 0.43f, 0.31f, 1f), 0.01f, 0.12f);
            Material barrelMat = CreateLitMat(litShader, new Color(0.24f, 0.20f, 0.18f, 1f), 0.55f, 0.30f);
            Material emberMat = CreateEmissiveMat(litShader, new Color(1.0f, 0.46f, 0.08f, 1f), new Color(1.0f, 0.38f, 0.04f, 1f) * 3.0f);
            Material lampGlowMat = CreateEmissiveMat(litShader, new Color(1.0f, 0.80f, 0.46f, 1f), new Color(1.0f, 0.74f, 0.32f, 1f) * 2.8f);
            Material policeBodyMat = CreateLitMat(litShader, new Color(0.12f, 0.14f, 0.18f, 1f), 0.48f, 0.62f);
            Material policeWhiteMat = CreateLitMat(litShader, new Color(0.82f, 0.84f, 0.86f, 1f), 0.30f, 0.58f);
            Material taxiYellowMat = CreateLitMat(litShader, new Color(0.80f, 0.60f, 0.12f, 1f), 0.35f, 0.44f);
            Material sedanRedMat = CreateLitMat(litShader, new Color(0.46f, 0.16f, 0.15f, 1f), 0.40f, 0.42f);
            Material sedanTealMat = CreateLitMat(litShader, new Color(0.20f, 0.31f, 0.33f, 1f), 0.38f, 0.38f);
            Material vanWhiteMat = CreateLitMat(litShader, new Color(0.62f, 0.60f, 0.56f, 1f), 0.25f, 0.34f);

            // 3. Corner sidewalks beyond the 4 main open avenues (leaving N/S/E/W crossroads completely flat!)
            float[] sx = { -22f, 22f, -22f, 22f };
            float[] sz = { 22f, 22f, -22f, -22f };
            for (int i = 0; i < 4; i++)
            {
                CreateNoCol(PrimitiveType.Cube, $"CornerSidewalk_{i}", root,
                    new Vector3(sx[i], 0.08f, sz[i]), new Vector3(22f, 0.16f, 22f), Vector3.zero, sidewalkMat);
            }

            // 4. 360° Ruined Multi-Story City Buildings surrounding the intersection
            BuildRuinedSkyline(root, concreteMat, concreteDarkMat, brickMat, windowAmberMat, windowDeadMat, unlitShader);

            // 5. Abandoned Cars & Police Cruiser around outer ring (radius 12.2m..20m; center 11.5m wide open!)
            BuildPoliceCruiser(root, new Vector3(-7.4f, 0f, 13.0f), 32f, policeBodyMat, policeWhiteMat, glassDarkMat, tireMat, steelMat, unlitShader, animatedPoliceLights, animatedPoliceBeacons);
            BuildAbandonedCar(root, "Sedan_Red", new Vector3(8.2f, 0f, 13.2f), -128f, sedanRedMat, glassDarkMat, tireMat, steelMat, false);
            BuildAbandonedCar(root, "Taxi_Yellow", new Vector3(13.8f, 0f, -6.2f), 74f, taxiYellowMat, glassDarkMat, tireMat, steelMat, false);
            BuildAbandonedCar(root, "Sedan_Teal", new Vector3(-13.6f, 0f, -7.2f), 112f, sedanTealMat, glassDarkMat, tireMat, steelMat, false);
            BuildAbandonedCar(root, "Wreck_Rust", new Vector3(6.8f, 0f, -14.2f), -24f, rustMat, glassDarkMat, tireMat, steelMat, false);
            BuildAbandonedCar(root, "Van_White", new Vector3(-6.2f, 0f, -15.2f), 18f, vanWhiteMat, glassDarkMat, tireMat, steelMat, true);
            BuildAbandonedCar(root, "Sedan_Dark", new Vector3(14.8f, 0f, 5.8f), -82f, concreteDarkMat, glassDarkMat, tireMat, steelMat, false);
            BuildAbandonedCar(root, "Sedan_Rust2", new Vector3(-15.0f, 0f, 4.6f), 64f, rustMat, glassDarkMat, tireMat, steelMat, false);

            // 6. Quarantine barricades, sandbags, flickering streetlights & burning barrels
            BuildBarricade(root, new Vector3(-3.8f, 0f, 12.2f), 14f, hazardYellowMat, hazardBlackMat, steelMat);
            BuildBarricade(root, new Vector3(12.2f, 0f, 1.8f), 84f, hazardYellowMat, hazardBlackMat, steelMat);
            BuildBarricade(root, new Vector3(-12.5f, 0f, -2.5f), -78f, hazardYellowMat, hazardBlackMat, steelMat);
            BuildBarricade(root, new Vector3(3.4f, 0f, -12.6f), 165f, hazardYellowMat, hazardBlackMat, steelMat);

            BuildSandbagWall(root, new Vector3(-6.2f, 0f, 9.8f), 28f, sandbagMat);
            BuildSandbagWall(root, new Vector3(9.8f, 0f, -4.6f), -68f, sandbagMat);

            Vector3[] barrelPositions =
            {
                new Vector3(-9.6f, 0f, 10.2f),
                new Vector3(10.6f, 0f, 9.8f),
                new Vector3(11.4f, 0f, -10.8f),
                new Vector3(-10.8f, 0f, -11.0f),
                new Vector3(1.8f, 0f, -16.8f)
            };
            for (int i = 0; i < barrelPositions.Length; i++)
            {
                BuildBurningBarrel(root, barrelPositions[i], barrelMat, emberMat, i < 3);
            }

            Vector3[] lampPositions =
            {
                new Vector3(-11.4f, 0f, 11.4f),
                new Vector3(11.4f, 0f, 11.4f),
                new Vector3(11.4f, 0f, -11.4f),
                new Vector3(-11.4f, 0f, -11.4f)
            };
            float[] lampAngles = { 135f, -135f, -45f, 45f };
            for (int i = 0; i < lampPositions.Length; i++)
            {
                BuildStreetlight(root, lampPositions[i], lampAngles[i], steelMat, lampGlowMat, i == 0 || i == 2);
            }

            // 7. Painted center hazard circle faintly marking the spacious 4.0m radius safe combat zone
            Material ringMat = new Material(unlitShader);
            SetUnlitColor(ringMat, new Color(0.88f, 0.56f, 0.14f, 0.22f));
            BuildGroundZoneRing(root, 4.0f, ringMat);
        }

        private static Transform BuildApocalypticSkyDome(Transform root, Shader unlitShader)
        {
            GameObject sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "ApocalypticSkyDome";
            sky.transform.SetParent(root, false);
            sky.transform.localScale = Vector3.one * 380f;
            Object.Destroy(sky.GetComponent<Collider>());

            // Invert winding so normals face inward
            MeshFilter mf = sky.GetComponent<MeshFilter>();
            Mesh m = Object.Instantiate(mf.sharedMesh);
            int[] tris = m.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                int tmp = tris[i];
                tris[i] = tris[i + 1];
                tris[i + 1] = tmp;
            }
            m.triangles = tris;
            m.RecalculateNormals();
            mf.sharedMesh = m;

            Texture2D tex = CreateStormyDuskSkyTexture(512, 256);
            Material skyMat = new Material(unlitShader);
            if (skyMat.HasProperty("_BaseMap")) skyMat.SetTexture("_BaseMap", tex);
            if (skyMat.HasProperty("_MainTex")) skyMat.SetTexture("_MainTex", tex);
            if (skyMat.HasProperty("_BaseColor")) skyMat.SetColor("_BaseColor", Color.white);
            else if (skyMat.HasProperty("_Color")) skyMat.SetColor("_Color", Color.white);

            MeshRenderer mr = sky.GetComponent<MeshRenderer>();
            mr.sharedMaterial = skyMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return sky.transform;
        }

        private static void BuildRuinedSkyline(
            Transform root,
            Material concreteMat,
            Material concreteDarkMat,
            Material brickMat,
            Material windowAmberMat,
            Material windowDeadMat,
            Shader unlitShader)
        {
            // Corner foreground hero buildings + outer ring skyline
            (Vector3 pos, Vector3 size, float yaw, Material mat, string sign, Color signColor)[] buildings =
            {
                (new Vector3(-22f, 0f, 22f), new Vector3(13f, 18f, 13f), 0f, concreteMat, "POLICE", new Color(0.28f, 0.72f, 1.0f)),
                (new Vector3(22f, 0f, 22f), new Vector3(14f, 24f, 12f), 0f, brickMat, "HOTEL", new Color(1.0f, 0.36f, 0.22f)),
                (new Vector3(22f, 0f, -22f), new Vector3(13f, 16f, 13f), 0f, concreteDarkMat, "PHARMACY", new Color(0.28f, 0.95f, 0.56f)),
                (new Vector3(-22f, 0f, -22f), new Vector3(14f, 21f, 14f), 0f, brickMat, "QUARANTINE", new Color(1.0f, 0.74f, 0.16f)),
                // Far street-end silhouettes closing all 4 avenue sightlines
                (new Vector3(-11f, 0f, 42f), new Vector3(14f, 28f, 10f), 0f, concreteDarkMat, null, Color.white),
                (new Vector3(9f, 0f, 44f), new Vector3(15f, 22f, 10f), 4f, concreteMat, null, Color.white),
                (new Vector3(44f, 0f, 8f), new Vector3(12f, 26f, 16f), 0f, concreteDarkMat, null, Color.white),
                (new Vector3(44f, 0f, -10f), new Vector3(12f, 19f, 14f), -3f, brickMat, null, Color.white),
                (new Vector3(8f, 0f, -44f), new Vector3(15f, 27f, 10f), 0f, concreteMat, null, Color.white),
                (new Vector3(-12f, 0f, -42f), new Vector3(14f, 20f, 10f), 0f, concreteDarkMat, null, Color.white),
                (new Vector3(-44f, 0f, -8f), new Vector3(12f, 25f, 15f), 0f, concreteMat, null, Color.white),
                (new Vector3(-44f, 0f, 10f), new Vector3(12f, 21f, 15f), 0f, brickMat, null, Color.white)
            };

            for (int i = 0; i < buildings.Length; i++)
            {
                var b = buildings[i];
                GameObject go = new GameObject($"RuinedBuilding_{i}");
                go.transform.SetParent(root, false);
                go.transform.position = b.pos;
                go.transform.rotation = Quaternion.Euler(0f, b.yaw, 0f);

                CreateNoCol(PrimitiveType.Cube, "Body", go.transform,
                    new Vector3(0f, b.size.y * 0.5f, 0f), b.size, Vector3.zero, b.mat);
                // Rooftop parapet trim
                CreateNoCol(PrimitiveType.Cube, "RoofTrim", go.transform,
                    new Vector3(0f, b.size.y + 0.35f, 0f), new Vector3(b.size.x + 0.5f, 0.7f, b.size.z + 0.5f), Vector3.zero, concreteDarkMat);

                // Lit & broken windows facing the intersection
                int floors = Mathf.Max(2, Mathf.FloorToInt(b.size.y / 3.4f));
                for (int f = 1; f < floors; f++)
                {
                    float wy = f * 3.1f + 0.8f;
                    for (int wx = -1; wx <= 1; wx++)
                    {
                        bool lit = ((i * 7 + f * 3 + wx + 10) % 5) == 0;
                        Material wm = lit ? windowAmberMat : windowDeadMat;
                        float offsetZ = b.pos.z > 0 ? -(b.size.z * 0.5f + 0.06f) : (b.size.z * 0.5f + 0.06f);
                        float offsetX = b.pos.x > 0 ? -(b.size.x * 0.5f + 0.06f) : (b.size.x * 0.5f + 0.06f);

                        CreateNoCol(PrimitiveType.Cube, $"WinZ_{f}_{wx}", go.transform,
                            new Vector3(wx * (b.size.x * 0.27f), wy, offsetZ), new Vector3(1.5f, 1.8f, 0.08f), Vector3.zero, wm);
                        CreateNoCol(PrimitiveType.Cube, $"WinX_{f}_{wx}", go.transform,
                            new Vector3(offsetX, wy, wx * (b.size.z * 0.27f)), new Vector3(0.08f, 1.8f, 1.5f), Vector3.zero, wm);
                    }
                }

                // Weathered neon facade sign facing center intersection
                if (!string.IsNullOrEmpty(b.sign))
                {
                    GameObject signGo = new GameObject($"Sign_{b.sign}");
                    signGo.transform.SetParent(go.transform, false);
                    Vector3 toCenter = -b.pos;
                    toCenter.y = 0f;
                    Vector3 n = toCenter.normalized;
                    signGo.transform.localPosition = new Vector3(n.x * (b.size.x * 0.58f), 5.6f, n.z * (b.size.z * 0.58f));
                    signGo.transform.rotation = Quaternion.LookRotation(-n, Vector3.up);

                    Material signBg = new Material(unlitShader);
                    SetUnlitColor(signBg, new Color(0.06f, 0.06f, 0.08f, 1f));
                    CreateNoCol(PrimitiveType.Cube, "Back", signGo.transform, new Vector3(0f, 0f, 0.10f), new Vector3(5.6f, 1.35f, 0.18f), Vector3.zero, signBg);

                    TextMeshPro tmp = signGo.AddComponent<TextMeshPro>();
                    tmp.text = b.sign;
                    tmp.fontSize = 8.5f;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = b.signColor;
                    tmp.rectTransform.sizeDelta = new Vector2(5.4f, 1.2f);
                }
            }
        }

        private static void BuildPoliceCruiser(
            Transform root,
            Vector3 pos,
            float yawDeg,
            Material bodyMat,
            Material whiteMat,
            Material glassMat,
            Material tireMat,
            Material steelMat,
            Shader unlitShader,
            List<Light> policeLights,
            List<Renderer> policeBeacons)
        {
            GameObject car = BuildAbandonedCar(root, "PoliceCruiser", pos, yawDeg, bodyMat, glassMat, tireMat, steelMat, false);
            // Classic white police doors / roof panel
            CreateNoCol(PrimitiveType.Cube, "PoliceDoors", car.transform, new Vector3(0f, 0.72f, 0.05f), new Vector3(1.94f, 0.58f, 1.65f), Vector3.zero, whiteMat);
            CreateNoCol(PrimitiveType.Cube, "PoliceRoof", car.transform, new Vector3(0f, 1.48f, -0.05f), new Vector3(1.62f, 0.08f, 1.82f), Vector3.zero, whiteMat);

            // Lightbar base + red/blue strobe beacons
            CreateNoCol(PrimitiveType.Cube, "LightbarBase", car.transform, new Vector3(0f, 1.56f, -0.05f), new Vector3(1.22f, 0.09f, 0.24f), Vector3.zero, steelMat);
            Material redMat = new Material(unlitShader);
            SetUnlitColor(redMat, new Color(1.0f, 0.12f, 0.10f, 1f));
            Material blueMat = new Material(unlitShader);
            SetUnlitColor(blueMat, new Color(0.12f, 0.45f, 1.0f, 1f));

            GameObject redBeacon = CreateNoCol(PrimitiveType.Cube, "BeaconRed", car.transform, new Vector3(-0.34f, 1.63f, -0.05f), new Vector3(0.42f, 0.12f, 0.20f), Vector3.zero, redMat);
            GameObject blueBeacon = CreateNoCol(PrimitiveType.Cube, "BeaconBlue", car.transform, new Vector3(0.34f, 1.63f, -0.05f), new Vector3(0.42f, 0.12f, 0.20f), Vector3.zero, blueMat);

            GameObject lRedGo = new GameObject("PoliceLightRed");
            lRedGo.transform.SetParent(redBeacon.transform, false);
            Light lRed = lRedGo.AddComponent<Light>();
            lRed.type = LightType.Point;
            lRed.color = new Color(1.0f, 0.18f, 0.14f);
            lRed.range = 10f;
            lRed.intensity = 2.6f;

            GameObject lBlueGo = new GameObject("PoliceLightBlue");
            lBlueGo.transform.SetParent(blueBeacon.transform, false);
            Light lBlue = lBlueGo.AddComponent<Light>();
            lBlue.type = LightType.Point;
            lBlue.color = new Color(0.16f, 0.50f, 1.0f);
            lBlue.range = 10f;
            lBlue.intensity = 2.6f;

            policeBeacons?.Add(redBeacon.GetComponent<Renderer>());
            policeBeacons?.Add(blueBeacon.GetComponent<Renderer>());
            policeLights?.Add(lRed);
            policeLights?.Add(lBlue);
        }

        private static GameObject BuildAbandonedCar(
            Transform root,
            string name,
            Vector3 pos,
            float yawDeg,
            Material bodyMat,
            Material glassMat,
            Material tireMat,
            Material steelMat,
            bool isVan)
        {
            GameObject car = new GameObject(name);
            car.transform.SetParent(root, false);
            car.transform.position = pos;
            car.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float len = isVan ? 4.8f : 4.25f;
            float bodyH = isVan ? 0.92f : 0.62f;
            float cabH = isVan ? 1.02f : 0.62f;
            float cabLen = isVan ? 3.45f : 2.10f;
            float cabZ = isVan ? -0.35f : -0.15f;

            CreateNoCol(PrimitiveType.Cube, "Chassis", car.transform, new Vector3(0f, 0.36f + bodyH * 0.5f, 0f), new Vector3(1.90f, bodyH, len), Vector3.zero, bodyMat);
            CreateNoCol(PrimitiveType.Cube, "Cabin", car.transform, new Vector3(0f, 0.36f + bodyH + cabH * 0.45f, cabZ), new Vector3(1.66f, cabH, cabLen), Vector3.zero, bodyMat);
            CreateNoCol(PrimitiveType.Cube, "Glass", car.transform, new Vector3(0f, 0.36f + bodyH + cabH * 0.42f, cabZ), new Vector3(1.70f, cabH * 0.62f, cabLen * 0.86f), Vector3.zero, glassMat);
            CreateNoCol(PrimitiveType.Cube, "BumperF", car.transform, new Vector3(0f, 0.42f, len * 0.5f + 0.06f), new Vector3(1.94f, 0.22f, 0.16f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "BumperB", car.transform, new Vector3(0f, 0.42f, -len * 0.5f - 0.06f), new Vector3(1.94f, 0.22f, 0.16f), Vector3.zero, steelMat);

            float[] wx = { -0.92f, 0.92f };
            float[] wz = { len * 0.31f, -len * 0.31f };
            foreach (float x in wx)
            {
                foreach (float z in wz)
                {
                    CreateNoCol(PrimitiveType.Cylinder, "Wheel", car.transform, new Vector3(x, 0.36f, z), new Vector3(0.72f, 0.14f, 0.72f), new Vector3(0f, 0f, 90f), tireMat);
                }
            }
            return car;
        }

        private static void BuildBarricade(Transform root, Vector3 pos, float yawDeg, Material yellowMat, Material blackMat, Material steelMat)
        {
            GameObject b = new GameObject("QuarantineBarricade");
            b.transform.SetParent(root, false);
            b.transform.position = pos;
            b.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateNoCol(PrimitiveType.Cube, "LegL", b.transform, new Vector3(-0.95f, 0.52f, 0f), new Vector3(0.10f, 1.04f, 0.52f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "LegR", b.transform, new Vector3(0.95f, 0.52f, 0f), new Vector3(0.10f, 1.04f, 0.52f), Vector3.zero, steelMat);
            for (int s = -2; s <= 2; s++)
            {
                CreateNoCol(PrimitiveType.Cube, $"Stripe_{s}", b.transform, new Vector3(s * 0.44f, 0.88f, 0f), new Vector3(0.44f, 0.28f, 0.10f), Vector3.zero, s % 2 == 0 ? yellowMat : blackMat);
            }
        }

        private static void BuildSandbagWall(Transform root, Vector3 pos, float yawDeg, Material sandbagMat)
        {
            GameObject wall = new GameObject("SandbagWall");
            wall.transform.SetParent(root, false);
            wall.transform.position = pos;
            wall.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            for (int row = 0; row < 2; row++)
            {
                for (int col = -2; col <= 2; col++)
                {
                    CreateNoCol(PrimitiveType.Capsule, $"Bag_{row}_{col}", wall.transform,
                        new Vector3(col * 0.58f + (row * 0.22f), 0.18f + row * 0.26f, 0f),
                        new Vector3(0.32f, 0.34f, 0.42f), new Vector3(0f, 0f, 90f), sandbagMat);
                }
            }
        }

        private static void BuildBurningBarrel(Transform root, Vector3 pos, Material barrelMat, Material emberMat, bool withPointLight)
        {
            GameObject b = new GameObject("BurningBarrel");
            b.transform.SetParent(root, false);
            b.transform.position = pos;
            CreateNoCol(PrimitiveType.Cylinder, "Drum", b.transform, new Vector3(0f, 0.46f, 0f), new Vector3(0.62f, 0.46f, 0.62f), Vector3.zero, barrelMat);
            CreateNoCol(PrimitiveType.Sphere, "EmberCore", b.transform, new Vector3(0f, 0.96f, 0f), new Vector3(0.44f, 0.40f, 0.44f), Vector3.zero, emberMat);
            CreateNoCol(PrimitiveType.Cube, "FlameTip", b.transform, new Vector3(0f, 1.18f, 0f), new Vector3(0.24f, 0.38f, 0.24f), new Vector3(0f, 45f, 0f), emberMat);

            if (withPointLight)
            {
                GameObject lGo = new GameObject("FireLight");
                lGo.transform.SetParent(b.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 1.45f, 0f);
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.52f, 0.14f);
                l.range = 12f;
                l.intensity = 2.4f;
            }
        }

        private static void BuildStreetlight(Transform root, Vector3 pos, float yawDeg, Material steelMat, Material lampGlowMat, bool lit)
        {
            GameObject lp = new GameObject("Streetlight");
            lp.transform.SetParent(root, false);
            lp.transform.position = pos;
            lp.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateNoCol(PrimitiveType.Cylinder, "Pole", lp.transform, new Vector3(0f, 3.2f, 0f), new Vector3(0.18f, 3.2f, 0.18f), Vector3.zero, steelMat);
            CreateNoCol(PrimitiveType.Cube, "Arm", lp.transform, new Vector3(0f, 6.2f, 0.95f), new Vector3(0.14f, 0.14f, 2.0f), Vector3.zero, steelMat);
            if (lit)
            {
                CreateNoCol(PrimitiveType.Cube, "Bulb", lp.transform, new Vector3(0f, 6.08f, 1.75f), new Vector3(0.38f, 0.10f, 0.72f), Vector3.zero, lampGlowMat);
                GameObject lGo = new GameObject("LampLight");
                lGo.transform.SetParent(lp.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 5.8f, 1.75f);
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.78f, 0.44f);
                l.range = 16f;
                l.intensity = 2.2f;
            }
        }

        private static void BuildGroundZoneRing(Transform root, float radius, Material mat)
        {
            int segs = 40;
            for (int i = 0; i < segs; i++)
            {
                if (i % 2 == 1) continue; // clean dashed perimeter
                float a = (float)i / segs * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Sin(a) * radius, 0.012f, Mathf.Cos(a) * radius);
                CreateNoCol(PrimitiveType.Cube, $"WalkZoneDash_{i}", root, p, new Vector3(0.42f, 0.01f, 0.08f),
                    new Vector3(0f, a * Mathf.Rad2Deg, 0f), mat);
            }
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

        private static Material CreateLitMat(Shader shader, Color col, float metallic, float smoothness)
        {
            Material m = new Material(shader) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material CreateTexturedLitMat(Shader shader, Texture2D tex, Color col, float metallic, float smoothness)
        {
            Material m = CreateLitMat(shader, col, metallic, smoothness);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            return m;
        }

        private static Material CreateEmissiveMat(Shader shader, Color col, Color emission)
        {
            Material m = CreateLitMat(shader, col, 0f, 0.5f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        private static void SetUnlitColor(Material m, Color col)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        }

        private static Texture2D CreateCrackedAsphaltTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float dx = Mathf.Abs(u - 0.5f);
                    float dy = Mathf.Abs(v - 0.5f);

                    float grain = Mathf.PerlinNoise(u * 90f, v * 90f) * 0.10f + Mathf.PerlinNoise(u * 24f, v * 24f) * 0.08f;
                    float baseV = 0.16f + grain;
                    float r = baseV, g = baseV * 0.99f, b = baseV * 1.04f;

                    // Crosswalk bars along the 4 edges of the central intersection
                    bool inNorthSouthCross = (dy > 0.09f && dy < 0.125f) && dx < 0.075f && ((Mathf.FloorToInt(u * 96f) % 2) == 0);
                    bool inEastWestCross = (dx > 0.09f && dx < 0.125f) && dy < 0.075f && ((Mathf.FloorToInt(v * 96f) % 2) == 0);
                    if (inNorthSouthCross || inEastWestCross)
                    {
                        float wear = Mathf.PerlinNoise(u * 48f, v * 48f);
                        if (wear > 0.28f) { r = 0.72f; g = 0.70f; b = 0.64f; }
                    }

                    // Double faded yellow avenue centerlines outside intersection
                    bool nsLine = dy > 0.135f && (Mathf.Abs(dx - 0.005f) < 0.0022f);
                    bool ewLine = dx > 0.135f && (Mathf.Abs(dy - 0.005f) < 0.0022f);
                    if (nsLine || ewLine)
                    {
                        r = 0.76f; g = 0.56f; b = 0.14f;
                    }

                    pixels[y * size + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private static Texture2D CreateStormyDuskSkyTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[w * h];
            Color zenith = new Color(0.06f, 0.07f, 0.13f, 1f);
            Color midSky = new Color(0.18f, 0.13f, 0.19f, 1f);
            Color horizonFire = new Color(0.46f, 0.21f, 0.14f, 1f);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                float t = Mathf.Clamp01((v - 0.45f) * 2.1f);
                Color grad = v < 0.52f
                    ? Color.Lerp(horizonFire, midSky, Mathf.Clamp01((v - 0.40f) / 0.18f))
                    : Color.Lerp(midSky, zenith, Mathf.Clamp01(t));
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float cloud = Mathf.PerlinNoise(u * 10f + 1.3f, v * 8f + 0.7f);
                    float fireGlow = Mathf.Exp(-Mathf.Pow((v - 0.48f) * 9f, 2f)) * Mathf.PerlinNoise(u * 6f, 2.5f) * 0.28f;
                    Color c = grad * (0.78f + cloud * 0.42f) + new Color(fireGlow, fireGlow * 0.45f, fireGlow * 0.12f, 0f);
                    c.a = 1f;
                    pixels[y * w + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false);
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }
    }
}
