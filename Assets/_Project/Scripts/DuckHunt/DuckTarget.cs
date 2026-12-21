using System;
using ARLaserTag.Core;
using TMPro;
using UnityEngine;

namespace ARLaserTag.DuckHunt
{
    public enum DuckVariant
    {
        MallardGreen = 0, // 100 pts
        BlueSpeedster = 1, // 200 pts
        GoldenBonus = 2,   // 500 pts + 2s bonus
        CrimsonAce = 3,    // 350 pts agile weaving ace (Wave 2+)
        DecoyRaven = 4     // -150 pts trap bird (Wave 3+ — don't shoot!)
    }

    /// <summary>
    /// Controls an individual 3D flying duck in AR space:
    /// - Smooth curved room flight around the player's AR position with banking & wing flapping.
    /// - Generous hitbox collider for satisfying mobile AR shooting.
    /// - Dramatic Duck Hunt hit-freeze, feather particle burst, spinning fall, and floating score popup!
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class DuckTarget : MonoBehaviour
    {
        public DuckVariant Variant { get; private set; }
        public int NetworkDuckId { get; private set; } = -1;
        public int BasePoints { get; private set; }
        public float TimeBonusSeconds { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsAlive { get; private set; } = true;

        public event Action<DuckTarget> OnDuckEscaped;

        private Transform _wingLeftPivot;
        private Transform _wingRightPivot;
        private Transform _visualRoot;
        private Camera _arCamera;
        private SphereCollider _collider;

        private Vector3 _anchorCenter;
        private Vector3 _arenaForward = Vector3.forward;
        private bool _restrictToFront180;
        private int _sweepSide = 1;
        private Vector3 _currentTargetWaypoint;
        private Vector3 _velocity;
        private float _flightSpeed;
        private float _wingFlapSpeed;
        private float _wingPhase;
        private float _bobPhase;
        private float _ageSeconds;
        private float _maxLifetimeSeconds;
        private bool _isEscaping;

        private const float MinSafeOrbitRadius = 7.2f;
        private const float MaxOrbitRadius = 15.0f;

        // Hit & fall animation state
        private bool _isShot;
        private float _shotElapsed;
        private Vector3 _fallVelocity;
        private Color _featherColor = new Color(0.55f, 0.36f, 0.22f, 1f);

        // Deterministic multiplayer flight state (so every connected phone sees the exact same duck path!)
        private bool _useDeterministicFlight;
        private float _detStartAngleDeg;
        private float _detAngularVelDeg;
        private float _detRadius;
        private float _detBaseHeight;
        private float _detBobAmp;
        private float _detSeed;

        public void ConfigureDeterministicNetworkFlight(int duckId, float seed, Vector3 startPos, Vector3 center, float speedMultiplier, bool is180)
        {
            NetworkDuckId = duckId;
            _useDeterministicFlight = true;
            _detSeed = seed;
            _anchorCenter = center;
            Vector3 rel = startPos - center;
            _detRadius = Mathf.Clamp(new Vector2(rel.x, rel.z).magnitude, 9.0f, 15.0f);
            _detBaseHeight = Mathf.Clamp(rel.y, 1.4f, 4.8f);
            _detStartAngleDeg = Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg;
            float dirSign = (_detStartAngleDeg >= 0f) ? -1f : 1f;
            float baseDegPerSec = (is180 ? 22f : 28f) * speedMultiplier * (0.85f + (seed % 0.35f));
            _detAngularVelDeg = dirSign * baseDegPerSec;
            _detBobAmp = 0.45f + (seed * 1.7f % 0.35f);
            _maxLifetimeSeconds = 11.5f;
        }

        public void Initialize(
            DuckVariant variant,
            Camera arCamera,
            Vector3 playerCenter,
            float speedMultiplier,
            Transform visualRoot,
            Transform wingLeftPivot,
            Transform wingRightPivot,
            Color featherColor,
            bool restrictToFront180 = false,
            Vector3? arenaForward = null)
        {
            Variant = variant;
            _arCamera = arCamera;
            _anchorCenter = playerCenter;
            _visualRoot = visualRoot;
            _wingLeftPivot = wingLeftPivot;
            _wingRightPivot = wingRightPivot;
            _featherColor = featherColor;
            _restrictToFront180 = restrictToFront180;
            _arenaForward = arenaForward.HasValue && arenaForward.Value.sqrMagnitude > 0.001f
                ? Vector3.ProjectOnPlane(arenaForward.Value, Vector3.up).normalized
                : Vector3.forward;
            if (_arenaForward.sqrMagnitude < 0.001f) _arenaForward = Vector3.forward;

            // Start sweeping toward opposite side of the front arc
            Vector3 right = Vector3.Cross(Vector3.up, _arenaForward).normalized;
            float spawnSideDot = Vector3.Dot(transform.position - _anchorCenter, right);
            _sweepSide = spawnSideDot >= 0f ? -1 : 1;

            switch (variant)
            {
                case DuckVariant.BlueSpeedster:
                    DisplayName = "CANARD BLEU";
                    BasePoints = 200;
                    TimeBonusSeconds = 0f;
                    _flightSpeed = UnityEngine.Random.Range(4.0f, 5.2f) * speedMultiplier;
                    _wingFlapSpeed = 17f;
                    _maxLifetimeSeconds = 11.0f;
                    break;

                case DuckVariant.GoldenBonus:
                    DisplayName = "CANARD DORÉ (+2s)";
                    BasePoints = 500;
                    TimeBonusSeconds = 2.0f;
                    _flightSpeed = UnityEngine.Random.Range(4.8f, 6.0f) * speedMultiplier;
                    _wingFlapSpeed = 20f;
                    _maxLifetimeSeconds = 9.5f;
                    break;

                case DuckVariant.CrimsonAce:
                    DisplayName = "CANARD ROYAL";
                    BasePoints = 350;
                    TimeBonusSeconds = 0.5f;
                    _flightSpeed = UnityEngine.Random.Range(4.5f, 5.6f) * speedMultiplier;
                    _wingFlapSpeed = 19f;
                    _maxLifetimeSeconds = 10.0f;
                    break;

                case DuckVariant.DecoyRaven:
                    DisplayName = "CORBEAU PIÈGE";
                    BasePoints = -150;
                    TimeBonusSeconds = 0f;
                    _flightSpeed = UnityEngine.Random.Range(3.2f, 4.3f) * speedMultiplier;
                    _wingFlapSpeed = 12f;
                    _maxLifetimeSeconds = 10.5f;
                    break;

                default:
                    DisplayName = "CANARD COLVERT";
                    BasePoints = 100;
                    TimeBonusSeconds = 0f;
                    _flightSpeed = UnityEngine.Random.Range(3.0f, 4.0f) * speedMultiplier;
                    _wingFlapSpeed = 14f;
                    _maxLifetimeSeconds = 13.0f;
                    break;
            }

            _collider = GetComponent<SphereCollider>();
            _collider.radius = 0.68f;
            _collider.center = new Vector3(0f, 0.05f, 0.05f);
            _collider.isTrigger = false;

            _wingPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            PickNextWaypoint();
            Vector3 initialDir = (_currentTargetWaypoint - transform.position).normalized;
            _velocity = initialDir * _flightSpeed;
            if (_velocity.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
            }
        }

        public void OnHit(int awardedPoints, int comboMultiplier, string customPopupLabel = null)
        {
            if (!IsAlive || _isShot)
            {
                return;
            }

            IsAlive = false;
            _isShot = true;
            _shotElapsed = 0f;
            _fallVelocity = new Vector3(_velocity.x * 0.25f, 0.9f, _velocity.z * 0.25f);

            if (_collider != null)
            {
                _collider.enabled = false;
            }

            SpawnFeatherBurst(transform.position, _featherColor);
            SpawnFloatingScorePopup(transform.position + Vector3.up * 0.25f, awardedPoints, comboMultiplier, TimeBonusSeconds > 0f, customPopupLabel);
        }

        private void Update()
        {
            if (_isShot)
            {
                UpdateShotFallAnimation();
                return;
            }

            UpdateFlight();
            UpdateWingFlap();
        }

        private void UpdateFlight()
        {
            _ageSeconds += Time.deltaTime;

            if (_useDeterministicFlight)
            {
                float t = _ageSeconds;
                float angleDeg;
                if (_restrictToFront180)
                {
                    // Smooth ping-pong sweep cleanly across the front 180° arc (-60°..+60°) identically on all phones!
                    float sweepFreq = Mathf.Abs(_detAngularVelDeg) / 62f;
                    angleDeg = Mathf.Sin(t * sweepFreq + _detSeed) * 60f;
                }
                else
                {
                    angleDeg = _detStartAngleDeg + _detAngularVelDeg * t;
                }

                float rad = angleDeg * Mathf.Deg2Rad;
                float radius = _detRadius + Mathf.Sin(t * 0.9f + _detSeed * 2.1f) * 1.4f;
                float y = _anchorCenter.y + _detBaseHeight + Mathf.Sin(t * 2.2f + _detSeed * 3.3f) * _detBobAmp;
                if (t >= _maxLifetimeSeconds)
                {
                    y += (t - _maxLifetimeSeconds) * 4.5f;
                }

                Vector3 prevPos = transform.position;
                Vector3 nextPos = new Vector3(
                    _anchorCenter.x + Mathf.Sin(rad) * radius,
                    y,
                    _anchorCenter.z + Mathf.Cos(rad) * radius);
                Vector3 delta = nextPos - prevPos;
                _velocity = Time.deltaTime > 0.0001f ? delta / Time.deltaTime : _velocity;
                transform.position = nextPos;
                if (delta.sqrMagnitude > 0.00001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), Time.deltaTime * 8f);
                }

                if (t >= _maxLifetimeSeconds + 2.2f)
                {
                    IsAlive = false;
                    OnDuckEscaped?.Invoke(this);
                    Destroy(gameObject);
                }
                return;
            }

            if (_arCamera != null)
            {
                // Follow player smoothly if they walk across the room
                _anchorCenter = Vector3.Lerp(_anchorCenter, _arCamera.transform.position, Time.deltaTime * 0.4f);
            }

            if (!_isEscaping && _ageSeconds >= _maxLifetimeSeconds)
            {
                _isEscaping = true;
                _currentTargetWaypoint = transform.position + (_velocity.normalized * 6f) + Vector3.up * 8f;
            }

            Vector3 toTarget = _currentTargetWaypoint - transform.position;
            if (!_isEscaping && toTarget.magnitude < 1.6f)
            {
                PickNextWaypoint();
                toTarget = _currentTargetWaypoint - transform.position;
            }

            Vector3 desiredVel = toTarget.normalized * (_isEscaping ? _flightSpeed * 1.45f : _flightSpeed);
            float bobFreq = Variant == DuckVariant.CrimsonAce ? 5.2f : 3.2f;
            float bobAmp = Variant == DuckVariant.CrimsonAce ? 1.55f : 0.65f;
            desiredVel.y += Mathf.Sin(Time.time * bobFreq + _bobPhase) * bobAmp;

            Vector3 prevVel = _velocity;
            _velocity = Vector3.Lerp(_velocity, desiredVel, Time.deltaTime * 2.2f);
            transform.position += _velocity * Time.deltaTime;

            // Enforce minimum safe distance ring (7.2m+) so ducks NEVER fly right into the player's face!
            if (!_isEscaping)
            {
                Vector3 horizOffset = transform.position - _anchorCenter;
                horizOffset.y = 0f;
                float horizDist = horizOffset.magnitude;
                if (horizDist < MinSafeOrbitRadius)
                {
                    Vector3 pushDir = horizDist > 0.01f ? (horizOffset / horizDist) : Vector3.forward;
                    Vector3 pos = transform.position;
                    pos.x = _anchorCenter.x + pushDir.x * MinSafeOrbitRadius;
                    pos.z = _anchorCenter.z + pushDir.z * MinSafeOrbitRadius;
                    transform.position = pos;
                }
            }

            if (_velocity.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                // Bank naturally into turns
                Vector3 cross = Vector3.Cross(prevVel.normalized, _velocity.normalized);
                float bankAngle = Mathf.Clamp(-cross.y * 550f, -35f, 35f);
                targetRot *= Quaternion.Euler(0f, 0f, bankAngle);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6f);
            }

