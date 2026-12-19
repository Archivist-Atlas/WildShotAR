using UnityEngine;
using UnityEngine.Rendering;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Procedural collider-free multi-part 3D URP models for the UZI 9mm SMG
    /// and the classic wood-and-steel AK-47 assault rifle.
    /// Used both in first-person view and on the Shooting Range weapon counter.
    /// </summary>
    public static class ProceduralFirearmModels
    {
        public static GameObject BuildUziModel(
            Transform parent,
            out Transform muzzlePoint,
            out GameObject muzzleFlash,
            out Transform boltTransform,
            out Transform magTransform)
        {
            GameObject root = new GameObject("FPS_Uzi_Model");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0.0f, -0.01f, 0.02f);

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material matReceiver = MakeLitMat(urp, new Color(0.13f, 0.14f, 0.16f, 1f), 0.72f, 0.42f);
            Material matSteel = MakeLitMat(urp, new Color(0.24f, 0.26f, 0.30f, 1f), 0.88f, 0.62f);
            Material matPolymer = MakeLitMat(urp, new Color(0.09f, 0.09f, 0.10f, 1f), 0.08f, 0.24f);
            Material matBolt = MakeLitMat(urp, new Color(0.54f, 0.56f, 0.60f, 1f), 0.90f, 0.70f);
            Material matSightDot = MakeUnlitMat(unlit, new Color(0.95f, 0.98f, 1.0f, 1f));
            Material matFlashOuter = MakeUnlitMat(unlit, new Color(1.0f, 0.72f, 0.20f, 1f));
            Material matFlashCore = MakeUnlitMat(unlit, new Color(1.0f, 0.95f, 0.76f, 1f));

            // Iconic boxy stamped UZI receiver
            Part(PrimitiveType.Cube, "UziReceiver", root.transform, new Vector3(0f, 0.008f, 0.03f), new Vector3(0.052f, 0.056f, 0.245f), Vector3.zero, matReceiver);
            // Ribbed top dust cover
            Part(PrimitiveType.Cube, "UziTopCover", root.transform, new Vector3(0f, 0.040f, 0.025f), new Vector3(0.048f, 0.012f, 0.230f), Vector3.zero, matSteel);
            // Front ribbed polymer handguard under receiver
            Part(PrimitiveType.Cube, "UziForegrip", root.transform, new Vector3(0f, -0.026f, 0.092f), new Vector3(0.046f, 0.026f, 0.105f), Vector3.zero, matPolymer);
            // Barrel nut + short cylindrical 9mm barrel
            Part(PrimitiveType.Cylinder, "BarrelNut", root.transform, new Vector3(0f, 0.008f, 0.162f), new Vector3(0.030f, 0.016f, 0.030f), new Vector3(90f, 0f, 0f), matSteel);
            Part(PrimitiveType.Cylinder, "UziBarrel", root.transform, new Vector3(0f, 0.008f, 0.228f), new Vector3(0.018f, 0.068f, 0.018f), new Vector3(90f, 0f, 0f), matSteel);

            // Folded rear steel stock struts
            Part(PrimitiveType.Cube, "StockStrutL", root.transform, new Vector3(-0.022f, -0.010f, -0.095f), new Vector3(0.008f, 0.018f, 0.09f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "StockStrutR", root.transform, new Vector3(0.022f, -0.010f, -0.095f), new Vector3(0.008f, 0.018f, 0.09f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "StockPlate", root.transform, new Vector3(0f, -0.016f, -0.142f), new Vector3(0.052f, 0.048f, 0.012f), Vector3.zero, matSteel);

            // Vertical central pistol grip + protruding trigger guard
            Part(PrimitiveType.Cube, "UziGrip", root.transform, new Vector3(0f, -0.068f, -0.008f), new Vector3(0.038f, 0.105f, 0.052f), new Vector3(4f, 0f, 0f), matPolymer);
            Part(PrimitiveType.Cube, "TriggerGuardBottom", root.transform, new Vector3(0f, -0.044f, 0.038f), new Vector3(0.016f, 0.008f, 0.048f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "TriggerGuardFront", root.transform, new Vector3(0f, -0.031f, 0.058f), new Vector3(0.016f, 0.030f, 0.008f), Vector3.zero, matSteel);

            // Iron sight ears (front & rear)
            Part(PrimitiveType.Cube, "RearSightL", root.transform, new Vector3(-0.016f, 0.055f, -0.068f), new Vector3(0.006f, 0.020f, 0.014f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "RearSightR", root.transform, new Vector3(0.016f, 0.055f, -0.068f), new Vector3(0.006f, 0.020f, 0.014f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "FrontSightL", root.transform, new Vector3(-0.014f, 0.055f, 0.132f), new Vector3(0.005f, 0.020f, 0.012f), Vector3.zero, matSteel);
            Part(PrimitiveType.Cube, "FrontSightR", root.transform, new Vector3(0.014f, 0.055f, 0.132f), new Vector3(0.005f, 0.020f, 0.012f), Vector3.zero, matSteel);
            Part(PrimitiveType.Sphere, "FrontSightBead", root.transform, new Vector3(0f, 0.055f, 0.132f), new Vector3(0.006f, 0.006f, 0.006f), Vector3.zero, matSightDot);

            // Top charging knob (blowback bolt)
            GameObject boltGo = Part(PrimitiveType.Cube, "UziChargingKnob", root.transform, new Vector3(0f, 0.055f, 0.028f), new Vector3(0.022f, 0.018f, 0.036f), Vector3.zero, matBolt);
            boltTransform = boltGo.transform;

            // Long straight 32-round stick magazine exiting pistol grip
            GameObject magGo = Part(PrimitiveType.Cube, "UziStickMag", root.transform, new Vector3(0f, -0.155f, -0.015f), new Vector3(0.026f, 0.145f, 0.038f), new Vector3(4f, 0f, 0f), matSteel);
            magTransform = magGo.transform;

            // Muzzle point & compact rapid-fire star flash
            GameObject muzGo = new GameObject("UziMuzzlePoint");
            muzGo.transform.SetParent(root.transform, false);
            muzGo.transform.localPosition = new Vector3(0f, 0.008f, 0.305f);
            muzzlePoint = muzGo.transform;

            muzzleFlash = BuildStarFlash("UziMuzzleFlash", muzzlePoint, matFlashOuter, matFlashCore, 0.095f);
            muzzleFlash.SetActive(false);

            return root;
        }

        public static GameObject BuildAK47Model(
            Transform parent,
            out Transform muzzlePoint,
            out GameObject muzzleFlash,
            out Transform boltTransform,
            out Transform magTransform)
        {
            GameObject root = new GameObject("FPS_AK47_Model");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0.0f, -0.015f, -0.02f);

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material matSteelDark = MakeLitMat(urp, new Color(0.14f, 0.15f, 0.17f, 1f), 0.84f, 0.56f);
            Material matSteelMid = MakeLitMat(urp, new Color(0.24f, 0.25f, 0.28f, 1f), 0.88f, 0.64f);
            Material matBoltSilver = MakeLitMat(urp, new Color(0.68f, 0.70f, 0.74f, 1f), 0.94f, 0.78f);
            Material matWood = MakeLitMat(urp, new Color(0.49f, 0.22f, 0.08f, 1f), 0.06f, 0.52f);
            Material matWoodDark = MakeLitMat(urp, new Color(0.32f, 0.13f, 0.05f, 1f), 0.05f, 0.38f);
            Material matBakeliteMag = MakeLitMat(urp, new Color(0.22f, 0.20f, 0.19f, 1f), 0.55f, 0.42f);
            Material matFlashOuter = MakeUnlitMat(unlit, new Color(1.0f, 0.58f, 0.12f, 1f));
            Material matFlashCore = MakeUnlitMat(unlit, new Color(1.0f, 0.94f, 0.70f, 1f));

            // Stamped steel AK-47 receiver + rounded dust cover
            Part(PrimitiveType.Cube, "AKReceiver", root.transform, new Vector3(0f, 0.0f, 0.02f), new Vector3(0.044f, 0.058f, 0.25f), Vector3.zero, matSteelDark);
            Part(PrimitiveType.Cube, "AKDustCover", root.transform, new Vector3(0f, 0.032f, 0.005f), new Vector3(0.040f, 0.018f, 0.22f), Vector3.zero, matSteelMid);

            // Wooden buttstock (classic AK angled drop)
            Part(PrimitiveType.Cube, "AKStock", root.transform, new Vector3(0f, -0.024f, -0.205f), new Vector3(0.036f, 0.072f, 0.23f), new Vector3(9f, 0f, 0f), matWood);
            Part(PrimitiveType.Cube, "AKButtPlate", root.transform, new Vector3(0f, -0.042f, -0.320f), new Vector3(0.038f, 0.082f, 0.014f), new Vector3(9f, 0f, 0f), matSteelDark);

            // Wooden pistol grip
            Part(PrimitiveType.Cube, "AKPistolGrip", root.transform, new Vector3(0f, -0.072f, -0.068f), new Vector3(0.032f, 0.105f, 0.044f), new Vector3(18f, 0f, 0f), matWoodDark);
            Part(PrimitiveType.Cube, "TriggerGuard", root.transform, new Vector3(0f, -0.042f, -0.012f), new Vector3(0.014f, 0.007f, 0.058f), Vector3.zero, matSteelDark);

            // Iconic wooden upper & lower handguard
            Part(PrimitiveType.Cube, "AKLowerHandguard", root.transform, new Vector3(0f, -0.008f, 0.225f), new Vector3(0.042f, 0.040f, 0.165f), Vector3.zero, matWood);
            Part(PrimitiveType.Cube, "AKUpperHandguard", root.transform, new Vector3(0f, 0.028f, 0.220f), new Vector3(0.036f, 0.026f, 0.145f), Vector3.zero, matWood);
            Part(PrimitiveType.Cube, "HandguardBand", root.transform, new Vector3(0f, 0.008f, 0.312f), new Vector3(0.044f, 0.058f, 0.018f), Vector3.zero, matSteelDark);

            // Over-barrel gas tube & angled gas block
            Part(PrimitiveType.Cylinder, "AKGasTube", root.transform, new Vector3(0f, 0.030f, 0.340f), new Vector3(0.018f, 0.055f, 0.018f), new Vector3(90f, 0f, 0f), matSteelMid);
            Part(PrimitiveType.Cube, "AKGasBlock", root.transform, new Vector3(0f, 0.016f, 0.398f), new Vector3(0.024f, 0.048f, 0.028f), new Vector3(-16f, 0f, 0f), matSteelDark);

            // Long heavy 7.62mm barrel + cleaning rod + slant muzzle brake
            Part(PrimitiveType.Cylinder, "AKBarrel", root.transform, new Vector3(0f, 0.004f, 0.425f), new Vector3(0.018f, 0.145f, 0.018f), new Vector3(90f, 0f, 0f), matSteelDark);
            Part(PrimitiveType.Cylinder, "AKCleaningRod", root.transform, new Vector3(0f, -0.015f, 0.412f), new Vector3(0.007f, 0.125f, 0.007f), new Vector3(90f, 0f, 0f), matSteelMid);
            Part(PrimitiveType.Cylinder, "AKMuzzleBrake", root.transform, new Vector3(0f, 0.004f, 0.578f), new Vector3(0.023f, 0.022f, 0.023f), new Vector3(90f, 0f, 0f), matSteelMid);

            // Rear sight block + iconic hooded front sight post
            Part(PrimitiveType.Cube, "AKRearSight", root.transform, new Vector3(0f, 0.048f, 0.132f), new Vector3(0.026f, 0.018f, 0.046f), Vector3.zero, matSteelDark);
            Part(PrimitiveType.Cube, "AKFrontSightBase", root.transform, new Vector3(0f, 0.036f, 0.538f), new Vector3(0.018f, 0.052f, 0.024f), Vector3.zero, matSteelDark);
            Part(PrimitiveType.Cube, "AKFrontSightHoodL", root.transform, new Vector3(-0.010f, 0.068f, 0.538f), new Vector3(0.004f, 0.020f, 0.016f), Vector3.zero, matSteelDark);
            Part(PrimitiveType.Cube, "AKFrontSightHoodR", root.transform, new Vector3(0.010f, 0.068f, 0.538f), new Vector3(0.004f, 0.020f, 0.016f), Vector3.zero, matSteelDark);

            // Metallic silver right-side AK charging handle / bolt carrier
            GameObject boltGo = new GameObject("AKBoltCarrier");
            boltGo.transform.SetParent(root.transform, false);
            boltGo.transform.localPosition = new Vector3(0.024f, 0.014f, 0.065f);
            Part(PrimitiveType.Cube, "BoltBody", boltGo.transform, Vector3.zero, new Vector3(0.012f, 0.018f, 0.085f), Vector3.zero, matBoltSilver);
            Part(PrimitiveType.Cube, "BoltHandle", boltGo.transform, new Vector3(0.018f, 0.0f, 0.028f), new Vector3(0.026f, 0.012f, 0.014f), Vector3.zero, matBoltSilver);
            boltTransform = boltGo.transform;

            // Iconic 3-segment curved AK-47 "banana" magazine!
            GameObject magGo = new GameObject("AKBananaMag");
            magGo.transform.SetParent(root.transform, false);
            magGo.transform.localPosition = new Vector3(0f, -0.055f, 0.065f);
            Part(PrimitiveType.Cube, "MagSeg1", magGo.transform, new Vector3(0f, -0.015f, 0.004f), new Vector3(0.026f, 0.068f, 0.054f), new Vector3(-8f, 0f, 0f), matBakeliteMag);
            Part(PrimitiveType.Cube, "MagSeg2", magGo.transform, new Vector3(0f, -0.072f, 0.020f), new Vector3(0.026f, 0.068f, 0.052f), new Vector3(-22f, 0f, 0f), matBakeliteMag);
            Part(PrimitiveType.Cube, "MagSeg3", magGo.transform, new Vector3(0f, -0.124f, 0.048f), new Vector3(0.026f, 0.062f, 0.050f), new Vector3(-36f, 0f, 0f), matBakeliteMag);
            magTransform = magGo.transform;

            // Muzzle point & heavy fiery star flash
            GameObject muzGo = new GameObject("AKMuzzlePoint");
            muzGo.transform.SetParent(root.transform, false);
            muzGo.transform.localPosition = new Vector3(0f, 0.004f, 0.610f);
            muzzlePoint = muzGo.transform;

            muzzleFlash = BuildStarFlash("AKMuzzleFlash", muzzlePoint, matFlashOuter, matFlashCore, 0.145f);
            muzzleFlash.SetActive(false);

            return root;
        }

        private static GameObject BuildStarFlash(string name, Transform parent, Material outerMat, Material coreMat, float size)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            Part(PrimitiveType.Sphere, "Core", g.transform, new Vector3(0f, 0f, size * 0.25f), new Vector3(size * 0.45f, size * 0.45f, size * 0.85f), Vector3.zero, coreMat);
            Part(PrimitiveType.Cube, "H", g.transform, new Vector3(0f, 0f, size * 0.18f), new Vector3(size * 1.25f, size * 0.16f, size * 0.12f), Vector3.zero, outerMat);
            Part(PrimitiveType.Cube, "V", g.transform, new Vector3(0f, 0f, size * 0.18f), new Vector3(size * 0.16f, size * 1.25f, size * 0.12f), Vector3.zero, outerMat);
            return g;
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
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
                mr.receiveShadows = false;
            }
            return go;
        }

        private static Material MakeLitMat(Shader shader, Color col, float metallic, float smoothness)
        {
            Material m = new Material(shader) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material MakeUnlitMat(Shader shader, Color col)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            return m;
        }
    }
}
