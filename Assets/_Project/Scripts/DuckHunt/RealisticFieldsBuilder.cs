using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Builds a 100% 3D, 360-degree enclosed realistic French Countryside Fields environment
    /// faithfully recreating the iconic composition of Env_Fields.jpg with ZERO background image
    /// and ZERO out-of-bounds cutoff:
    /// - Reuses the exact 360° Atmospheric Sky Dome + ultra-slow drifting clouds from Forest!
    /// - 260m x 260m sculpted rolling countryside terrain with sunlit meadows, golden wheat hills,
    ///   and a winding rustic dirt lane (ARFPS/RealisticFieldsGround).
    /// - Iconic weathered Red Wooden Gambrel-Roof Barn + side lean-to shed perched on the distant right hill.
    /// - Majestic wide-canopy Countryside Oak on the right, slender Poplar, Left Hero Oak, and 360° pastoral treeline.
    /// - Winding 3D split-rail wooden fences, swaying golden 3D wheat fields, and Poly Haven CC0 roadside wildflowers, grass & shrubs!
    /// </summary>
    [Serializable]
    public struct RealisticFieldsAssetPack
    {
        [Header("Shared Sky & Ground Materials")]
        public Material skyDomeMaterial;
        public Material fieldsGroundMaterial;

        [Header("Barn, Fence & Tree Materials")]
        public Material barnRedWoodMaterial;
        public Material barnCorrugatedRoofMaterial;
        public Material barnTrimWoodMaterial;
        public Material barnDarkInteriorMaterial;
        public Material fenceWoodMaterial;
        public Material oakBarkMaterial;
        public Material oakFoliageMaterial;
        public Material wheatMaterial;

        [Header("Poly Haven Roadside Grass, Wildflowers & Shrub Materials")]
        public Material grassMediumMaterial;
        public Material grassBermudaMaterial;
        public Material shrubMaterial;
        public Material flowerYellowMaterial;
        public Material flowerOrangeMaterial;

        [Header("3D Models (OBJ & Poly Haven FBX)")]
        public GameObject redBarnObj;
        public GameObject oakTreeObj;
        public GameObject poplarTreeObj;
        public GameObject wheatPatchObj;
        public GameObject grassMediumFbx;
        public GameObject grassBermudaFbx;
        public GameObject shrubFbx;
        public GameObject flowerYellowFbx;
        public GameObject flowerOrangeFbx;
    }

    public static class RealisticFieldsBuilder
    {
        private struct MeshVariant
        {
            public Mesh Mesh;
            public Vector3 LocalCenterBottom;
            public float Height;
            public Quaternion CorrectionRot;
        }

        public static GameObject BuildFull3DFields(
            Transform parent,
            RealisticFieldsAssetPack assets,
            List<Transform> swayingPlants,
            out Transform skyDomeTransform)
        {
            GameObject root = new GameObject("Realistic3DFields_Root");
            root.transform.SetParent(parent, false);

            // 1. Exact same 360° Atmospheric Sky Dome + Slow Drifting Clouds as Forest!
            skyDomeTransform = CreateSkyDome(root.transform, assets.skyDomeMaterial);

            // 2. Rolling 260m x 260m Countryside Terrain (Meadow + Golden Wheat Slopes + Winding Dirt Lane)
            CreateFieldsTerrain(root.transform, assets.fieldsGroundMaterial);

            System.Random rng = new System.Random(20260704);

            // 3. Iconic Red Wooden Gambrel-Roof Barn perched on the front-right hillside!
            SpawnHeroRedBarn(root.transform, assets);

            // 4. Winding 3D Split-Rail Wooden Fences framing the dirt lane & pastures!
            BuildCountrysideFences(root.transform, assets.fenceWoodMaterial);

            // 5. Hero Countryside Oaks (Right Oak, Slender Poplar, Left Oak, Barn Oak) + 360° Pastoral Hedgerow Horizon!
            SpawnCountrysideTrees(root.transform, assets, rng);

            // 6. Swaying 3D Golden Wheat Fields on Left & Right Hillsides!
            SpawnGoldenWheatFields(root.transform, assets, swayingPlants, rng);

            // 7. Poly Haven CC0 3D Grass, Roadside Wildflowers & Bushes (zero floating, slope-aligned!)
            var grassMedVars = ExtractMeshVariants(assets.grassMediumFbx);
            var grassBermVars = ExtractMeshVariants(assets.grassBermudaFbx);
            var shrubVars = ExtractMeshVariants(assets.shrubFbx);
            var flowerYVars = ExtractMeshVariants(assets.flowerYellowFbx);
            var flowerOVars = ExtractMeshVariants(assets.flowerOrangeFbx);

            // Roadside foreground wildflowers lining both verges of the dirt path (just like Env_Fields.jpg!)
            SpawnRoadsideScatter(root.transform, "RoadsideFlowers_Yellow", flowerYVars, assets.flowerYellowMaterial,
                count: 42, zMin: 2.2f, zMax: 16.5f, minHeight: 0.24f, maxHeight: 0.44f, swayList: swayingPlants, rng: rng);
            SpawnRoadsideScatter(root.transform, "RoadsideFlowers_Orange", flowerOVars, assets.flowerOrangeMaterial,
                count: 34, zMin: 2.5f, zMax: 15.5f, minHeight: 0.22f, maxHeight: 0.40f, swayList: swayingPlants, rng: rng);

            // Lush grass along roadside verges, fence bases & open pasture
            SpawnRoadsideScatter(root.transform, "RoadsideGrass_Tall", grassMedVars, assets.grassMediumMaterial,
                count: 85, zMin: 2.0f, zMax: 24.0f, minHeight: 0.28f, maxHeight: 0.54f, swayList: swayingPlants, rng: rng);
            SpawnPastureScatter(root.transform, "PastureGrass_Low", grassBermVars, assets.grassBermudaMaterial,
                count: 65, rMin: 3.0f, rMax: 24.0f, minHeight: 0.20f, maxHeight: 0.38f, rng: rng);

            // Iconic foreground right bush + pastoral hedgerow bushes!
            SpawnHeroShrub(root.transform, shrubVars, assets.shrubMaterial, new Vector3(11.5f, 0f, 11.8f), 2.15f, 25f);
            SpawnHeroShrub(root.transform, shrubVars, assets.shrubMaterial, new Vector3(-13.2f, 0f, 19.5f), 1.95f, 140f);
            SpawnHeroShrub(root.transform, shrubVars, assets.shrubMaterial, new Vector3(25.5f, 0f, 34.0f), 2.10f, 80f);
            SpawnPastureScatter(root.transform, "HedgerowShrubs", shrubVars, assets.shrubMaterial,
                count: 28, rMin: 18f, rMax: 58f, minHeight: 1.35f, maxHeight: 2.45f, rng: rng);

            Debug.Log("[RealisticFieldsBuilder] Built full 360° 3D Countryside Fields (Barn, Oaks, Poplar, Golden Wheat, Fences & Wildflowers).");
            return root;
        }

        /// <summary>
        /// Winding dirt country lane centerline X(z): starts under player (0,0), curves right around z=18, then gently sweeps toward the distant valley!
        /// </summary>
        public static float SampleRoadCenterX(float z)
        {
            if (z < -2f) return -z * 0.12f;
            float s1 = Mathf.Sin(z * 0.085f) * 5.2f;
            float drift = Mathf.Clamp(z * 0.05f, -3f, 4f);
            return s1 + drift * 0.45f;
        }

        /// <summary>
        /// Smooth, picturesque rolling French countryside terrain height:
        /// - Gentle valley road around player (y ≈ 0).
        /// - Gently elevated left wheat slope & right barn hill (matching Env_Fields.jpg!).
        /// - 360° enclosing pastoral hills & distant ridges so horizon NEVER cuts off!
        /// </summary>
        public static float SampleTerrainHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);

            // Soft pastoral rolling swells
            float swell1 = (Mathf.PerlinNoise(x * 0.018f + 51.3f, z * 0.018f + 19.7f) - 0.5f) * 4.8f;
            float swell2 = (Mathf.PerlinNoise(x * 0.042f + 12.1f, z * 0.042f + 88.4f) - 0.5f) * 1.15f;

            // Flatten slightly around immediate player feet (r < 6m)
            float nearFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 3.5f) / 11f));

            // Iconic gentle barn hill on front-right (+16, +54) & golden wheat rise on left (-16, +26)
            float dxBarn = x - 16f, dzBarn = z - 55f;
            float barnKnoll = 4.6f * Mathf.Exp(-(dxBarn * dxBarn + dzBarn * dzBarn) / (30f * 30f));

            float dxWheat = x + 18f, dzWheat = z - 28f;
            float leftWheatSlope = 2.8f * Mathf.Exp(-(dxWheat * dxWheat + dzWheat * dzWheat) / (26f * 26f));

            // Gentle 360° enclosing countryside horizon ridges beyond r = 55m
            float outerBowl = Mathf.Pow(Mathf.Clamp01((r - 48f) / 88f), 1.55f) * 18f;
            // Keep front-center vista open and gently rolling just like Env_Fields.jpg
            float angleDeg = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
            float vistaDip = 1.0f - 0.42f * Mathf.Exp(-(angleDeg * angleDeg) / (36f * 36f));

            // Subtle road cut so the dirt lane nestles naturally into the meadow
            float roadDist = Mathf.Abs(x - SampleRoadCenterX(z));
            float roadCarve = (z > -10f && z < 65f) ? -0.22f * Mathf.Exp(-(roadDist * roadDist) / 5.5f) : 0f;

            return (swell1 + swell2) * nearFade + barnKnoll + leftWheatSlope + outerBowl * vistaDip + roadCarve;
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

        private static void CreateFieldsTerrain(Transform parent, Material groundMat)
        {
            GameObject terrainGo = new GameObject("FieldsTerrain_3D");
            terrainGo.transform.SetParent(parent, false);

            const int grid = 80;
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

                    // Dirt country lane mask (Vertex Color G)
                    float roadX = SampleRoadCenterX(z);
                    float distToRoad = Mathf.Abs(x - roadX);
                    float roadEdgeNoise = (Mathf.PerlinNoise(x * 0.25f + 5f, z * 0.25f + 9f) - 0.5f) * 0.7f;
                    float roadMask = (z >= -18f && z <= 68f)
                        ? 1.0f - Mathf.SmoothStep(1.45f, 2.85f, distToRoad + roadEdgeNoise)
                        : 0f;

                    // Golden Wheatfield mask (Vertex Color R):
                    // Left wheat slope (x < roadX - 3) + Right mid-wheat field (x > roadX + 4, z in 10..48)
                    float nField = (Mathf.PerlinNoise(x * 0.045f + 22f, z * 0.045f + 61f) - 0.5f) * 4.0f;
                    float leftWheat = Mathf.SmoothStep(2.5f, 6.5f, (roadX - x) + nField * 0.4f) *
                                      (1.0f - Mathf.SmoothStep(48f, 66f, z)) *
                                      Mathf.SmoothStep(-8f, 4f, z);
                    float rightWheat = Mathf.SmoothStep(3.5f, 8.5f, (x - roadX) + nField * 0.4f) *
                                       Mathf.SmoothStep(8f, 16f, z) *
                                       (1.0f - Mathf.SmoothStep(38f, 52f, z)) *
                                       (1.0f - Mathf.SmoothStep(36f, 54f, x));
                    float wheatMask = Mathf.Clamp01(Mathf.Max(leftWheat, rightWheat) * (1.0f - roadMask));

                    // Subtle distance AO darkening on far hedgerow hills (Vertex Color B)
                    float dist = Mathf.Sqrt(x * x + z * z);
                    float ao = Mathf.Lerp(1.0f, 0.80f, Mathf.Clamp01((dist - 55f) / 65f));

                    colors[idx] = new Color(wheatMask, roadMask, ao, 1f);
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

            Mesh mesh = new Mesh { name = "RealisticFieldsTerrainMesh" };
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

        private static void SpawnHeroRedBarn(Transform parent, RealisticFieldsAssetPack assets)
        {
            if (assets.redBarnObj == null) return;

            // Iconic placement from Env_Fields.jpg: perched atop the front-right grassy hill (+16, +55)
            float bx = 16.0f;
            float bz = 55.0f;
            float by = SampleTerrainHeight(bx, bz) - 0.35f;

            GameObject barn = UnityEngine.Object.Instantiate(assets.redBarnObj, parent, false);
            barn.name = "Hero_FarmRedBarn";
            barn.transform.position = new Vector3(bx, by, bz);
            barn.transform.rotation = Quaternion.Euler(0f, -26f, 0f);
            barn.transform.localScale = Vector3.one * 0.92f;

            foreach (MeshRenderer mr in barn.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                string n = mr.gameObject.name;
                if (n.Contains("BarnRoof")) mr.sharedMaterial = assets.barnCorrugatedRoofMaterial;
                else if (n.Contains("BarnInterior")) mr.sharedMaterial = assets.barnDarkInteriorMaterial;
                else if (n.Contains("BarnTrim")) mr.sharedMaterial = assets.barnTrimWoodMaterial;
                else mr.sharedMaterial = assets.barnRedWoodMaterial;
            }
        }

        private static void BuildCountrysideFences(Transform parent, Material fenceWoodMat)
        {
            if (fenceWoodMat == null) return;
            GameObject fencesRoot = new GameObject("CountrysideFences_3D");
            fencesRoot.transform.SetParent(parent, false);

            // 1. Iconic Foreground Left Split-Rail Fence (sweeping along left wheatfield edge just like Env_Fields.jpg!)
            List<Vector2> leftFencePts = new List<Vector2>
            {
                new Vector2(-14.0f, 3.2f),
                new Vector2(-8.8f,  5.6f),
                new Vector2(-4.4f,  8.6f),
                new Vector2(-1.6f, 12.6f),
                new Vector2( 0.2f, 17.5f),
                new Vector2(-1.8f, 23.0f),
                new Vector2(-7.5f, 28.5f),
                new Vector2(-15.5f, 34.5f),
                new Vector2(-25.0f, 41.0f),
            };
            BuildSplitRailFencePath(fencesRoot.transform, "Fence_LeftWheat", leftFencePts, fenceWoodMat);

            // 2. Right Roadside Split-Rail Fence (sweeping from road curve out toward the right meadow & bush!)
            List<Vector2> rightFencePts = new List<Vector2>
            {
                new Vector2( 4.6f, 19.5f),
                new Vector2( 7.2f, 16.0f),
                new Vector2(11.8f, 14.0f),
                new Vector2(17.5f, 13.5f),
                new Vector2(24.0f, 14.2f),
            };
            BuildSplitRailFencePath(fencesRoot.transform, "Fence_RightMeadow", rightFencePts, fenceWoodMat);

            // 3. Mid-Distance Pasture Fence leading up the hill in front of the Red Barn!
            List<Vector2> barnHillFencePts = new List<Vector2>
            {
                new Vector2(-2.0f, 35.0f),
                new Vector2( 5.5f, 37.5f),
                new Vector2(13.5f, 40.5f),
                new Vector2(22.0f, 43.0f),
                new Vector2(31.0f, 44.5f),
            };
            BuildSplitRailFencePath(fencesRoot.transform, "Fence_BarnPasture", barnHillFencePts, fenceWoodMat);

            // 4. Back 360° Pasture Split-Rail Fence curving behind the player so 360° Mode looks rich all around!
            List<Vector2> backFencePts = new List<Vector2>
            {
                new Vector2(-24.0f, -12.0f),
                new Vector2(-14.0f, -16.5f),
                new Vector2( -5.5f, -18.0f),
                new Vector2(  6.5f, -17.5f),
                new Vector2( 16.5f, -14.5f),
                new Vector2( 25.0f,  -9.5f),
            };
            BuildSplitRailFencePath(fencesRoot.transform, "Fence_Back360Pasture", backFencePts, fenceWoodMat);
        }

        private static void BuildSplitRailFencePath(Transform parent, string name, List<Vector2> controlPoints, Material woodMat)
        {
            GameObject fenceGo = new GameObject(name);
            fenceGo.transform.SetParent(parent, false);

            // Subdivide polyline into realistic ~2.6m fence bays
            List<Vector3> posts = new List<Vector3>();
            for (int i = 0; i < controlPoints.Count - 1; i++)
            {
                Vector2 a = controlPoints[i];
                Vector2 b = controlPoints[i + 1];
                float segLen = Vector2.Distance(a, b);
                int sub = Mathf.Max(1, Mathf.RoundToInt(segLen / 2.65f));
                for (int s = 0; s < sub; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)s / sub);
                    posts.Add(new Vector3(p.x, SampleTerrainHeight(p.x, p.y), p.y));
                }
            }
            Vector2 last = controlPoints[controlPoints.Count - 1];
            posts.Add(new Vector3(last.x, SampleTerrainHeight(last.x, last.y), last.y));

            for (int i = 0; i < posts.Count; i++)
            {
                Vector3 p = posts[i];
                // Sturdy weathered wooden fence post
                CreateWoodBeam(fenceGo.transform, $"Post_{i}", p + Vector3.up * 0.52f,
                    new Vector3(0.15f, 1.32f, 0.15f), Quaternion.Euler(0f, i * 19f, 0f), woodMat);

                if (i < posts.Count - 1)
                {
                    Vector3 next = posts[i + 1];
                    Vector3 span = next - p;
                    float len = span.magnitude;
                    if (len < 0.05f) continue;

                    Quaternion railRot = Quaternion.LookRotation(span.normalized, Vector3.up);
                    Vector3 mid = (p + next) * 0.5f;

                    // 3 classic weathered split-rail horizontal beams
                    CreateWoodBeam(fenceGo.transform, $"RailTop_{i}", mid + Vector3.up * 0.96f, new Vector3(0.08f, 0.10f, len + 0.08f), railRot, woodMat);
                    CreateWoodBeam(fenceGo.transform, $"RailMid_{i}", mid + Vector3.up * 0.62f, new Vector3(0.08f, 0.10f, len + 0.08f), railRot, woodMat);
                    CreateWoodBeam(fenceGo.transform, $"RailLow_{i}", mid + Vector3.up * 0.28f, new Vector3(0.08f, 0.10f, len + 0.08f), railRot, woodMat);
                }
            }
        }

        private static void CreateWoodBeam(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static void SpawnCountrysideTrees(Transform parent, RealisticFieldsAssetPack assets, System.Random rng)
        {
            GameObject root = new GameObject("CountrysideTrees_360");
            root.transform.SetParent(parent, false);

            // ==========================================================
            // A. HERO LANDMARK TREES (Exact iconic layout from Env_Fields.jpg!)
            // ==========================================================
            // 1. BIG HERO OAK ON THE RIGHT ("L'arbre à droite"!)
            SpawnSingleTree(root.transform, "Hero_RightOak", assets.oakTreeObj, assets, x: 29.5f, z: 33.5f, scale: 1.28f, yawDeg: 35f);
            // 2. SLENDER POPLAR JUST LEFT OF THE RIGHT OAK (iconic detail between barn & oak!)
            SpawnSingleTree(root.transform, "Hero_RightPoplar", assets.poplarTreeObj, assets, x: 22.8f, z: 38.0f, scale: 1.05f, yawDeg: 110f);
            // 3. TREE FRAMING JUST BEHIND THE RED BARN'S LEFT SIDE!
            SpawnSingleTree(root.transform, "Hero_BarnOak", assets.oakTreeObj, assets, x: 9.2f, z: 61.5f, scale: 1.08f, yawDeg: 205f);
            // 4. BIG HERO OAK ON THE LEFT HILLSIDE!
            SpawnSingleTree(root.transform, "Hero_LeftOak", assets.oakTreeObj, assets, x: -30.5f, z: 34.5f, scale: 1.18f, yawDeg: 145f);
            // 5. SECONDARY LEFT & RIGHT FRAMING TREES
            SpawnSingleTree(root.transform, "Hero_LeftMidOak", assets.oakTreeObj, assets, x: -24.5f, z: 54.0f, scale: 1.02f, yawDeg: 62f);
            SpawnSingleTree(root.transform, "Hero_RightFarOak", assets.oakTreeObj, assets, x: 40.0f, z: 42.0f, scale: 1.15f, yawDeg: 270f);
            SpawnSingleTree(root.transform, "Hero_MidDistantPoplar", assets.poplarTreeObj, assets, x: -11.5f, z: 72.0f, scale: 0.98f, yawDeg: 15f);
            // 6. BACK 360° COUNTRYSIDE GROVE (rich scenery when turning around in 360° Mode!)
            SpawnSingleTree(root.transform, "Back360_OakLeft", assets.oakTreeObj, assets, x: -24.0f, z: -26.0f, scale: 1.22f, yawDeg: 55f);
            SpawnSingleTree(root.transform, "Back360_PoplarMid", assets.poplarTreeObj, assets, x: -14.0f, z: -34.0f, scale: 1.10f, yawDeg: 190f);
            SpawnSingleTree(root.transform, "Back360_OakRight", assets.oakTreeObj, assets, x: 22.0f, z: -28.0f, scale: 1.18f, yawDeg: 310f);
            SpawnSingleTree(root.transform, "Back360_OakCenterFar", assets.oakTreeObj, assets, x: 4.0f, z: -42.0f, scale: 1.25f, yawDeg: 120f);

            // ==========================================================
            // B. 360° DISTANT PASTORAL HEDGEROW & WOODLAND HORIZON (Seals 100% of horizon!)
            // ==========================================================
            int horizonCount = 74;
            for (int i = 0; i < horizonCount; i++)
            {
                float angle = (2f * Mathf.PI * i / horizonCount) + Range(rng, -0.055f, 0.055f);
                float angleDeg = Mathf.Atan2(Mathf.Sin(angle), Mathf.Cos(angle)) * Mathf.Rad2Deg;

                // Keep central valley vista open further back (r = 78..105m) so the barn & sky shine;
                // bring pastoral hedgerow groves closer on the sides & behind (r = 44..82m)!
                float frontFactor = Mathf.Exp(-(angleDeg * angleDeg) / (44f * 44f));
                float r = Mathf.Lerp(Range(rng, 44f, 82f), Range(rng, 78f, 108f), frontFactor);

                float x = Mathf.Sin(angle) * r;
                float z = Mathf.Cos(angle) * r;
                bool usePoplar = rng.Next(100) < 28;
                GameObject prefab = usePoplar && assets.poplarTreeObj != null ? assets.poplarTreeObj : assets.oakTreeObj;
                float scale = usePoplar ? Range(rng, 0.95f, 1.45f) : Range(rng, 1.05f, 1.65f);

                SpawnSingleTree(root.transform, $"HorizonTree_{i}", prefab, assets, x, z, scale, Range(rng, 0f, 360f));
            }
        }

        private static void SpawnSingleTree(
            Transform parent,
            string name,
            GameObject prefab,
            RealisticFieldsAssetPack assets,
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

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                string n = mr.gameObject.name;
                if (n.Contains("Trunk") || n.Contains("Bark"))
                {
                    if (assets.oakBarkMaterial != null) mr.sharedMaterial = assets.oakBarkMaterial;
                }
                else
                {
                    if (assets.oakFoliageMaterial != null) mr.sharedMaterial = assets.oakFoliageMaterial;
                }
            }
        }

        private static void SpawnGoldenWheatFields(
            Transform parent,
            RealisticFieldsAssetPack assets,
            List<Transform> swayingPlants,
            System.Random rng)
        {
            if (assets.wheatPatchObj == null || assets.wheatMaterial == null) return;
            GameObject root = new GameObject("GoldenWheatFields_3D");
            root.transform.SetParent(parent, false);

            // 1. Lush Left Golden Wheatfield (right behind the foreground left wooden fence — iconic Env_Fields.jpg view!)
            for (int i = 0; i < 68; i++)
            {
                float z = Range(rng, 6.5f, 38.0f);
                float roadX = SampleRoadCenterX(z);
                float x = roadX - Range(rng, 4.8f, 24.5f);
                SpawnWheatPatch(root.transform, $"WheatL_{i}", assets, x, z, Range(rng, 0.95f, 1.38f), swayingPlants, rng);
            }

            // 2. Sunlit Right Golden Wheatfield (behind the right roadside fence leading toward the oak & barn!)
            for (int i = 0; i < 52; i++)
            {
                float z = Range(rng, 14.5f, 39.0f);
                float roadX = SampleRoadCenterX(z);
                float x = roadX + Range(rng, 5.2f, 23.0f);
                SpawnWheatPatch(root.transform, $"WheatR_{i}", assets, x, z, Range(rng, 0.90f, 1.32f), swayingPlants, rng);
            }

            // 3. Back 360° Golden Wheat Meadow behind the player (seamless 360° Mode!)
            for (int i = 0; i < 44; i++)
            {
                float z = Range(rng, -32.0f, -5.0f);
                float x = Range(rng, -24.0f, 24.0f);
                if (Mathf.Abs(x) < 3.2f && z > -14f) continue; // Keep dirt path behind player clear
                SpawnWheatPatch(root.transform, $"WheatBack_{i}", assets, x, z, Range(rng, 0.92f, 1.32f), swayingPlants, rng);
            }
        }

        private static void SpawnWheatPatch(
            Transform parent,
            string name,
            RealisticFieldsAssetPack assets,
            float x,
            float z,
            float scale,
            List<Transform> swayingPlants,
            System.Random rng)
        {
            float y = SampleTerrainHeight(x, z) - 0.08f;
            GameObject go = UnityEngine.Object.Instantiate(assets.wheatPatchObj, parent, false);
            go.name = name;
            go.transform.position = new Vector3(x, y, z);

            Vector3 normal = SampleTerrainNormal(x, z);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
            go.transform.localScale = new Vector3(scale, scale * Range(rng, 0.88f, 1.15f), scale);

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.sharedMaterial = assets.wheatMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            // Sway closer golden wheat patches gently in the summer breeze!
            if (swayingPlants != null && (x * x + z * z) < 26f * 26f && (rng.Next(2) == 0))
            {
                swayingPlants.Add(go.transform);
            }
        }

        private static void SpawnRoadsideScatter(
            Transform parent,
            string groupName,
            List<MeshVariant> variants,
            Material mat,
            int count,
            float zMin,
            float zMax,
            float minHeight,
            float maxHeight,
            List<Transform> swayList,
            System.Random rng)
        {
            if (variants == null || variants.Count == 0 || mat == null) return;
            GameObject container = new GameObject(groupName);
            container.transform.SetParent(parent, false);

            for (int i = 0; i < count; i++)
            {
                float z = Range(rng, zMin, zMax);
                float roadX = SampleRoadCenterX(z);
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = roadX + side * Range(rng, 2.0f, 6.2f);
                SpawnNormalizedVariant(container.transform, $"{groupName}_{i}", variants[i % variants.Count], mat,
                    x, z, Range(rng, minHeight, maxHeight), 0.04f, true,
                    (swayList != null && z < 14f && i % 2 == 0) ? swayList : null, rng);
            }
        }

        private static void SpawnPastureScatter(
            Transform parent,
            string groupName,
            List<MeshVariant> variants,
            Material mat,
            int count,
            float rMin,
            float rMax,
            float minHeight,
            float maxHeight,
            System.Random rng)
        {
            if (variants == null || variants.Count == 0 || mat == null) return;
            GameObject container = new GameObject(groupName);
            container.transform.SetParent(parent, false);

            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.3999632f + Range(rng, -0.3f, 0.3f);
                float r = Range(rng, rMin, rMax);
                float x = Mathf.Sin(angle) * r;
                float z = Mathf.Cos(angle) * r;

                // Keep the dirt lane center clear of bushes
                if (z > -6f && z < 60f && Mathf.Abs(x - SampleRoadCenterX(z)) < 3.0f) continue;

                SpawnNormalizedVariant(container.transform, $"{groupName}_{i}", variants[i % variants.Count], mat,
                    x, z, Range(rng, minHeight, maxHeight), 0.06f, true, null, rng);
            }
        }

        private static void SpawnHeroShrub(Transform parent, List<MeshVariant> variants, Material mat, Vector3 approxPos, float heightMeters, float yawDeg)
        {
            if (variants == null || variants.Count == 0 || mat == null) return;
            MeshVariant v = variants[0];
            float y = SampleTerrainHeight(approxPos.x, approxPos.z) - 0.12f;
            float scale = heightMeters / Mathf.Max(0.001f, v.Height);

            GameObject pivot = new GameObject("Hero_CountrysideShrub");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = new Vector3(approxPos.x, y, approxPos.z);
            pivot.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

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
        }

        private static void SpawnNormalizedVariant(
            Transform parent,
            string name,
            MeshVariant v,
            Material mat,
            float x,
            float z,
            float targetHeight,
            float sink,
            bool alignSlope,
            List<Transform> swayList,
            System.Random rng)
        {
            float y = SampleTerrainHeight(x, z) - sink;
            float scale = targetHeight / Mathf.Max(0.001f, v.Height);

            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = new Vector3(x, y, z);

            Quaternion rot = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
            if (alignSlope)
            {
                rot = Quaternion.FromToRotation(Vector3.up, SampleTerrainNormal(x, z)) * rot;
            }
            pivot.transform.rotation = rot;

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

            if (swayList != null)
            {
                swayList.Add(pivot.transform);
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