            if (_isEscaping && _ageSeconds >= _maxLifetimeSeconds + 2.6f)
            {
                IsAlive = false;
                OnDuckEscaped?.Invoke(this);
                Destroy(gameObject);
            }
        }

        private void UpdateWingFlap()
        {
            _wingPhase += Time.deltaTime * _wingFlapSpeed;
            float angle = Mathf.Sin(_wingPhase) * 46f;

            if (_wingLeftPivot != null)
            {
                _wingLeftPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            if (_wingRightPivot != null)
            {
                _wingRightPivot.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }

        private void UpdateShotFallAnimation()
        {
            _shotElapsed += Time.deltaTime;

            // Classic Duck Hunt: brief surprised mid-air stall (0.14s) then spinning plummet!
            if (_shotElapsed < 0.14f)
            {
                if (_visualRoot != null)
                {
                    _visualRoot.localScale = Vector3.one * (1f + Mathf.Sin(_shotElapsed / 0.14f * Mathf.PI) * 0.25f);
                }
                return;
            }

            _fallVelocity.y -= 9.8f * Time.deltaTime;
            transform.position += _fallVelocity * Time.deltaTime;
            transform.Rotate(new Vector3(380f, 520f, 260f) * Time.deltaTime, Space.Self);

            if (_shotElapsed >= 1.45f)
            {
                Destroy(gameObject);
            }
        }

        private void PickNextWaypoint()
        {
            if (_restrictToFront180)
            {
                // Mode 180°: sweep gracefully left <-> right strictly in front of the player (-54°..+54°)
                // so the player NEVER has to turn around behind them!
                float targetAngleDeg = _sweepSide * UnityEngine.Random.Range(18f, 54f);
                _sweepSide = -_sweepSide;

                Vector3 dir = Quaternion.Euler(0f, targetAngleDeg, 0f) * _arenaForward;
                float radius = UnityEngine.Random.Range(9.2f, MaxOrbitRadius);
                float heightOffset = UnityEngine.Random.Range(1.4f, 4.8f);
                _currentTargetWaypoint = _anchorCenter + dir * radius + Vector3.up * heightOffset;
                return;
            }

            // Mode 360°: advance tangentially around the player by 55°–115° at 8.2m to 14.5m away
            Vector3 currentFlat = transform.position - _anchorCenter;
            currentFlat.y = 0f;
            float currentAngleDeg = currentFlat.sqrMagnitude > 0.01f
                ? Mathf.Atan2(currentFlat.z, currentFlat.x) * Mathf.Rad2Deg
                : UnityEngine.Random.Range(0f, 360f);

            float turnSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            float nextAngleDeg = currentAngleDeg + turnSign * UnityEngine.Random.Range(55f, 115f);
            float radius360 = UnityEngine.Random.Range(8.2f, MaxOrbitRadius - 0.5f);
            float height360 = UnityEngine.Random.Range(1.2f, 4.4f);

            float rad = nextAngleDeg * Mathf.Deg2Rad;
            _currentTargetWaypoint = _anchorCenter + new Vector3(
                Mathf.Cos(rad) * radius360,
                height360,
                Mathf.Sin(rad) * radius360);
        }

        private static void SpawnFeatherBurst(Vector3 pos, Color featherColor)
        {
            GameObject psGo = new GameObject("DuckFeathersBurst");
            psGo.transform.position = pos;

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.gravityModifier = 0.28f;
            main.startColor = new ParticleSystem.MinMaxGradient(featherColor, Color.white);
            main.maxParticles = 28;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = GetSharedFeatherMaterial(featherColor);
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            ps.Emit(24);
            Destroy(psGo, 1.6f);
        }

        private static readonly System.Collections.Generic.Dictionary<Color32, Material> SharedFeatherMaterials
            = new System.Collections.Generic.Dictionary<Color32, Material>(8);

        private static Material GetSharedFeatherMaterial(Color color)
        {
            Color32 key = color;
            if (SharedFeatherMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            SharedFeatherMaterials[key] = m;
            return m;
        }

        private void SpawnFloatingScorePopup(Vector3 pos, int points, int combo, bool hasTimeBonus, string customLabel = null)
        {
            GameObject popupGo = new GameObject("ScorePopup");
            popupGo.transform.position = pos;
            popupGo.transform.localScale = Vector3.one * 0.17f;

            TextMeshPro tmp = popupGo.AddComponent<TextMeshPro>();
            if (!string.IsNullOrEmpty(customLabel))
            {
                tmp.text = customLabel;
                tmp.color = new Color(1.0f, 0.72f, 0.24f, 1f);
            }
            else if (points < 0)
            {
                tmp.text = $"{points} PTS\n{LocalizationManager.Get("trap_popup")}";
                tmp.color = new Color(1.0f, 0.22f, 0.18f, 1f);
            }
            else
            {
                string bonusTxt = hasTimeBonus ? $" +{TimeBonusSeconds:0.#}s!" : "";
                string comboTxt = combo > 1 ? $"\nCOMBO x{combo}" : "";
                tmp.text = $"+{points}{bonusTxt}{comboTxt}";
                tmp.color = Variant == DuckVariant.GoldenBonus
                    ? new Color(1.0f, 0.85f, 0.15f, 1f)
                    : (Variant == DuckVariant.CrimsonAce
                        ? new Color(1.0f, 0.42f, 0.45f, 1f)
                        : (combo > 1 ? new Color(0.25f, 1.0f, 0.55f, 1f) : Color.white));
            }
            tmp.fontSize = 30f;
            tmp.alignment = TextAlignmentOptions.Center;

            FloatingPopupBehavior anim = popupGo.AddComponent<FloatingPopupBehavior>();
            anim.Initialize(_arCamera);
        }
    }

    internal class FloatingPopupBehavior : MonoBehaviour
    {
        private Camera _cam;
        private float _elapsed;

        public void Initialize(Camera cam) => _cam = cam;

        private void Update()
        {
            _elapsed += Time.deltaTime;
            transform.position += Vector3.up * (0.65f * Time.deltaTime);

            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                Vector3 toCam = transform.position - _cam.transform.position;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }

            if (_elapsed >= 1.15f)
            {
                Destroy(gameObject);
            }
        }
    }
}
