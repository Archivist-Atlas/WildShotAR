using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Builds an articulated, clearly fictional sci-fi laser-tag pistol (Phase 2 upgrade).
    /// Features:
    /// - Animated blowback top slide (SlideRoot)
    /// - Animated removable energy magazine (MagazineRoot)
    /// - Dynamic rear ammo LED status bar (StatusLedRenderer)
    /// - Holographic sight with glowing reticle dot
    /// - High-visibility orange safety tip (non-realistic design)
    /// - Muzzle flash mesh, dynamic point light, and spark ParticleSystem
    /// Can be replaced at any time by disabling this component and attaching a custom 3D prefab.
    /// </summary>
    [RequireComponent(typeof(FirstPersonWeaponRig))]
    public class StylizedBlasterPlaceholder : MonoBehaviour
    {
        [Header("Stylized Sci-Fi Palette (Non-Realistic Safety Design)")]
        [SerializeField] private Color chassisColor = new Color(0.92f, 0.94f, 0.97f, 1f);
        [SerializeField] private Color darkAlloyColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        [SerializeField] private Color accentTrimColor = new Color(0.24f, 0.30f, 0.40f, 1f);
        [SerializeField] private Color energyAccentColor = new Color(0.0f, 0.88f, 1.0f, 1f);
        [SerializeField] private Color safetyTipColor = new Color(1.0f, 0.42f, 0.05f, 1f);

        [SerializeField] private bool buildOnAwake = true;

        public Transform MuzzlePoint { get; private set; }

        private void Awake()
        {
            if (buildOnAwake)
            {
                BuildArticulatedBlaster();
            }
        }

        private void BuildArticulatedBlaster()
        {
            if (transform.Find("GeneratedBlasterVisual") != null)
            {
                return;
            }

            GameObject root = new GameObject("GeneratedBlasterVisual");
            root.transform.SetParent(transform, false);

            Material chassisMat = CreateLitMaterial(chassisColor, false);
            Material alloyMat = CreateLitMaterial(darkAlloyColor, false);
            Material trimMat = CreateLitMaterial(accentTrimColor, false);
            Material energyMat = CreateLitMaterial(energyAccentColor, true);
            Material safetyTipMat = CreateLitMaterial(safetyTipColor, false);
            Material flashMat = CreateUnlitMaterial(new Color(0.45f, 0.96f, 1f, 1f));
            Material ledMat = CreateLitMaterial(new Color(0.15f, 0.95f, 0.55f, 1f), true);

            // === Lower Frame / Receiver ===
            CreatePart("LowerFrame", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.012f, 0.025f), Vector3.zero, new Vector3(0.048f, 0.030f, 0.195f), alloyMat);

            // Under-barrel tactical rail
            CreatePart("UnderRail", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.030f, 0.085f), Vector3.zero, new Vector3(0.026f, 0.012f, 0.095f), trimMat);

            // Trigger guard & trigger
            CreatePart("TriggerGuardBottom", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.052f, 0.012f), Vector3.zero, new Vector3(0.016f, 0.008f, 0.055f), alloyMat);
            CreatePart("TriggerGuardFront", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.036f, 0.038f), new Vector3(-20f, 0f, 0f), new Vector3(0.016f, 0.034f, 0.008f), alloyMat);
            CreatePart("Trigger", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.035f, 0.005f), new Vector3(24f, 0f, 0f), new Vector3(0.008f, 0.024f, 0.008f), safetyTipMat);

            // Ergonomic Grip
            CreatePart("Grip", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.072f, -0.042f), new Vector3(16f, 0f, 0f), new Vector3(0.042f, 0.105f, 0.048f), alloyMat);
            CreatePart("GripPanelL", PrimitiveType.Cube, root.transform,
                new Vector3(-0.022f, -0.072f, -0.042f), new Vector3(16f, 0f, 0f), new Vector3(0.005f, 0.082f, 0.034f), chassisMat);
            CreatePart("GripPanelR", PrimitiveType.Cube, root.transform,
                new Vector3(0.022f, -0.072f, -0.042f), new Vector3(16f, 0f, 0f), new Vector3(0.005f, 0.082f, 0.034f), chassisMat);

            // === Articulated Removable Energy Magazine (animated during reload) ===
            GameObject magRoot = new GameObject("MagazineRoot");
            magRoot.transform.SetParent(root.transform, false);
            magRoot.transform.localPosition = new Vector3(0f, -0.105f, -0.051f);
            magRoot.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);

            CreatePart("MagCore", PrimitiveType.Cube, magRoot.transform,
                new Vector3(0f, 0.025f, 0f), Vector3.zero, new Vector3(0.030f, 0.088f, 0.034f), trimMat);
            CreatePart("MagBasePlate", PrimitiveType.Cube, magRoot.transform,
                new Vector3(0f, -0.022f, 0.004f), Vector3.zero, new Vector3(0.044f, 0.016f, 0.052f), chassisMat);
            CreatePart("MagEnergyCell", PrimitiveType.Cube, magRoot.transform,
                new Vector3(0f, 0.018f, 0.018f), Vector3.zero, new Vector3(0.016f, 0.055f, 0.006f), energyMat);

            // === Articulated Top Slide (animated blowback on fire & rack on reload) ===
            GameObject slideRoot = new GameObject("SlideRoot");
            slideRoot.transform.SetParent(root.transform, false);
            slideRoot.transform.localPosition = Vector3.zero;

            CreatePart("SlideBody", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0f, 0.018f, 0.022f), Vector3.zero, new Vector3(0.054f, 0.042f, 0.205f), chassisMat);
            CreatePart("EnergyRailTop", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0f, 0.041f, 0.038f), Vector3.zero, new Vector3(0.020f, 0.009f, 0.160f), energyMat);
            CreatePart("EnergyStripL", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(-0.028f, 0.018f, 0.045f), Vector3.zero, new Vector3(0.004f, 0.010f, 0.145f), energyMat);
            CreatePart("EnergyStripR", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0.028f, 0.018f, 0.045f), Vector3.zero, new Vector3(0.004f, 0.010f, 0.145f), energyMat);

            // Rear Ammo Status LED Bar (faces the player!)
            GameObject ledObj = CreatePart("StatusLedBar", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0f, 0.024f, -0.082f), Vector3.zero, new Vector3(0.036f, 0.012f, 0.006f), ledMat);
            MeshRenderer statusLedRenderer = ledObj.GetComponent<MeshRenderer>();

            // Mini Holographic Reflex Sight on top of the slide
            CreatePart("HoloBase", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0f, 0.045f, -0.032f), Vector3.zero, new Vector3(0.034f, 0.010f, 0.042f), alloyMat);
            CreatePart("HoloFrameL", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(-0.016f, 0.060f, -0.032f), Vector3.zero, new Vector3(0.004f, 0.024f, 0.030f), alloyMat);
            CreatePart("HoloFrameR", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0.016f, 0.060f, -0.032f), Vector3.zero, new Vector3(0.004f, 0.024f, 0.030f), alloyMat);
            CreatePart("HoloFrameTop", PrimitiveType.Cube, slideRoot.transform,
                new Vector3(0f, 0.072f, -0.032f), Vector3.zero, new Vector3(0.036f, 0.004f, 0.030f), alloyMat);
            CreatePart("HoloDot", PrimitiveType.Sphere, slideRoot.transform,
                new Vector3(0f, 0.060f, -0.032f), Vector3.zero, new Vector3(0.004f, 0.004f, 0.004f), energyMat);

            // === Barrel & High-Visibility Safety Tip ===
            CreatePart("BarrelShroud", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.015f, 0.150f), new Vector3(90f, 0f, 0f), new Vector3(0.030f, 0.048f, 0.030f), alloyMat);
            CreatePart("SafetyTip", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.015f, 0.204f), new Vector3(90f, 0f, 0f), new Vector3(0.035f, 0.014f, 0.035f), safetyTipMat);

            // === Muzzle Point, Flash Mesh, Light & Spark Particles ===
            GameObject muzzleObj = new GameObject("MuzzlePoint");
            muzzleObj.transform.SetParent(root.transform, false);
            muzzleObj.transform.localPosition = new Vector3(0f, 0.015f, 0.224f);
            MuzzlePoint = muzzleObj.transform;

            GameObject flashVisual = new GameObject("MuzzleFlashGroup");
            flashVisual.transform.SetParent(muzzleObj.transform, false);
            CreatePart("FlashCore", PrimitiveType.Sphere, flashVisual.transform,
                new Vector3(0f, 0f, 0.022f), Vector3.zero, new Vector3(0.042f, 0.042f, 0.095f), flashMat);
            CreatePart("FlashCrossH", PrimitiveType.Cube, flashVisual.transform,
                new Vector3(0f, 0f, 0.018f), Vector3.zero, new Vector3(0.11f, 0.014f, 0.014f), flashMat);
            CreatePart("FlashCrossV", PrimitiveType.Cube, flashVisual.transform,
                new Vector3(0f, 0f, 0.018f), Vector3.zero, new Vector3(0.014f, 0.11f, 0.014f), flashMat);
            flashVisual.SetActive(false);

            GameObject lightObj = new GameObject("MuzzleLight");
            lightObj.transform.SetParent(muzzleObj.transform, false);
            Light muzzleLight = lightObj.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = energyAccentColor;
            muzzleLight.intensity = 2.8f;
            muzzleLight.range = 2.0f;
            muzzleLight.enabled = false;

            ParticleSystem muzzleParticles = CreateMuzzleSparkParticles(muzzleObj.transform, energyAccentColor);

            FirstPersonWeaponRig rig = GetComponent<FirstPersonWeaponRig>();
            if (rig != null)
            {
                rig.RegisterBlasterParts(
                    MuzzlePoint,
                    flashVisual,
                    muzzleLight,
                    muzzleParticles,
                    slideRoot.transform,
                    magRoot.transform,
                    statusLedRenderer);
            }
        }

        private static ParticleSystem CreateMuzzleSparkParticles(Transform parent, Color sparkColor)
        {
            GameObject psObj = new GameObject("MuzzleSparks");
            psObj.transform.SetParent(parent, false);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.startColor = new ParticleSystem.MinMaxGradient(sparkColor, Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.012f;

            ParticleSystemRenderer psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.sharedMaterial = CreateUnlitMaterial(sparkColor);
                psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
            }

            return ps;
        }

        private static GameObject CreatePart(
            string partName,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(primitive);
            obj.name = partName;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = Quaternion.Euler(localEuler);
            obj.transform.localScale = localScale;

            Collider col = obj.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return obj;
        }

        private static Material CreateLitMaterial(Color baseColor, bool emissive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }

            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseColor * 2.2f);
            }

            return mat;
        }

        private static Material CreateUnlitMaterial(Color baseColor)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }

            return mat;
        }
    }
}
