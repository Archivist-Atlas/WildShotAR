using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Builds a 100% 3D, 360-degree enclosed realistic French Lakeside Marsh (Étang) environment
    /// faithfully recreating Env_Lake.jpg with ZERO background image and ZERO out-of-bounds cutoff:
    /// - Reuses the exact 360° Atmospheric Sky Dome + ultra-slow drifting clouds!
    /// - Animated physically-inspired 3D Water Surface (ARFPS/RealisticLakeWater) with 4-octave wind ripples,
    ///   Schlick Fresnel reflections of sky/clouds/trees, depth-based shallow translucency, sun glitter path & shoreline foam!
    /// - Rustic weathered wooden fishing dock beneath the player extending over the shallow water.
    /// - ~95 swaying 3D Reeds & Cattails emerging straight out of the shallow marsh banks + floating 3D Lily Pads!
    /// - Poly Haven CC0 3D marsh grass, ferns, mossy shoreline boulders, wildflowers, shrubs & ~115 mixed 3D trees on 360°!
    /// </summary>
    [Serializable]
    public struct RealisticLakeAssetPack
    {
        [Header("Sky, Water & Terrain Materials")]
        public Material skyDomeMaterial;
        public Material lakeWaterMaterial;
        public Material lakeGroundMaterial;

        [Header("Dock, Reeds, Lily Pads & Vegetation Materials")]
        public Material dockWoodMaterial;
        public Material reedsCattailsMaterial;
        public Material lilyPadMaterial;
        public Material oakBarkMaterial;
        public Material oakFoliageMaterial;
        public Material firBarkMaterial;
        public Material firFoliageMaterial;
        public Material grassMediumMaterial;
        public Material fernMaterial;
        public Material shrubMaterial;
        public Material rockMossMaterial;
        public Material flowerYellowMaterial;

        [Header("3D Models (OBJ & Poly Haven FBX)")]
        public GameObject woodenDockObj;
        public GameObject reedsClusterObj;
        public GameObject lilyPadClusterObj;
        public GameObject oakTreeObj;
        public GameObject poplarTreeObj;
        public GameObject firTallObj;
        public GameObject spruceDenseObj;
        public GameObject grassMediumFbx;
        public GameObject fernFbx;
        public GameObject shrubFbx;
        public GameObject rockMossFbx;
        public GameObject flowerYellowFbx;
    }

    public static class RealisticLakeBuilder
    {
        public const float WaterLevelY = 0.0f;
        public const float PlayerEyeHeightY = 2.02f; // Standing on weathered wooden dock (deckY = 0.42 + eye 1.60)

        private struct MeshVariant
        {
            public Mesh Mesh;
            public Vector3 LocalCenterBottom;
            public float Height;
            public Quaternion CorrectionRot;
        }

        public static GameObject BuildFull3DLake(
            Transform parent,
            RealisticLakeAssetPack assets,
            List<Transform> swayingPlants,
            out Transform skyDomeTransform)
        {
            GameObject root = new GameObject("Realistic3DLake_Root");
            root.transform.SetParent(parent, false);

            // 1. Exact same 360° Atmospheric Sky Dome + Slow Drifting Clouds!
            skyDomeTransform = CreateSkyDome(root.transform, assets.skyDomeMaterial);

            // 2. Sculpted 260m x 260m Lake Basin & 360° Enclosing Wooded Hills
            CreateLakeBasinTerrain(root.transform, assets.lakeGroundMaterial);

            // 3. High-Resolution Animated 3D Lake Water Mesh (vertex-color encoded exact depth!)
            CreateRealisticWaterSurface(root.transform, assets.lakeWaterMaterial);

            // 4. Rustic Weathered Wooden Pier Dock extending out over the shallow pond edge
            SpawnWoodenDock(root.transform, assets);

            System.Random rng = new System.Random(20260919);

            // 5. Swaying 3D Marsh Reeds & Cattails emerging right out of the left, right & far shallow banks!
            SpawnMarshReedsAndCattails(root.transform, assets, swayingPlants, rng);

            // 6. Floating 3D Water Lily Pads resting on calm shallow coves near the reeds!
            SpawnFloatingLilyPads(root.transform, assets, rng);

            // 7. Poly Haven CC0 3D Shoreline Grass, Ferns, Mossy Rocks, Wildflowers & Lakeside Bushes
            var grassVars = ExtractMeshVariants(assets.grassMediumFbx);
            var fernVars = ExtractMeshVariants(assets.fernFbx);
            var shrubVars = ExtractMeshVariants(assets.shrubFbx);
            var rockVars = ExtractMeshVariants(assets.rockMossFbx);
            var flowerVars = ExtractMeshVariants(assets.flowerYellowFbx);

            SpawnShorelineScatter(root.transform, "ShoreRocks", rockVars, assets.rockMossMaterial,
                count: 22, minH: 0.35f, maxH: 1.05f, minGroundY: -0.25f, maxGroundY: 1.2f, maxDist: 44f, sink: 0.14f, swayList: null, rng: rng);
            SpawnShorelineScatter(root.transform, "MarshGrass", grassVars, assets.grassMediumMaterial,
                count: 95, minH: 0.38f, maxH: 0.72f, minGroundY: -0.08f, maxGroundY: 1.6f, maxDist: 42f, sink: 0.04f, swayList: swayingPlants, rng: rng);
            SpawnShorelineScatter(root.transform, "ShoreFerns", fernVars, assets.fernMaterial,
                count: 42, minH: 0.45f, maxH: 0.85f, minGroundY: 0.15f, maxGroundY: 2.2f, maxDist: 38f, sink: 0.05f, swayList: swayingPlants, rng: rng);
            SpawnShorelineScatter(root.transform, "ShoreWildflowers", flowerVars, assets.flowerYellowMaterial,
                count: 34, minH: 0.24f, maxH: 0.44f, minGroundY: 0.10f, maxGroundY: 1.5f, maxDist: 28f, sink: 0.03f, swayList: null, rng: rng);
            SpawnShorelineScatter(root.transform, "LakesideShrubs", shrubVars, assets.shrubMaterial,
                count: 46, minH: 1.25f, maxH: 2.50f, minGroundY: 0.25f, maxGroundY: 4.5f, maxDist: 78f, sink: 0.12f, swayList: null, rng: rng);

            // 8. 360° Lush Mixed Woodland Shoreline (Hero Oaks + Poplars + Alpine Firs framing Left, Right & Far Shore!)
            SpawnLakesideWoodlandTrees(root.transform, assets, rng);

            Debug.Log("[RealisticLakeBuilder] Built full 360° 3D Realistic Lake (Animated Fresnel Water, Dock, Reeds, Cattails, Lily Pads & Wooded Shores).");
            return root;
        }

        /// <summary>
        /// Deterministic Lake Basin + Surrounding 360° Wooded Hills elevation:
        /// - Natural organic pond centered around (0, +34) spanning ~86m wide x 68m deep, waterLevel = 0.0m.
        /// - Foreground left & right marsh peninsulas curve gently around z = 4..18m (just like Env_Lake.jpg!).
        /// - Gentle grassy bank behind dock (z < -2m) rising smoothly into 360° encircling wooded hills!
        /// </summary>
        public static float SampleTerrainHeight(float x, float z)
        {
            // Organic distorted distance from pond center (0, 34)
            float px = x / 42.0f;
            float pz = (z - 34.0f) / 33.5f;
            float angle = Mathf.Atan2(px, pz);
            float coveNoise = (Mathf.PerlinNoise(x * 0.045f + 14.2f, z * 0.045f + 29.8f) - 0.5f) * 0.34f;
            float coveWave = Mathf.Sin(angle * 3.0f + 0.6f) * 0.08f + Mathf.Cos(angle * 5.0f - 0.4f) * 0.06f;

            // Pull left & right foreground reed marsh peninsulas subtly inward around z = 5..17m (framing the water like Env_Lake.jpg!)
            float fgPeninsula = 0.22f * Mathf.Exp(-((z - 10.5f) * (z - 10.5f)) / 75f) *
                                (1.0f - Mathf.Exp(-(x * x) / 95f));

            float basinNorm = Mathf.Sqrt(px * px + pz * pz) + coveNoise + coveWave + fgPeninsula;

            // Smooth underwater depression (basinNorm < 1.0 -> submerged lakebed down to -2.6m!)
            float pondDepth = 0f;
            if (basinNorm < 1.15f)
            {
                float tIn = Mathf.Clamp01((1.05f - basinNorm) / 1.05f);
                pondDepth = -2.65f * Mathf.Pow(tIn, 1.35f);
            }

            // Gently rising shoreline banks & 360° enclosing wooded hills outside the pond
            float shoreRise = Mathf.SmoothStep(0.92f, 1.45f, basinNorm) * 1.45f;
            float rOrigin = Mathf.Sqrt(x * x + z * z);
            float rolling = (Mathf.PerlinNoise(x * 0.022f + 71.1f, z * 0.022f + 43.7f) - 0.5f) * 3.6f * Mathf.SmoothStep(0.95f, 1.35f, basinNorm);
            float outerHills = Mathf.Pow(Mathf.Clamp01((rOrigin - 58f) / 76f), 1.55f) * 20f;

            // Keep distant front valley vista gently undulating so sky & sunlit hills glow across the water
            float viewAngleDeg = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
            float frontVistaDip = 1.0f - 0.38f * Mathf.Exp(-(viewAngleDeg * viewAngleDeg) / (38f * 38f));

            // Keep shallow gentle drop right under the dock (x in -3..3, z in -4..+3)
            float dockChannel = Mathf.Exp(-(x * x) / 28f) * Mathf.Exp(-((z - 2.0f) * (z - 2.0f)) / 24f);
            float h = pondDepth + shoreRise + rolling + outerHills * frontVistaDip - dockChannel * 0.85f;
            return h;
        }

        private static Transform CreateSkyDome(Transform parent, Material skyMat)
        {
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SkyDome_360_Clouds";
            dome.transform.SetParent(parent, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * 420f;
            UnityEngine.Object.Destroy(dome.GetComponent<Collider>());

            MeshRenderer mr = dome.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return dome.transform;
        }

        private static void CreateLakeBasinTerrain(Transform parent, Material groundMat)
        {
            GameObject terrainGo = new GameObject("LakeBasinTerrain_3D");
            terrainGo.transform.SetParent(parent, false);

            const int grid = 84;
            const float worldSize = 260f;
            float half = worldSize * 0.5f;

            int vCount = (grid + 1) * (grid + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] colors = new Color[vCount];
            int[] tris = new int[grid * grid * 6];

            for (int gz = 0; gz <= grid; gz++)
            {
                float vz = gz / (float)grid;
                float z = vz * worldSize - half;

                for (int gx = 0; gx <= grid; gx++)
                {
                    float vx = gx / (float)grid;
                    float x = vx * worldSize - half;
                    float y = SampleTerrainHeight(x, z);

                    int idx = gz * (grid + 1) + gx;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(vx, vz);

                    // Vertex Color for RealisticFieldsGround shader reused cleanly:
                    // G = muddy/pebbly submerged lakebed & wet marsh edge (y < +0.35m)
                    // R = golden marsh sedge / dry reeds grass band along shoreline (y in 0.2..1.6m)
                    // Base = lush green lakeside meadow & wooded hills
                    float mudMask = 1.0f - Mathf.SmoothStep(-0.15f, 0.45f, y);
                    float sedgeNoise = Mathf.PerlinNoise(x * 0.08f + 5f, z * 0.08f + 19f);
                    float sedgeMask = Mathf.SmoothStep(0.05f, 0.55f, y) * (1.0f - Mathf.SmoothStep(0.9f, 2.4f, y)) * Mathf.Lerp(0.35f, 0.95f, sedgeNoise);
                    float ao = y < 0f ? Mathf.Lerp(0.45f, 0.85f, Mathf.Clamp01((y + 2.4f) / 2.4f)) : Mathf.Lerp(1.0f, 0.78f, Mathf.Clamp01((Mathf.Sqrt(x * x + z * z) - 55f) / 65f));

                    colors[idx] = new Color(sedgeMask, mudMask, ao, 1f);
                }
            }

            int ti = 0;
            for (int gz = 0; gz < grid; gz++)
            {
                for (int gx = 0; gx < grid; gx++)
                {
                    int bl = gz * (grid + 1) + gx;
                    int br = bl + 1;
                    int tl = bl + (grid + 1);
                    int tr = tl + 1;

                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "RealisticLakeBasinMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            terrainGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = terrainGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = groundMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void CreateRealisticWaterSurface(Transform parent, Material waterMat)
        {
            GameObject waterGo = new GameObject("RealisticLakeWater_3D");
            waterGo.transform.SetParent(parent, false);

            // High-res vertex grid covering entire pond & slightly tucking under marsh banks (-62..+62 X, -16..+90 Z)
            const int gxCount = 80;
            const int gzCount = 72;
            const float xMin = -64f, xMax = 64f;
            const float zMin = -18f, zMax = 92f;

            int vCount = (gxCount + 1) * (gzCount + 1);
            Vector3[] verts = new Vector3[vCount];
            Color[] colors = new Color[vCount];
            int[] tris = new int[gxCount * gzCount * 6];

            for (int gz = 0; gz <= gzCount; gz++)
            {
                float tz = gz / (float)gzCount;
                float z = Mathf.Lerp(zMin, zMax, tz);
                for (int gx = 0; gx <= gxCount; gx++)
                {
                    float tx = gx / (float)gxCount;
                    float x = Mathf.Lerp(xMin, xMax, tx);

                    int idx = gz * (gxCount + 1) + gx;
                    verts[idx] = new Vector3(x, WaterLevelY, z);

                    // Bake EXACT analytical pond depth into Vertex Color R for realistic shallow transparency & foam!
                    float bedY = SampleTerrainHeight(x, z);
                    float depthMeters = Mathf.Max(0f, WaterLevelY - bedY);
                    float normDepth = Mathf.Clamp01(depthMeters / 2.4f);
                    colors[idx] = new Color(normDepth, 1f, 0f, 1f);
                }
            }

            int ti = 0;
            for (int gz = 0; gz < gzCount; gz++)
            {
                for (int gx = 0; gx < gxCount; gx++)
                {
                    int bl = gz * (gxCount + 1) + gx;
                    int br = bl + 1;
                    int tl = bl + (gxCount + 1);
                    int tr = tl + 1;

                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "RealisticLakeWaterMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            waterGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = waterGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void SpawnWoodenDock(Transform parent, RealisticLakeAssetPack assets)
        {
            if (assets.woodenDockObj == null) return;
            GameObject dock = UnityEngine.Object.Instantiate(assets.woodenDockObj, parent, false);
            dock.name = "Hero_WoodenDock";
            dock.transform.position = Vector3.zero;
            dock.transform.rotation = Quaternion.identity;

            foreach (MeshRenderer mr in dock.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (assets.dockWoodMaterial != null) mr.sharedMaterial = assets.dockWoodMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static void SpawnMarshReedsAndCattails(
            Transform parent,
            RealisticLakeAssetPack assets,
            List<Transform> swayingPlants,
            System.Random rng)
        {
            if (assets.reedsClusterObj == null || assets.reedsCattailsMaterial == null) return;
            GameObject root = new GameObject("MarshReedsAndCattails_3D");
            root.transform.SetParent(parent, false);

            // 1. Iconic Dense Foreground Left & Right Reed/Cattail Beds framing the dock & water (just like Env_Lake.jpg!)
            int placed = 0;
            for (int attempt = 0; attempt < 420 && placed < 56; attempt++)
            {
                float side = (attempt % 2 == 0) ? -1f : 1f;
                float x = side * Range(rng, 2.4f, 18.5f);
                float z = Range(rng, 1.5f, 18.5f);

                // Keep central open water channel directly ahead of the dock unobstructed!
                if (Mathf.Abs(x) < 2.8f + z * 0.24f) continue;

                float bedY = SampleTerrainHeight(x, z);
                if (bedY < -0.58f || bedY > 0.85f) continue;

                SpawnReedClump(root.transform, $"FgReeds_{placed}", assets, x, bedY, z, Range(rng, 0.85f, 1.28f), swayingPlants, rng, allowSway: true);
                placed++;
            }

            // 2. Surrounding 360° Shoreline Marsh Reed Fringe around the entire pond perimeter!
            int shorePlaced = 0;
            for (int attempt = 0; attempt < 500 && shorePlaced < 54; attempt++)
            {
                float ang = Range(rng, 0f, 2f * Mathf.PI);
                float x = Mathf.Sin(ang) * Range(rng, 22f, 54f);
                float z = 34f + Mathf.Cos(ang) * Range(rng, 18f, 44f);
                if (z < 12f && Mathf.Abs(x) < 6f) continue;

                float bedY = SampleTerrainHeight(x, z);
                if (bedY < -0.45f || bedY > 0.70f) continue;

                SpawnReedClump(root.transform, $"ShoreReeds_{shorePlaced}", assets, x, bedY, z, Range(rng, 0.95f, 1.48f), swayingPlants, rng, allowSway: false);
                shorePlaced++;
            }
        }

        private static void SpawnReedClump(
            Transform parent,
            string name,
            RealisticLakeAssetPack assets,
            float x,
            float bedY,
            float z,
            float scale,
            List<Transform> swayingPlants,
            System.Random rng,
            bool allowSway)
        {
            // Plant base slightly underwater/in soil so reeds genuinely grow out of the pond!
            float y = Mathf.Min(bedY, WaterLevelY - 0.08f) - 0.06f;
            GameObject go = UnityEngine.Object.Instantiate(assets.reedsClusterObj, parent, false);
            go.name = name;
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = Quaternion.Euler(Range(rng, -4f, 4f), Range(rng, 0f, 360f), Range(rng, -4f, 4f));
            go.transform.localScale = new Vector3(scale, scale * Range(rng, 0.88f, 1.22f), scale);

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.sharedMaterial = assets.reedsCattailsMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            if (allowSway && swayingPlants != null && (rng.Next(2) == 0))
            {
                swayingPlants.Add(go.transform);
            }
        }

        private static void SpawnFloatingLilyPads(Transform parent, RealisticLakeAssetPack assets, System.Random rng)
        {
            if (assets.lilyPadClusterObj == null || assets.lilyPadMaterial == null) return;
            GameObject root = new GameObject("FloatingLilyPads_3D");
            root.transform.SetParent(parent, false);

            int placed = 0;
            for (int attempt = 0; attempt < 360 && placed < 44; attempt++)
            {
                float x = Range(rng, -24f, 24f);
                float z = Range(rng, 2.5f, 28f);
                float bedY = SampleTerrainHeight(x, z);
                // Lily pads float in calm shallow coves (0.14m to 1.35m deep!)
                float depth = WaterLevelY - bedY;
                if (depth < 0.14f || depth > 1.35f) continue;

                GameObject go = UnityEngine.Object.Instantiate(assets.lilyPadClusterObj, root.transform, false);
                go.name = $"LilyPads_{placed}";
                go.transform.position = new Vector3(x, WaterLevelY + 0.015f, z);
                go.transform.rotation = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
                float sc = Range(rng, 0.72f, 1.25f);
                go.transform.localScale = new Vector3(sc, 1f, sc);

                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = assets.lilyPadMaterial;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
                placed++;
            }
        }

        private static void SpawnLakesideWoodlandTrees(Transform parent, RealisticLakeAssetPack assets, System.Random rng)
        {
            GameObject root = new GameObject("LakesideWoodlandTrees_360");
            root.transform.SetParent(parent, false);

            // ==========================================================
            // A. HERO FRAMING TREES ON LEFT & RIGHT BANKS (Matching Env_Lake.jpg!)
            // ==========================================================
            // Left lakeside bank grove (Hero Oak + Pine + Slender Poplar)
            SpawnLakeTree(root.transform, "Hero_LeftLakeOak", assets.oakTreeObj, false, assets, -34f, 28f, 1.25f, 40f);
            SpawnLakeTree(root.transform, "Hero_LeftLakeFir", assets.firTallObj, true, assets, -40f, 36f, 1.15f, 120f);
            SpawnLakeTree(root.transform, "Hero_LeftLakePoplar", assets.poplarTreeObj, false, assets, -29f, 41f, 1.05f, 210f);

            // Right lakeside bank grove (Hero Oak + Tall Fir + Spruce)
            SpawnLakeTree(root.transform, "Hero_RightLakeOak", assets.oakTreeObj, false, assets, 34f, 27f, 1.28f, 175f);
            SpawnLakeTree(root.transform, "Hero_RightLakeFir", assets.firTallObj, true, assets, 41f, 34f, 1.22f, 65f);
            SpawnLakeTree(root.transform, "Hero_RightLakePoplar", assets.poplarTreeObj, false, assets, 27f, 38f, 0.98f, 300f);

            // Back 360° Lakeside Woodland Grove behind the wooden dock (rich 360° scenery when turning around!)
            SpawnLakeTree(root.transform, "Back360_DockOakL", assets.oakTreeObj, false, assets, -16f, -15f, 1.18f, 30f);
            SpawnLakeTree(root.transform, "Back360_DockOakR", assets.oakTreeObj, false, assets,  16f, -14f, 1.22f, 210f);
            SpawnLakeTree(root.transform, "Back360_DockFirL", assets.firTallObj, true, assets, -24f, -24f, 1.15f, 95f);
            SpawnLakeTree(root.transform, "Back360_DockFirR", assets.firTallObj, true, assets,  24f, -23f, 1.20f, 145f);
            SpawnLakeTree(root.transform, "Back360_DockPoplar", assets.poplarTreeObj, false, assets, -7f, -28f, 1.08f, 40f);
            SpawnLakeTree(root.transform, "Back360_DockSpruce", assets.spruceDenseObj, true, assets, 9f, -26f, 1.12f, 260f);
            SpawnLakeTree(root.transform, "Back360_DockBackOak", assets.oakTreeObj, false, assets, 0f, -36f, 1.32f, 180f);

            // ==========================================================
            // B. DENSE 360° WOODLAND SHORELINE & FAR HILLS (Seals 100% of horizon!)
            // ==========================================================
            int placed = 0;
            for (int i = 0; i < 165 && placed < 112; i++)
            {
                float ang = (2f * Mathf.PI * i / 165f) + Range(rng, -0.04f, 0.04f);
                // Place two rings around the pond center (0, 34) + behind the dock so 360° is completely lush!
                bool outerRing = (i % 2 == 0);
                float rx = outerRing ? Range(rng, 58f, 92f) : Range(rng, 44f, 62f);
                float rz = outerRing ? Range(rng, 52f, 84f) : Range(rng, 38f, 56f);

                float x = Mathf.Sin(ang) * rx;
                float z = 26f + Mathf.Cos(ang) * rz;

                // Ensure trees stand ONLY on solid dry land above water (y > +0.55m) and never block the dock!
                if (z > -8f && z < 8f && Mathf.Abs(x) < 10f) continue;
                float groundY = SampleTerrainHeight(x, z);
                if (groundY < 0.55f) continue;

                int roll = rng.Next(100);
                GameObject prefab;
                bool isConifer = false;
                if (roll < 52 && assets.oakTreeObj != null)
                {
                    prefab = assets.oakTreeObj;
                }
                else if (roll < 72 && assets.poplarTreeObj != null)
                {
                    prefab = assets.poplarTreeObj;
                }
                else if (roll < 88 && assets.firTallObj != null)
                {
                    prefab = assets.firTallObj;
                    isConifer = true;
                }
                else
                {
                    prefab = assets.spruceDenseObj ?? assets.oakTreeObj;
                    isConifer = assets.spruceDenseObj != null;
                }

                float scale = outerRing ? Range(rng, 1.15f, 1.75f) : Range(rng, 0.92f, 1.38f);
                SpawnLakeTree(root.transform, $"LakeTree_{placed}", prefab, isConifer, assets, x, z, scale, Range(rng, 0f, 360f));
                placed++;
            }
        }

        private static void SpawnLakeTree(
            Transform parent,
            string name,
            GameObject prefab,
            bool isConifer,
            RealisticLakeAssetPack assets,
            float x,
            float z,
            float scale,
            float yawDeg)
        {
            if (prefab == null) return;
            float y = SampleTerrainHeight(x, z) - 0.35f;

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one * scale;

            Material bark = isConifer ? assets.firBarkMaterial : assets.oakBarkMaterial;
            Material foliage = isConifer ? assets.firFoliageMaterial : assets.oakFoliageMaterial;

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                string n = mr.gameObject.name;
                if (n.Contains("Trunk") || n.Contains("Bark"))
                {
                    if (bark != null) mr.sharedMaterial = bark;
                }
                else
                {
                    if (foliage != null) mr.sharedMaterial = foliage;
                }
            }
        }

        private static void SpawnShorelineScatter(
            Transform parent,
            string groupName,
            List<MeshVariant> variants,
            Material mat,
            int count,
            float minH,
            float maxH,
            float minGroundY,
            float maxGroundY,
            float maxDist,
            float sink,
            List<Transform> swayList,
            System.Random rng)
        {
            if (variants == null || variants.Count == 0 || mat == null) return;
            GameObject container = new GameObject(groupName);
            container.transform.SetParent(parent, false);

            int placed = 0;
            for (int attempt = 0; attempt < count * 9 && placed < count; attempt++)
            {
                float angle = Range(rng, 0f, 2f * Mathf.PI);
                float r = Range(rng, 3.2f, maxDist);
                float x = Mathf.Sin(angle) * r;
                float z = Mathf.Cos(angle) * r;

                // Keep dock deck clear of grass/rocks
                if (Mathf.Abs(x) < 2.2f && z > -4.6f && z < 3.0f) continue;

                float groundY = SampleTerrainHeight(x, z);
                if (groundY < minGroundY || groundY > maxGroundY) continue;

                MeshVariant v = variants[placed % variants.Count];
                float targetH = Range(rng, minH, maxH);
                float scale = targetH / Mathf.Max(0.001f, v.Height);

                GameObject pivot = new GameObject($"{groupName}_{placed}");
                pivot.transform.SetParent(container.transform, false);
                pivot.transform.position = new Vector3(x, groundY - sink, z);
                pivot.transform.rotation = Quaternion.FromToRotation(Vector3.up, SampleTerrainNormal(x, z)) * Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);

                GameObject meshGo = new GameObject("Mesh");
                meshGo.transform.SetParent(pivot.transform, false);
                meshGo.transform.localScale = Vector3.one * scale;
                meshGo.transform.localRotation = v.CorrectionRot;
                meshGo.transform.localPosition = -v.LocalCenterBottom * scale;
                meshGo.AddComponent<MeshFilter>().sharedMesh = v.Mesh;
                MeshRenderer mr = meshGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                if (swayList != null && r < 18f && (placed % 2 == 0))
                {
                    swayList.Add(pivot.transform);
                }
                placed++;
            }
        }

        private static List<MeshVariant> ExtractMeshVariants(GameObject fbxPrefab)
        {
            List<MeshVariant> list = new List<MeshVariant>();
            if (fbxPrefab == null) return list;

            MeshFilter[] filters = fbxPrefab.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh m = filters[i].sharedMesh;
                if (m == null || m.vertexCount < 3) continue;

                Quaternion localRot = filters[i].transform.localRotation;
                Vector3 localScale = filters[i].transform.lossyScale;

                Bounds b = m.bounds;
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            corner = localRot * Vector3.Scale(corner, localScale);
                            min = Vector3.Min(min, corner);
                            max = Vector3.Max(max, corner);
                        }
                    }
                }

                float height = Mathf.Max(0.001f, max.y - min.y);
                Vector3 centerBottom = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);

                list.Add(new MeshVariant
                {
                    Mesh = m,
                    LocalCenterBottom = centerBottom,
                    Height = height,
                    CorrectionRot = localRot
                });
            }

            return list;
        }

        private static Vector3 SampleTerrainNormal(float x, float z)
        {
            const float eps = 0.50f;
            float hL = SampleTerrainHeight(x - eps, z);
            float hR = SampleTerrainHeight(x + eps, z);
            float hD = SampleTerrainHeight(x, z - eps);
            float hU = SampleTerrainHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
