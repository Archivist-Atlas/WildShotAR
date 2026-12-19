using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace ARLaserTag.BallTrap
{
    /// <summary>
    /// Individual flying 3D clay pigeon disc with ballistic parabolic trajectory,
    /// rapid aerodynamic spin, and 3D shattering clay shard explosion when hit.
    /// </summary>
    public class ClayPigeonTarget : MonoBehaviour
    {
        public bool IsAlive { get; private set; } = true;
        public bool IsBonusGold { get; private set; }
        public int BasePoints => IsBonusGold ? 200 : 100;

        public event Action<ClayPigeonTarget> OnClayMissed;

        private Vector3 _velocity;
        private float _gravity = -4.2f;
        private float _elapsed;
        private float _maxLifetime = 4.6f;
        private Transform _discVisual;
        private Camera _playerCam;
        private Color _shardColor;

        public void Initialize(
            Vector3 startPos,
            Vector3 initialVelocity,
            float gravity,
            bool isBonusGold,
            Camera playerCam,
            Material topMat,
            Material rimMat)
        {
            transform.position = startPos;
            _velocity = initialVelocity;
            _gravity = gravity;
            IsBonusGold = isBonusGold;
            _playerCam = playerCam;
            _shardColor = isBonusGold ? new Color(1.0f, 0.84f, 0.14f, 1f) : new Color(1.0f, 0.36f, 0.06f, 1f);
            IsAlive = true;

            BuildDiscVisual(topMat, rimMat);

            // Generous sphere hitbox for satisfying 12-gauge shotgun spread hits at 12-22m
            SphereCollider col = gameObject.AddComponent<SphereCollider>();
            col.radius = 0.58f;
            col.isTrigger = false;
        }

        private void BuildDiscVisual(Material topMat, Material rimMat)
        {
            GameObject visual = new GameObject("ClayDiscVisual");
            visual.transform.SetParent(transform, false);
            _discVisual = visual.transform;

            // Domed top disc (fluorescent orange or gold)
            GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            top.name = "ClayTop";
            top.transform.SetParent(_discVisual, false);
            top.transform.localScale = new Vector3(0.76f, 0.048f, 0.76f);
            Destroy(top.GetComponent<Collider>());
            top.GetComponent<Renderer>().sharedMaterial = topMat;

            // Upper dome ridge
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dome.name = "ClayDome";
            dome.transform.SetParent(_discVisual, false);
            dome.transform.localPosition = new Vector3(0f, 0.036f, 0f);
            dome.transform.localScale = new Vector3(0.50f, 0.032f, 0.50f);
            Destroy(dome.GetComponent<Collider>());
            dome.GetComponent<Renderer>().sharedMaterial = topMat;

            // Dark charcoal underside rim for authentic clay pigeon contrast against blue sky
            GameObject bottom = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bottom.name = "ClayRim";
            bottom.transform.SetParent(_discVisual, false);
            bottom.transform.localPosition = new Vector3(0f, -0.028f, 0f);
            bottom.transform.localScale = new Vector3(0.79f, 0.025f, 0.79f);
            Destroy(bottom.GetComponent<Collider>());
            bottom.GetComponent<Renderer>().sharedMaterial = rimMat;

            // Tilt disc slightly into the flight path like a real thrown skeet target
            _discVisual.localRotation = Quaternion.Euler(18f, 0f, -12f);
        }

        private void Update()
        {
            if (!IsAlive) return;

            float dt = Time.deltaTime;
            _elapsed += dt;

            _velocity.y += _gravity * dt;
            transform.position += _velocity * dt;

            if (_discVisual != null)
            {
                _discVisual.Rotate(Vector3.up, 620f * dt, Space.Self);
            }

            if (_elapsed >= _maxLifetime || transform.position.y < -0.25f)
            {
                IsAlive = false;
                OnClayMissed?.Invoke(this);
                Destroy(gameObject);
            }
        }

        public void OnShattered(int awardedPoints, int combo)
        {
            if (!IsAlive) return;
            IsAlive = false;

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            if (_discVisual != null) _discVisual.gameObject.SetActive(false);

            SpawnShatterShards(transform.position);
            SpawnScorePopup(transform.position, awardedPoints, combo);

            Destroy(gameObject, 0.1f);
        }

        private static readonly System.Collections.Generic.Dictionary<Color32, Material> SharedShardMaterials
            = new System.Collections.Generic.Dictionary<Color32, Material>(4);

        private static Material GetSharedShardMaterial(Color color)
        {
            Color32 key = color;
            if (SharedShardMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader urp = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = new Material(urp) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            SharedShardMaterials[key] = m;
            return m;
        }

        private void SpawnShatterShards(Vector3 origin)
        {
            GameObject burstRoot = new GameObject("ClayShatterBurst");
            burstRoot.transform.position = origin;

            Material shardMat = GetSharedShardMaterial(_shardColor);

            // 16 spinning 3D orange clay fragments + central dust puff
            for (int i = 0; i < 16; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.transform.SetParent(burstRoot.transform, false);
                Destroy(shard.GetComponent<Collider>());
                shard.transform.localScale = new Vector3(
                    UnityEngine.Random.Range(0.06f, 0.14f),
                    UnityEngine.Random.Range(0.02f, 0.045f),
                    UnityEngine.Random.Range(0.06f, 0.13f));
                shard.GetComponent<Renderer>().sharedMaterial = shardMat;

                ClayShardMover mover = shard.AddComponent<ClayShardMover>();
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f + 0.15f;
                mover.Initialize(dir * UnityEngine.Random.Range(3.2f, 7.8f) + _velocity * 0.25f);
            }

            Destroy(burstRoot, 1.35f);
        }

        private void SpawnScorePopup(Vector3 pos, int points, int combo)
        {
            GameObject popGo = new GameObject("ClayScorePopup");
            popGo.transform.position = pos + Vector3.up * 0.35f;

            TextMeshPro tmp = popGo.AddComponent<TextMeshPro>();
            tmp.text = combo > 1 ? $"+{points}\nx{combo}!" : $"+{points}";
            tmp.fontSize = IsBonusGold ? 7.2f : 5.6f;
            tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = IsBonusGold ? new Color(1.0f, 0.88f, 0.18f, 1f) : new Color(1.0f, 0.56f, 0.16f, 1f);

            ClayPopupAnimator anim = popGo.AddComponent<ClayPopupAnimator>();
            anim.Initialize(_playerCam);
            Destroy(popGo, 0.95f);
        }
    }

    internal class ClayShardMover : MonoBehaviour
    {
        private Vector3 _vel;
        private Vector3 _spin;

        public void Initialize(Vector3 vel)
        {
            _vel = vel;
            _spin = UnityEngine.Random.insideUnitSphere * 720f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _vel.y -= 9.8f * dt;
            transform.position += _vel * dt;
            transform.Rotate(_spin * dt, Space.Self);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.zero, dt * 1.4f);
        }
    }

    internal class ClayPopupAnimator : MonoBehaviour
    {
        private Camera _cam;
        private float _t;
        private TMP_Text _txt;

        public void Initialize(Camera cam)
        {
            _cam = cam;
            _txt = GetComponent<TMP_Text>();
        }

        private void Update()
        {
            _t += Time.deltaTime;
            transform.position += Vector3.up * (1.8f * Time.deltaTime);
            if (_cam != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
            }
            if (_txt != null)
            {
                Color c = _txt.color;
                c.a = Mathf.Clamp01(1f - _t / 0.9f);
                _txt.color = c;
            }
        }
    }
}
