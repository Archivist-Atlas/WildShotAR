using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Builds a 100% 3D, 360-degree enclosed realistic Alpine Forest environment with ZERO background image
    /// and ZERO out-of-bounds cutoff (looking straight up, left, right, or down shows only sky, clouds, trees & terrain):
    /// - Complete 360° atmospheric sky dome with ultra-slow drifting clouds (ARFPS/RealisticForestSky).
    /// - 240m x 240m sculpted rolling 3D forest clearing surrounded by 360° wooded ridges (ARFPS/RealisticForestGround).
    /// - Real scanned Poly Haven CC0 3D ferns (fern_02), grass clumps (grass_medium_02 & grass_bermuda_01),
    ///   woodland shrubs (shrub_03), and mossy boulders (rock_moss_set_01).
    /// - ~138 photorealistic Poly Haven-textured 3D Fir, Spruce & Scots Pine trees in 3 concentric 360° belts.
    /// </summary>
    [Serializable]
    public struct RealisticForestAssetPack
    {
        [Header("Materials (Pre-built by Editor Builder)")]
        public Material skyDomeMaterial;
        public Material groundMaterial;
        public Material firBarkMaterial;
        public Material firFoliageMaterial;
        public Material pineBarkMaterial;
        public Material pineFoliageMaterial;
        public Material fernMaterial;
        public Material grassMediumMaterial;
        public Material grassBermudaMaterial;
        public Material shrubMaterial;
        public Material rockMossMaterial;

        [Header("3D Tree Models (OBJ)")]
        public GameObject treeAlpineFirTall;
        public GameObject treeSpruceDense;
        public GameObject treeScotsPine;

        [Header("Poly Haven CC0 3D Ground Foliage & Rock Models (FBX)")]
        public GameObject fernFbx;
        public GameObject grassMediumFbx;
        public GameObject grassBermudaFbx;
        public GameObject shrubFbx;
        public GameObject rockMossFbx;
    }

    public static class RealisticForestBuilder
    {
        private struct MeshVariant
        {
            public Mesh Mesh;
            public Vector3 LocalCenterBottom;
            public float Height;
            public Quaternion CorrectionRot;
        }

        public static GameObject BuildFull3DForest(
            Transform parent,
            RealisticForestAssetPack assets,
            List<Transform> swayingPlants,
            out Transform skyDomeTransform)
        {
            GameObject root = new GameObject("Realistic3DForest_Root");
            root.transform.SetParent(parent, false);

            // 1. Complete 360° Atmospheric Sky Dome + Slow Drifting Clouds (radius 220m, never clips!)
            skyDomeTransform = CreateSkyDome(root.transform, assets.skyDomeMaterial);

            // 2. Sculpted 240m x 240m 3D Rolling Forest Clearing & 360° Enclosing Wooded Hills
            CreateForestTerrain(root.transform, assets.groundMaterial);

            // 3. Extract individual child mesh variants from Poly Haven multi-variant FBX assets
            var fernVariants = ExtractMeshVariants(assets.fernFbx);
            var grassMedVariants = ExtractMeshVariants(assets.grassMediumFbx);
            var grassBermVariants = ExtractMeshVariants(assets.grassBermudaFbx);
            var shrubVariants = ExtractMeshVariants(assets.shrubFbx);
            var rockVariants = ExtractMeshVariants(assets.rockMossFbx);

            System.Random rng = new System.Random(20261218);

            // 4. Real Scanned Mossy Forest Rocks (nested in soil at r = 5.5..26m)
            SpawnGroundScatter(
                root.transform, "ForestRocks", rockVariants, assets.rockMossMaterial,
                count: 18, minRadius: 5.5f, maxRadius: 26f,
                minHeightMeters: 0.45f, maxHeightMeters: 1.25f,
                sinkMeters: 0.14f, alignToSlope: true, swayList: null, rng: rng);

            // 5. Real Scanned Poly Haven 3D Forest Ferns (Fougères! r = 3.2..24m)
            SpawnGroundScatter(
                root.transform, "ForestFerns", fernVariants, assets.fernMaterial,
                count: 72, minRadius: 3.2f, maxRadius: 24f,
                minHeightMeters: 0.50f, maxHeightMeters: 0.95f,
                sinkMeters: 0.05f, alignToSlope: true, swayList: swayingPlants, rng: rng);

            // 6. Real Scanned Poly Haven 3D Grass Tufts (Herbes! carpeting the clearing r = 2.0..23m)
            SpawnGroundScatter(
                root.transform, "ClearingGrass_Tall", grassMedVariants, assets.grassMediumMaterial,
                count: 95, minRadius: 2.2f, maxRadius: 23f,
                minHeightMeters: 0.32f, maxHeightMeters: 0.62f,
                sinkMeters: 0.04f, alignToSlope: true, swayList: swayingPlants, rng: rng);

            SpawnGroundScatter(
                root.transform, "ClearingGrass_Low", grassBermVariants, assets.grassBermudaMaterial,
                count: 75, minRadius: 2.0f, maxRadius: 19f,
                minHeightMeters: 0.22f, maxHeightMeters: 0.44f,
                sinkMeters: 0.04f, alignToSlope: true, swayList: null, rng: rng);

            // 7. Real Scanned Poly Haven 3D Woodland Shrubs along treeline (r = 10.5..34m)
            SpawnGroundScatter(
                root.transform, "WoodlandShrubs", shrubVariants, assets.shrubMaterial,
                count: 42, minRadius: 10.5f, maxRadius: 34f,
                minHeightMeters: 1.15f, maxHeightMeters: 2.10f,
                sinkMeters: 0.10f, alignToSlope: false, swayList: null, rng: rng);

            // 8. Dense 360° Realistic Conifer & Pine Forest (~138 trees in 3 concentric belts!)
            SpawnRealisticForestTrees(root.transform, assets, rng);

            Debug.Log($"[RealisticForestBuilder] Built full 360° 3D Forest (ferns={fernVariants.Count}, grass={grassMedVariants.Count + grassBermVariants.Count}, shrubs={shrubVariants.Count}, rocks={rockVariants.Count}).");
            return root;
        }

        /// <summary>
        /// Deterministic rolling terrain height:
        /// - Flat natural grassy meadow clearing around player (r < 12m, y ≈ 0).
        /// - Gentle wooded knolls & slopes (r = 12..50m).
        /// - Enclosing 360° forested alpine hills & ridges (r = 50..120m) so horizon is 100% sealed!
        /// </summary>
        public static float SampleTerrainHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);

            // Organic multi-frequency woodland rolling relief
            float micro = (Mathf.PerlinNoise(x * 0.055f + 31.4f, z * 0.055f + 17.2f) - 0.5f) * 0.70f;
            float med = (Mathf.PerlinNoise(x * 0.022f + 105.1f, z * 0.022f + 77.8f) - 0.5f) * 4.5f;
            float ridge = Mathf.PerlinNoise(x * 0.011f + 210.7f, z * 0.011f + 42.3f);

            // Keep immediate player clearing (r < 9m) gently grounded near y=0
            float clearingFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 3.5f) / 14f));
            float hillBowl = Mathf.Pow(Mathf.Clamp01((r - 16f) / 96f), 1.65f) * (16f + ridge * 24f);

            // Slightly lower front-center valley window (-45°..+45°) so distant mountain ridges frame the duck sky cleanly
            float angleDeg = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
            float frontDip = 1.0f - 0.30f * Mathf.Exp(-(angleDeg * angleDeg) / (42f * 42f));

            return (micro + med) * clearingFade + hillBowl * frontDip;
        }

        private static Transform CreateSkyDome(Transform parent, Material skyMat)
        {
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SkyDome_360_Clouds";
            dome.transform.SetParent(parent, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * 420f; // Radius = 210m!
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

        private static void CreateForestTerrain(Transform parent, Material groundMat)
        {
            GameObject terrainGo = new GameObject("ForestTerrain_3D");
            terrainGo.transform.SetParent(parent, false);

            const int grid = 72;
            const float worldSize = 240f;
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

                    // Vertex Color R: 0 = sunny grass clearing -> 1 = mossy needle forest floor under trees
                    float dist = Mathf.Sqrt(x * x + z * z);
                    float noise = Mathf.PerlinNoise(x * 0.08f + 12.3f, z * 0.08f + 48.1f);
                    float forestBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 8.5f + (noise - 0.5f) * 7.5f) / 14f));
                    // Vertex Color G: subtle ambient darkening inside dense outer woods
                    float canopyAo = Mathf.Lerp(1.0f, 0.74f, Mathf.Clamp01((dist - 14f) / 36f));
                    colors[idx] = new Color(forestBlend, canopyAo, 0f, 1f);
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

            Mesh mesh = new Mesh { name = "RealisticForestTerrainMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            MeshFilter mf = terrainGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = terrainGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = groundMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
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

                // Handle Blender Z-up FBX rotation if present on child transform
                Quaternion localRot = filters[i].transform.localRotation;
                Vector3 localScale = filters[i].transform.lossyScale;

                // Compute exact rotated bounds so every Poly Haven model stands upright and grounded!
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

        private static void SpawnGroundScatter(
            Transform parent,
            string groupName,
            List<MeshVariant> variants,
            Material mat,
            int count,
            float minRadius,
            float maxRadius,
            float minHeightMeters,
            float maxHeightMeters,
            float sinkMeters,
            bool alignToSlope,
            List<Transform> swayList,
            System.Random rng)
        {
            if (variants == null || variants.Count == 0 || mat == null) return;

            GameObject container = new GameObject(groupName);
            container.transform.SetParent(parent, false);

            for (int i = 0; i < count; i++)
            {
                // Golden-angle spiral + jitter gives natural organic woodland distribution with zero clumping seams
                float frac = (i + 0.5f) / count;
                float radius = Mathf.Lerp(minRadius, maxRadius, Mathf.Sqrt(frac)) + Range(rng, -1.1f, 1.1f);
                radius = Mathf.Clamp(radius, minRadius, maxRadius);
                float angle = i * 2.3999632f + Range(rng, -0.35f, 0.35f);

                float x = Mathf.Sin(angle) * radius;
                float z = Mathf.Cos(angle) * radius;
                float y = SampleTerrainHeight(x, z) - sinkMeters;

                MeshVariant v = variants[i % variants.Count];
                float targetH = Range(rng, minHeightMeters, maxHeightMeters);
                float scale = targetH / Mathf.Max(0.001f, v.Height);

                GameObject pivot = new GameObject($"{groupName}_{i}");
                pivot.transform.SetParent(container.transform, false);
                pivot.transform.position = new Vector3(x, y, z);

                Quaternion rot = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
                if (alignToSlope)
                {
                    Vector3 normal = SampleTerrainNormal(x, z);
                    rot = Quaternion.FromToRotation(Vector3.up, normal) * rot;
                }
                pivot.transform.rotation = rot;

                // Child mesh node applies exact normalized scale & centered bottom pivot
                GameObject meshGo = new GameObject("Mesh");
                meshGo.transform.SetParent(pivot.transform, false);
                meshGo.transform.localScale = Vector3.one * scale;
                meshGo.transform.localRotation = v.CorrectionRot;
                meshGo.transform.localPosition = -v.LocalCenterBottom * scale;

                MeshFilter mf = meshGo.AddComponent<MeshFilter>();
                mf.sharedMesh = v.Mesh;
                MeshRenderer mr = meshGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                // Subtle breeze sway on near-to-midground ferns & tall grass (cap for mobile performance)
                if (swayList != null && radius < 16f && (i % 2 == 0))
                {
                    swayList.Add(pivot.transform);
                }
            }
        }

        private static void SpawnRealisticForestTrees(Transform parent, RealisticForestAssetPack assets, System.Random rng)
        {
            GameObject treesRoot = new GameObject("ForestTrees_360");
            treesRoot.transform.SetParent(parent, false);

            // Ring 1: Clearing Perimeter Hero Trees (360° around player, r = 15..24m)
            // Keep the front duck-hunting clearing slightly wider (r = 18..25m) so ducks have a glorious sunlit sky arena!
            SpawnTreeRing(treesRoot.transform, assets, rng, count: 36, rMin: 15.5f, rMax: 24.5f, frontExtraRadius: 3.5f, scaleMin: 0.85f, scaleMax: 1.22f);

            // Ring 2: Dense Woodland Belt (360°, r = 24..48m) — lush layered trunks & foliage!
            SpawnTreeRing(treesRoot.transform, assets, rng, count: 58, rMin: 24.5f, rMax: 48.0f, frontExtraRadius: 2.0f, scaleMin: 0.98f, scaleMax: 1.48f);

            // Ring 3: Enclosing Hillside Canopy (360°, r = 48..88m) — seals the entire horizon skyline!
            SpawnTreeRing(treesRoot.transform, assets, rng, count: 48, rMin: 48.0f, rMax: 88.0f, frontExtraRadius: 0.0f, scaleMin: 1.35f, scaleMax: 2.05f);
        }

        private static void SpawnTreeRing(
            Transform parent,
            RealisticForestAssetPack assets,
            System.Random rng,
            int count,
            float rMin,
            float rMax,
            float frontExtraRadius,
            float scaleMin,
            float scaleMax)
        {
            for (int i = 0; i < count; i++)
            {
                float baseAngle = (2f * Mathf.PI * i / count) + Range(rng, -0.075f, 0.075f);
                float angleDeg = Mathf.Atan2(Mathf.Sin(baseAngle), Mathf.Cos(baseAngle)) * Mathf.Rad2Deg;

                // Open the front clearing window slightly wider for unobstructed duck hunting sightlines
                float frontFactor = Mathf.Exp(-(angleDeg * angleDeg) / (46f * 46f));
                float r = Range(rng, rMin, rMax) + frontExtraRadius * frontFactor;

                float x = Mathf.Sin(baseAngle) * r;
                float z = Mathf.Cos(baseAngle) * r;
                float y = SampleTerrainHeight(x, z) - 0.35f; // Sink roots solidly into sloped soil!

                // Mix Tall Alpine Firs (45%), Dense Woodland Spruces (35%), and Sculptural Scots Pines (20%)
                int roll = rng.Next(100);
                GameObject prefab;
                bool isPine = false;
                if (roll < 45 && assets.treeAlpineFirTall != null)
                {
                    prefab = assets.treeAlpineFirTall;
                }
                else if (roll < 80 && assets.treeSpruceDense != null)
                {
                    prefab = assets.treeSpruceDense;
                }
                else if (assets.treeScotsPine != null)
                {
                    prefab = assets.treeScotsPine;
                    isPine = true;
                }
                else
                {
                    prefab = assets.treeAlpineFirTall ?? assets.treeSpruceDense;
                }

                if (prefab == null) continue;

                GameObject treeGo = UnityEngine.Object.Instantiate(prefab, parent, false);
                treeGo.name = $"Tree_{i}";
                treeGo.transform.position = new Vector3(x, y, z);

                float uniformScale = Range(rng, scaleMin, scaleMax);
                float xzScale = uniformScale * Range(rng, 0.90f, 1.12f);
                treeGo.transform.localScale = new Vector3(xzScale, uniformScale, xzScale);
                treeGo.transform.rotation = Quaternion.Euler(Range(rng, -2.5f, 2.5f), Range(rng, 0f, 360f), Range(rng, -2.5f, 2.5f));

                Material barkMat = isPine && assets.pineBarkMaterial != null ? assets.pineBarkMaterial : assets.firBarkMaterial;
                Material foliageMat = isPine && assets.pineFoliageMaterial != null ? assets.pineFoliageMaterial : assets.firFoliageMaterial;

                foreach (MeshRenderer mr in treeGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                    string n = mr.gameObject.name;
                    if (n.Contains("Trunk") || n.Contains("Bark"))
                    {
                        if (barkMat != null) mr.sharedMaterial = barkMat;
                    }
                    else
                    {
                        if (foliageMat != null) mr.sharedMaterial = foliageMat;
                    }
                }
            }
        }

        private static Vector3 SampleTerrainNormal(float x, float z)
        {
            const float eps = 0.45f;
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
