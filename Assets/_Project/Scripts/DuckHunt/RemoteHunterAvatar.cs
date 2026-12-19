using TMPro;
using UnityEngine;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Stylized articulated 3D Hunter standing beside the local player in Multiplayer Duck Hunt 3D.
    /// Smoothly rotates upper body, head, and double-barrel shotgun to mirror the rival player's
    /// live aim orientation, shows their live nameplate + score, and plays a 3D muzzle flash + recoil on shots!
    /// </summary>
    public class RemoteHunterAvatar : MonoBehaviour
    {
        public ulong ClientId { get; private set; }

        private Transform _upperBody;
        private Transform _gunPivot;
        private GameObject _muzzleFlash;
        private TextMeshPro _nameScoreText;
        private Camera _localCam;

        private float _targetYaw;
        private float _targetPitch;
        private float _currentYaw;
        private float _currentPitch;
        private float _recoilKick;
        private float _muzzleTimer;

        public void Initialize(ulong clientId, string playerName, Color accentColor, Vector3 standPosition, Camera localCam)
        {
            ClientId = clientId;
            _localCam = localCam;
            transform.position = standPosition;

            BuildHunterModel(accentColor);
            UpdateLabel(playerName, 0);
        }

        public void SetAimAngles(float yawDeg, float pitchDeg)
        {
            _targetYaw = yawDeg;
            _targetPitch = Mathf.Clamp(pitchDeg, -30f, 75f);
        }

        public void UpdateLabel(string playerName, int score)
        {
            if (_nameScoreText != null)
            {
                _nameScoreText.text = $"{playerName.ToUpperInvariant()}\n<color=#FFD84D>{score} PTS</color>";
            }
        }

        public void TriggerRemoteShotVfx()
        {
            _recoilKick = 1f;
            _muzzleTimer = 0.08f;
            if (_muzzleFlash != null) _muzzleFlash.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, dt * 14f);
            _currentPitch = Mathf.Lerp(_currentPitch, _targetPitch, dt * 14f);

            // Base body rotates gently toward yaw; upper torso + shotgun pitch up at flying ducks!
            transform.rotation = Quaternion.Euler(0f, _currentYaw * 0.55f, 0f);
            if (_upperBody != null)
            {
                _upperBody.localRotation = Quaternion.Euler(0f, _currentYaw * 0.45f, 0f);
            }

            if (_recoilKick > 0f)
            {
                _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 7f);
            }

            if (_gunPivot != null)
            {
                _gunPivot.localRotation = Quaternion.Euler(-_currentPitch - _recoilKick * 12f, 0f, 0f);
                _gunPivot.localPosition = new Vector3(0.24f, 0.44f, 0.16f - _recoilKick * 0.07f);
            }

            if (_muzzleTimer > 0f)
            {
                _muzzleTimer -= dt;
                if (_muzzleTimer <= 0f && _muzzleFlash != null) _muzzleFlash.SetActive(false);
            }

            if (_nameScoreText != null && _localCam != null)
            {
                _nameScoreText.transform.rotation = Quaternion.LookRotation(_nameScoreText.transform.position - _localCam.transform.position);
            }
        }

        private void BuildHunterModel(Color accentColor)
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material Make(Color col, Color? emiss = null)
            {
                Material m = new Material(urp) { color = col };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (emiss.HasValue && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emiss.Value);
                }
                return m;
            }

            Material matVest = Make(new Color(0.24f, 0.34f, 0.20f, 1f)); // Olive hunting vest
            Material matShirt = Make(Color.Lerp(new Color(0.55f, 0.20f, 0.14f, 1f), accentColor, 0.38f)); // Plaid / team accent
            Material matPants = Make(new Color(0.22f, 0.20f, 0.17f, 1f));
            Material matBoots = Make(new Color(0.14f, 0.10f, 0.08f, 1f));
            Material matSkin = Make(new Color(0.86f, 0.70f, 0.56f, 1f));
            Material matCap = Make(accentColor);
            Material matWood = Make(new Color(0.42f, 0.22f, 0.10f, 1f));
            Material matSteel = Make(new Color(0.16f, 0.18f, 0.22f, 1f));
            Material matFlash = Make(new Color(1.0f, 0.85f, 0.25f, 1f), new Color(3.2f, 2.2f, 0.4f, 1f));

            // Legs & Boots (standing on dock / ground at y = 0 local)
            CreateBox("LeftBoot", transform, new Vector3(-0.16f, 0.12f, 0.03f), new Vector3(0.18f, 0.24f, 0.28f), matBoots);
            CreateBox("RightBoot", transform, new Vector3(0.16f, 0.12f, 0.03f), new Vector3(0.18f, 0.24f, 0.28f), matBoots);
            CreateBox("LeftLeg", transform, new Vector3(-0.16f, 0.54f, 0f), new Vector3(0.19f, 0.64f, 0.20f), matPants);
            CreateBox("RightLeg", transform, new Vector3(0.16f, 0.54f, 0f), new Vector3(0.19f, 0.64f, 0.20f), matPants);

            // Articulated Upper Body Pivot
            GameObject upper = new GameObject("UpperBody");
            upper.transform.SetParent(transform, false);
            upper.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            _upperBody = upper.transform;

            CreateBox("TorsoVest", _upperBody, new Vector3(0f, 0.34f, 0f), new Vector3(0.48f, 0.64f, 0.28f), matVest);
            CreateBox("LeftShoulder", _upperBody, new Vector3(-0.30f, 0.44f, 0.12f), new Vector3(0.16f, 0.18f, 0.44f), matShirt);
            CreateBox("RightShoulder", _upperBody, new Vector3(0.30f, 0.44f, 0.08f), new Vector3(0.16f, 0.18f, 0.34f), matShirt);

            // Head & Hunting Cap
            CreateBox("Head", _upperBody, new Vector3(0f, 0.82f, 0.02f), new Vector3(0.28f, 0.30f, 0.28f), matSkin);
            CreateBox("CapCrown", _upperBody, new Vector3(0f, 0.96f, 0.01f), new Vector3(0.31f, 0.11f, 0.31f), matCap);
            CreateBox("CapBrim", _upperBody, new Vector3(0f, 0.92f, 0.20f), new Vector3(0.29f, 0.035f, 0.16f), matCap);

            // Articulated Double-Barrel Hunting Shotgun Pivot
            GameObject gunGo = new GameObject("HunterShotgunPivot");
            gunGo.transform.SetParent(_upperBody, false);
            gunGo.transform.localPosition = new Vector3(0.24f, 0.44f, 0.16f);
            _gunPivot = gunGo.transform;

            CreateBox("Stock", _gunPivot, new Vector3(0f, -0.04f, -0.10f), new Vector3(0.06f, 0.11f, 0.34f), matWood);
            CreateBox("Receiver", _gunPivot, new Vector3(0f, 0.01f, 0.12f), new Vector3(0.065f, 0.085f, 0.16f), matSteel);
            CreateBox("Forend", _gunPivot, new Vector3(0f, -0.02f, 0.30f), new Vector3(0.068f, 0.065f, 0.24f), matWood);
            CreateBox("BarrelL", _gunPivot, new Vector3(-0.02f, 0.03f, 0.56f), new Vector3(0.032f, 0.032f, 0.78f), matSteel);
            CreateBox("BarrelR", _gunPivot, new Vector3(0.02f, 0.03f, 0.56f), new Vector3(0.032f, 0.032f, 0.78f), matSteel);

            // 3D Muzzle Flash Sphere
            _muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _muzzleFlash.name = "MuzzleFlash";
            _muzzleFlash.transform.SetParent(_gunPivot, false);
            _muzzleFlash.transform.localPosition = new Vector3(0f, 0.03f, 0.99f);
            _muzzleFlash.transform.localScale = new Vector3(0.22f, 0.22f, 0.36f);
            Destroy(_muzzleFlash.GetComponent<Collider>());
            _muzzleFlash.GetComponent<Renderer>().sharedMaterial = matFlash;
            _muzzleFlash.SetActive(false);

            // Floating Nameplate + Live Score above hunter
            GameObject labelGo = new GameObject("HunterNameScore");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 2.22f, 0f);
            _nameScoreText = labelGo.AddComponent<TextMeshPro>();
            _nameScoreText.fontSize = 3.2f;
            _nameScoreText.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _nameScoreText.alignment = TextAlignmentOptions.Center;
            _nameScoreText.color = Color.white;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
