using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Renders a glowing sci-fi laser tracer beam and impact flash from the weapon muzzle
    /// toward the center-screen aim target. Reuses a single LineRenderer & impact spark to avoid GC spikes.
    /// </summary>
    public class LaserBeamVFX : MonoBehaviour
    {
        private LineRenderer _lineRenderer;
        private Material _beamMaterial;
        private GameObject _impactGlow;
        private Material _impactMaterial;

        private float _activeTimer;
        private float _totalDuration = 0.08f;
        private Color _baseColor = new Color(0.05f, 0.90f, 1.0f, 1f);
        private float _baseWidth = 0.012f;

        private void Awake()
        {
            BuildBeamRenderer();
            BuildImpactGlow();
            SetVisualsActive(false);
        }

        private void Update()
        {
            if (_activeTimer <= 0f)
            {
                return;
            }

            _activeTimer -= Time.deltaTime;
            if (_activeTimer <= 0f)
            {
                SetVisualsActive(false);
                return;
            }

            float alpha = Mathf.Clamp01(_activeTimer / Mathf.Max(0.001f, _totalDuration));
            UpdateFade(alpha);
        }

        public void SpawnBeam(Vector3 startWorldPos, Vector3 endWorldPos, WeaponConfigSO config, bool showImpactFlash)
        {
            _baseColor = config != null ? config.beamColor : new Color(0.05f, 0.90f, 1.0f, 1f);
            _baseWidth = config != null ? config.beamWidth : 0.012f;
            _totalDuration = config != null ? config.beamDuration : 0.08f;
            _activeTimer = _totalDuration;

            if (_lineRenderer != null)
            {
                _lineRenderer.positionCount = 2;
                _lineRenderer.SetPosition(0, startWorldPos);
                _lineRenderer.SetPosition(1, endWorldPos);
                _lineRenderer.startWidth = _baseWidth;
                _lineRenderer.endWidth = _baseWidth * 0.45f;
                _lineRenderer.enabled = true;
            }

            if (_impactGlow != null)
            {
                _impactGlow.transform.position = endWorldPos;
                _impactGlow.SetActive(showImpactFlash);
            }

            UpdateFade(1f);
        }

        private void UpdateFade(float alpha)
        {
            if (_lineRenderer != null)
            {
                Color startCol = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
                Color endCol = new Color(1f, 1f, 1f, alpha * 0.9f);
                _lineRenderer.startColor = startCol;
                _lineRenderer.endColor = endCol;
                _lineRenderer.startWidth = _baseWidth * (0.4f + 0.6f * alpha);
                _lineRenderer.endWidth = _baseWidth * 0.45f * alpha;
            }

            if (_beamMaterial != null)
            {
                SetMaterialColor(_beamMaterial, new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha));
            }

            if (_impactGlow != null && _impactGlow.activeSelf)
            {
                float scale = Mathf.Lerp(0.02f, 0.11f, alpha);
                _impactGlow.transform.localScale = Vector3.one * scale;
                if (_impactMaterial != null)
                {
                    SetMaterialColor(_impactMaterial, new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha));
                }
            }
        }

        private void SetVisualsActive(bool active)
        {
            if (_lineRenderer != null)
            {
                _lineRenderer.enabled = active;
            }

            if (_impactGlow != null)
            {
                _impactGlow.SetActive(active);
            }
        }

        private void BuildBeamRenderer()
        {
            GameObject beamGo = new GameObject("LaserBeamLine");
            beamGo.transform.SetParent(transform, false);

            _lineRenderer = beamGo.AddComponent<LineRenderer>();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineRenderer.receiveShadows = false;
            _lineRenderer.numCapVertices = 4;

            _beamMaterial = CreateUnlitMaterial(_baseColor);
            _lineRenderer.sharedMaterial = _beamMaterial;
        }

        private void BuildImpactGlow()
        {
            _impactGlow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _impactGlow.name = "LaserImpactGlow";
            _impactGlow.transform.SetParent(transform, false);
            _impactGlow.transform.localScale = Vector3.one * 0.08f;

            Collider col = _impactGlow.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer mr = _impactGlow.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                _impactMaterial = CreateUnlitMaterial(_baseColor);
                mr.sharedMaterial = _impactMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = new Material(shader);
            SetMaterialColor(mat, color);
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
        }

        private void OnDestroy()
        {
            if (_beamMaterial != null) Destroy(_beamMaterial);
            if (_impactMaterial != null) Destroy(_impactMaterial);
        }
    }
}
