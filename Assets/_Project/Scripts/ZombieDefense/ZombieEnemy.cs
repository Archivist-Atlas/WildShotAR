using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace ARLaserTag.ZombieDefense
{
    public enum ZombieArchetype
    {
        Walker = 0,
        Runner = 1,
        Brute = 2
    }

    /// <summary>
    /// Rigged & PBR-textured 3D Zombie enemy for Tower Defense mode:
    /// - Instantiates the imported rigged FBX zombie model with 2048px Diffuse + Normal PBR maps.
    /// - Automatically normalizes height & snaps feet to y=0, then follows terrain height every frame!
    /// - Plays genuine Walk, Fury (attack/devour), and Dead skeletal animations via Legacy Animation.
    /// - Supports Walker, fast Runner, and towering armored Brute (with overhead HP bar).
    /// </summary>
    public class ZombieEnemy : MonoBehaviour
    {
        public bool IsAlive { get; private set; } = true;
        public ZombieArchetype Archetype { get; private set; }
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }
        public int PointValue { get; private set; }

        public event Action<ZombieEnemy> OnReachedPlayer;

        private Vector3 _targetPos;
        private Func<float, float, float> _groundHeightSampler;
        private float _moveSpeed;
        private float _animPhase;
        private bool _isDevouring;
        private Vector3 _devourAnchor;
        private float _devourTime;
        private Camera _playerCam;

        private Transform _visualRoot;
        private Transform _modelTransform;
        private readonly System.Collections.Generic.List<Transform> _footBones = new System.Collections.Generic.List<Transform>();
        private float _baseModelLocalY;
        private float _soleClearanceMeters = 0.08f;
        private Animation _legacyAnim;
        private bool _hasDeadClip;
        private Transform _hpBarFill;
        private Transform _hpBarRoot;
        private Renderer[] _bodyRenderers;
        private Color[] _origColors;
        private float _flashTimer;
        private float _targetModelHeight = 1.85f;

        public void Initialize(
            ZombieArchetype archetype,
            Vector3 spawnPos,
            Vector3 playerPos,
            Func<float, float, float> groundHeightSampler,
            float waveSpeedMult,
            float waveHpMult,
            Camera playerCam,
            GameObject zombieModelPrefab,
            AnimationClip walkClip,
            AnimationClip furyClip,
            AnimationClip deadClip,
            Material zombiePbrMat,
            float modelYawOffsetDeg = 0f)
        {
            Archetype = archetype;
            _groundHeightSampler = groundHeightSampler;
            _targetPos = new Vector3(playerPos.x, spawnPos.y, playerPos.z);
            _playerCam = playerCam;
            _animPhase = UnityEngine.Random.Range(0f, 6.28f);

            float groundY = SampleGround(spawnPos.x, spawnPos.z);
            transform.position = new Vector3(spawnPos.x, groundY, spawnPos.z);

            Vector3 initialDir = _targetPos - transform.position;
            initialDir.y = 0f;
            if (initialDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(initialDir.normalized, Vector3.up);
            }

            switch (archetype)
            {
                case ZombieArchetype.Runner:
                    MaxHealth = Mathf.RoundToInt(28 * waveHpMult);
                    _moveSpeed = UnityEngine.Random.Range(1.42f, 1.68f) * waveSpeedMult;
                    PointValue = 150;
                    _targetModelHeight = 1.72f;
                    break;
                case ZombieArchetype.Brute:
                    MaxHealth = Mathf.RoundToInt(105 * waveHpMult);
                    _moveSpeed = UnityEngine.Random.Range(0.82f, 0.98f) * waveSpeedMult;
                    PointValue = 300;
                    _targetModelHeight = 2.32f;
                    break;
                default:
                    MaxHealth = Mathf.RoundToInt(36 * waveHpMult);
                    _moveSpeed = UnityEngine.Random.Range(0.95f, 1.20f) * waveSpeedMult;
                    PointValue = 100;
                    _targetModelHeight = 1.88f;
                    break;
            }
            CurrentHealth = MaxHealth;
            IsAlive = true;

            BuildRiggedVisual(zombieModelPrefab, walkClip, furyClip, deadClip, zombiePbrMat, modelYawOffsetDeg);
            BuildHpBar(_targetModelHeight + 0.30f, archetype == ZombieArchetype.Brute);

            // Refined capsule hitbox matching visible torso + head closely for crisp aiming
            CapsuleCollider col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, _targetModelHeight * 0.52f, 0f);
            col.radius = archetype == ZombieArchetype.Brute ? 0.56f : 0.44f;
            col.height = _targetModelHeight * 1.04f;
        }

        private void BuildRiggedVisual(
            GameObject prefab,
            AnimationClip walkClip,
            AnimationClip furyClip,
            AnimationClip deadClip,
            Material pbrMat,
            float modelYawOffsetDeg)
        {
            GameObject holder = new GameObject("ZombieVisualRoot");
            holder.transform.SetParent(transform, false);
            _visualRoot = holder.transform;

            if (prefab != null)
            {
                // Intermediate YawFixPivot keeps orientation 100% immune to any root-transform animation curves inside the FBX!
                GameObject yawFixGo = new GameObject("YawFixPivot");
                yawFixGo.transform.SetParent(_visualRoot, false);
                yawFixGo.transform.localPosition = Vector3.zero;
                yawFixGo.transform.localRotation = Quaternion.identity;

                GameObject model = Instantiate(prefab, yawFixGo.transform, false);
                model.name = "RiggedZombieMesh";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                _modelTransform = model.transform;
                _footBones.Clear();

                // Remove any stray colliders or lights imported with the FBX
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);

                // Configure skeletal Legacy Animation clips (Walk, Fury, Dead) BEFORE measuring bounds!
                _legacyAnim = model.GetComponent<Animation>();
                if (_legacyAnim == null) _legacyAnim = model.AddComponent<Animation>();
                _legacyAnim.playAutomatically = false;
                _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

                AnimationState walkState = null;
                if (walkClip != null)
                {
                    _legacyAnim.AddClip(walkClip, "Walk");
                    walkState = _legacyAnim["Walk"];
                    if (walkState != null)
                    {
                        walkState.wrapMode = WrapMode.Loop;
                        walkState.speed = Archetype == ZombieArchetype.Runner ? 1.25f : (Archetype == ZombieArchetype.Brute ? 0.68f : 0.85f);
                        walkState.time = 0f;
                    }
                    _legacyAnim.Play("Walk");
                    _legacyAnim.Sample();
                }

                // Deterministic yaw lock on YawFixPivot (if modelYawOffsetDeg is explicitly baked by AutoBuilder, use it directly!)
                float resolvedYaw = Mathf.Approximately(modelYawOffsetDeg, 0f)
                    ? DetectSkeletonForwardCorrectionYaw(model.transform)
                    : modelYawOffsetDeg;
                yawFixGo.transform.localRotation = Quaternion.Euler(0f, resolvedYaw, 0f);

                // Now safely randomize walk cycle phase AFTER facing & bounds are measured at t=0
                if (walkState != null && walkClip != null)
                {
                    walkState.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, walkClip.length));
                    _legacyAnim.Sample();
                }

                if (furyClip != null)
                {
                    _legacyAnim.AddClip(furyClip, "Fury");
                    AnimationState st = _legacyAnim["Fury"];
                    if (st != null)
                    {
                        st.wrapMode = WrapMode.Loop;
                        st.speed = 1.15f;
                    }
                }

                if (deadClip != null)
                {
                    _legacyAnim.AddClip(deadClip, "Dead");
                    AnimationState st = _legacyAnim["Dead"];
                    if (st != null)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        st.speed = 1.25f;
                    }
                    _hasDeadClip = true;
                }

                // Apply URP PBR Zombie Material (2048px Diffuse + Normal) & prevent offscreen culling
                Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    Renderer r = rends[i];
                    if (r is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = true;
                    }

                    if (pbrMat != null)
                    {
                        Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int m = 0; m < mats.Length; m++) mats[m] = pbrMat;
                        r.sharedMaterials = mats;
                    }
                }

                // Bulletproof skeleton-driven height normalization & ground placement!
                // SkinnedMeshRenderer.bounds can be stale/unposed before frame 1 on Android, so we sample
                // the ACTUAL foot/toe & head bone positions across the Walk cycle in yawFixGo local space!
                Transform[] allBones = model.GetComponentsInChildren<Transform>(true);
                Transform headBone = null;
                for (int i = 0; i < allBones.Length; i++)
                {
                    string n = allBones[i].name.ToLowerInvariant();
                    if (n.Contains("l foot") || n.Contains("r foot") || n.Contains("l_foot") || n.Contains("r_foot") ||
                        n.EndsWith("leftfoot") || n.EndsWith("rightfoot") || n.Contains("toe"))
                    {
                        _footBones.Add(allBones[i]);
                    }
                    else if (headBone == null && n.Contains("head") && !n.Contains("nub") && !n.Contains("top"))
                    {
                        headBone = allBones[i];
                    }
                }

                float minBoneY = float.MaxValue;
                float maxBoneY = float.MinValue;
                int sampleCount = walkState != null && walkClip != null ? 5 : 1;
                for (int s = 0; s < sampleCount; s++)
                {
                    if (walkState != null && walkClip != null)
                    {
                        walkState.time = walkClip.length * (s / (float)sampleCount);
                        _legacyAnim.Sample();
                    }

                    if (_footBones.Count > 0)
                    {
                        for (int f = 0; f < _footBones.Count; f++)
                        {
                            float ly = yawFixGo.transform.InverseTransformPoint(_footBones[f].position).y;
                            if (ly < minBoneY) minBoneY = ly;
                        }
                    }
                    else
                    {
                        for (int b = 0; b < allBones.Length; b++)
                        {
                            if (allBones[b] == model.transform) continue;
                            float ly = yawFixGo.transform.InverseTransformPoint(allBones[b].position).y;
                            if (ly < minBoneY) minBoneY = ly;
                        }
                    }

                    if (headBone != null)
                    {
                        float hy = yawFixGo.transform.InverseTransformPoint(headBone.position).y;
                        if (hy > maxBoneY) maxBoneY = hy;
                    }
                    else
                    {
                        for (int b = 0; b < allBones.Length; b++)
                        {
                            float ly = yawFixGo.transform.InverseTransformPoint(allBones[b].position).y;
                            if (ly > maxBoneY) maxBoneY = ly;
                        }
                    }
                }

                // Restore randomized walk phase
                if (walkState != null && walkClip != null)
                {
                    walkState.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, walkClip.length));
                    _legacyAnim.Sample();
                }

                if (minBoneY < maxBoneY && maxBoneY - minBoneY > 0.05f)
                {
                    float rawSpan = Mathf.Max(0.25f, maxBoneY - minBoneY);
                    float solePad = rawSpan * 0.045f;
                    float crownPad = rawSpan * 0.095f;
                    float scaleFactor = _targetModelHeight / (rawSpan + solePad + crownPad);
                    model.transform.localScale = Vector3.one * scaleFactor;
                    float footBottomLocal = (minBoneY - solePad) * scaleFactor;
                    _baseModelLocalY = -footBottomLocal;
                    _soleClearanceMeters = _targetModelHeight * 0.042f;
                    model.transform.localPosition = new Vector3(0f, _baseModelLocalY, 0f);
                }
                else
                {
                    _baseModelLocalY = 0f;
                    _soleClearanceMeters = 0.06f;
                }

                _bodyRenderers = rends;
                _origColors = new Color[_bodyRenderers.Length];
                for (int i = 0; i < _bodyRenderers.Length; i++)
                {
                    _origColors[i] = pbrMat != null ? pbrMat.color : Color.white;
                }
            }
            else
            {
                // Fallback capsule visual if FBX asset is missing
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(_visualRoot, false);
                cap.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                Destroy(cap.GetComponent<Collider>());
                if (pbrMat != null) cap.GetComponent<Renderer>().sharedMaterial = pbrMat;
                _bodyRenderers = new[] { cap.GetComponent<Renderer>() };
                _origColors = new[] { pbrMat != null ? pbrMat.color : Color.green };
            }
        }

        public static float DetectSkeletonForwardCorrectionYaw(Transform modelRoot)
        {
            Transform lFoot = null, lToe = null, rFoot = null, rToe = null;
            Transform lArm = null, rArm = null;
            foreach (Transform t in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("l foot") || n.Contains("l_foot") || n.EndsWith("leftfoot")) lFoot = t;
                else if (n.Contains("l toe") || n.Contains("l_toe") || n.Contains("lefttoebase")) lToe = t;
                else if (n.Contains("r foot") || n.Contains("r_foot") || n.EndsWith("rightfoot")) rFoot = t;
                else if (n.Contains("r toe") || n.Contains("r_toe") || n.Contains("righttoebase")) rToe = t;
                else if (n.Contains("l upperarm") || n.Contains("l_upperarm") || n.Contains("leftarm")) lArm = t;
                else if (n.Contains("r upperarm") || n.Contains("r_upperarm") || n.Contains("rightarm")) rArm = t;
            }

            Vector3 fwdLocal = Vector3.zero;
            if (lFoot != null && lToe != null)
            {
                Vector3 v = modelRoot.InverseTransformPoint(lToe.position) - modelRoot.InverseTransformPoint(lFoot.position);
                v.y = 0f;
                if (v.sqrMagnitude > 0.00001f) fwdLocal += v.normalized;
            }
            if (rFoot != null && rToe != null)
            {
                Vector3 v = modelRoot.InverseTransformPoint(rToe.position) - modelRoot.InverseTransformPoint(rFoot.position);
                v.y = 0f;
                if (v.sqrMagnitude > 0.00001f) fwdLocal += v.normalized;
            }
            if (fwdLocal.sqrMagnitude < 0.0001f && lArm != null && rArm != null)
            {
                Vector3 right = modelRoot.InverseTransformPoint(rArm.position) - modelRoot.InverseTransformPoint(lArm.position);
                right.y = 0f;
                if (right.sqrMagnitude > 0.00001f) fwdLocal = Vector3.Cross(right.normalized, Vector3.up);
            }

            if (fwdLocal.sqrMagnitude < 0.0001f) return 0f;
            float currentYaw = Mathf.Atan2(fwdLocal.x, fwdLocal.z) * Mathf.Rad2Deg;
            float snappedYaw = Mathf.Round(currentYaw / 90f) * 90f;
            return -snappedYaw;
        }

        private void BuildHpBar(float heightY, bool visibleInitially)
        {
            GameObject hpGo = new GameObject("HPBarRoot");
            hpGo.transform.SetParent(_visualRoot, false);
            hpGo.transform.localPosition = new Vector3(0f, heightY, 0f);
            _hpBarRoot = hpGo.transform;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material bgMat = new Material(unlit) { color = new Color(0.08f, 0.08f, 0.10f, 0.85f) };
            Material fillMat = new Material(unlit) { color = new Color(0.95f, 0.18f, 0.16f, 1f) };

            CreateQuadBox("HPBg", _hpBarRoot, Vector3.zero, new Vector3(0.76f, 0.09f, 0.02f), bgMat);
            GameObject fill = CreateQuadBox("HPFill", _hpBarRoot, new Vector3(0f, 0f, -0.015f), new Vector3(0.72f, 0.06f, 0.02f), fillMat);
            _hpBarFill = fill.transform;
            _hpBarRoot.gameObject.SetActive(visibleInitially);
        }

        private static GameObject CreateQuadBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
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

        private float SampleGround(float x, float z)
        {
            return _groundHeightSampler != null ? _groundHeightSampler(x, z) : 0f;
        }

        private void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f) RestoreMaterials();
            }

            if (_isDevouring)
            {
                UpdateDevourAnimation();
                return;
            }

            if (!IsAlive) return;

            float dt = Time.deltaTime;
            _animPhase += dt * (_moveSpeed * 3.0f);

            // Dynamically track live player camera XZ position so zombies actively follow physical walking/sidestepping!
            if (_playerCam != null)
            {
                _targetPos = new Vector3(_playerCam.transform.position.x, transform.position.y, _playerCam.transform.position.z);
            }

            // Relentlessly advance toward player while snapping feet to exact terrain surface height!
            Vector3 toTarget = _targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist <= 1.45f)
            {
                OnReachedPlayer?.Invoke(this);
                return;
            }

            Vector3 dir = toTarget / Mathf.Max(0.001f, dist);
            Vector3 next = transform.position + dir * (_moveSpeed * dt);
            next.y = SampleGround(next.x, next.z);
            transform.position = next;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            if (_hpBarRoot != null && _hpBarRoot.gameObject.activeSelf && _playerCam != null)
            {
                _hpBarRoot.rotation = Quaternion.LookRotation(_hpBarRoot.position - _playerCam.transform.position);
            }
        }

        private void LateUpdate()
        {
            // Keep zombie shoes strictly planted on the asphalt every single frame after animation sampling!
            if (!IsAlive || _isDevouring || _modelTransform == null || _footBones.Count == 0)
            {
                return;
            }

            float lowestFootWorldY = float.MaxValue;
            for (int i = 0; i < _footBones.Count; i++)
            {
                if (_footBones[i] != null)
                {
                    float y = _footBones[i].position.y;
                    if (y < lowestFootWorldY) lowestFootWorldY = y;
                }
            }

            if (lowestFootWorldY < float.MaxValue * 0.5f)
            {
                float desiredFloorY = transform.position.y + _soleClearanceMeters;
                float delta = desiredFloorY - lowestFootWorldY;
                if (delta > 0.015f || delta < -0.10f)
                {
                    Vector3 lp = _modelTransform.localPosition;
                    lp.y = Mathf.Clamp(lp.y + delta, _baseModelLocalY - 1.2f, _baseModelLocalY + 1.5f);
                    _modelTransform.localPosition = lp;
                }
            }
        }

        public bool TakeDamage(int amount, Vector3 hitPoint)
        {
            if (!IsAlive || _isDevouring) return false;

            CurrentHealth -= Mathf.Max(1, amount);
            _flashTimer = 0.09f;
            FlashHit();

            // Subtle knockback stagger keeping feet on ground
            Vector3 back = -transform.forward * (Archetype == ZombieArchetype.Brute ? 0.16f : 0.36f);
            Vector3 knocked = transform.position + new Vector3(back.x, 0f, back.z);
            knocked.y = SampleGround(knocked.x, knocked.z);
            transform.position = knocked;

            if (_hpBarRoot != null && _hpBarFill != null)
            {
                _hpBarRoot.gameObject.SetActive(true);
                float pct = Mathf.Clamp01((float)CurrentHealth / Mathf.Max(1, MaxHealth));
                _hpBarFill.localScale = new Vector3(0.72f * pct, 0.06f, 0.02f);
                _hpBarFill.localPosition = new Vector3(-0.36f * (1f - pct), 0f, -0.015f);
            }

            if (CurrentHealth <= 0)
            {
                Die(hitPoint);
                return true;
            }
            return false;
        }

        private void Die(Vector3 hitPoint)
        {
            IsAlive = false;
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);

            SpawnScorePopup(hitPoint + Vector3.up * 0.45f, PointValue);
            StartCoroutine(DeathAnimationRoutine());
        }

        /// <summary>
        /// Moves this zombie right over the fallen player's camera on the real ground surface
        /// and plays the rigged Fury attack animation while lunging down to devour the player!
        /// </summary>
        public void EnterDevourMode(Vector3 fallenCamPos, float groundY, Vector3 camForward, int slotIndex)
        {
            _isDevouring = true;
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);

            Vector3 flatFwd = Vector3.ProjectOnPlane(camForward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, flatFwd).normalized;

            float sideOffset = slotIndex == 0 ? 0f : (slotIndex == 1 ? -0.68f : 0.68f);
            float forwardDist = slotIndex == 0 ? 0.92f : 1.18f;
            float gx = fallenCamPos.x + flatFwd.x * forwardDist + right.x * sideOffset;
            float gz = fallenCamPos.z + flatFwd.z * forwardDist + right.z * sideOffset;
            _devourAnchor = new Vector3(gx, groundY - 0.18f, gz);
            transform.position = _devourAnchor;

            Vector3 look = fallenCamPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            _devourTime = slotIndex * 0.35f;

            if (_legacyAnim != null && _legacyAnim.GetClip("Fury") != null)
            {
                _legacyAnim.CrossFade("Fury", 0.12f);
            }
        }

        private void UpdateDevourAnimation()
        {
            _devourTime += Time.deltaTime;
            float bite = Mathf.Max(0f, Mathf.Sin(_devourTime * 9.5f));
            // Lean menacingly forward over the fallen player at ground level
            transform.position = _devourAnchor + transform.forward * (bite * 0.22f) + Vector3.down * (bite * 0.10f);
            if (_visualRoot != null)
            {
                _visualRoot.localRotation = Quaternion.Euler(34f + bite * 14f, 0f, Mathf.Sin(_devourTime * 6.5f) * 6f);
            }
        }

        private IEnumerator DeathAnimationRoutine()
        {
            if (_legacyAnim != null && _hasDeadClip)
            {
                _legacyAnim.CrossFade("Dead", 0.10f);
                yield return new WaitForSeconds(1.45f);
            }
            else
            {
                float t = 0f;
                Quaternion startRot = _visualRoot.localRotation;
                Quaternion endRot = Quaternion.Euler(-86f, UnityEngine.Random.Range(-20f, 20f), 0f);
                while (t < 0.45f)
                {
                    t += Time.deltaTime;
                    float u = Mathf.Clamp01(t / 0.45f);
                    _visualRoot.localRotation = Quaternion.Slerp(startRot, endRot, u * u);
                    yield return null;
                }
                yield return new WaitForSeconds(0.55f);
            }
            Destroy(gameObject);
        }

        private void FlashHit()
        {
            if (_bodyRenderers == null) return;
            for (int i = 0; i < _bodyRenderers.Length; i++)
            {
                if (_bodyRenderers[i] != null)
                {
                    Material m = _bodyRenderers[i].material;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 0.35f, 0.30f, 1f));
                    else m.color = new Color(1f, 0.35f, 0.30f, 1f);
                }
            }
        }

        private void RestoreMaterials()
        {
            if (_bodyRenderers == null) return;
            for (int i = 0; i < _bodyRenderers.Length; i++)
            {
                if (_bodyRenderers[i] != null && i < _origColors.Length)
                {
                    Material m = _bodyRenderers[i].material;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", _origColors[i]);
                    else m.color = _origColors[i];
                }
            }
        }

        private void SpawnScorePopup(Vector3 pos, int pts)
        {
            GameObject go = new GameObject("ZombieScorePopup");
            go.transform.position = pos;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = $"+{pts}";
            tmp.fontSize = Archetype == ZombieArchetype.Brute ? 7.2f : 5.4f;
            tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Archetype == ZombieArchetype.Brute ? new Color(1f, 0.35f, 0.25f, 1f) : new Color(0.45f, 1f, 0.45f, 1f);
            go.AddComponent<ZombiePopupBill>().Init(_playerCam);
            Destroy(go, 0.85f);
        }
    }

    internal class ZombiePopupBill : MonoBehaviour
    {
        private Camera _cam;
        private float _t;
        private TMP_Text _tmp;
        public void Init(Camera c) { _cam = c; _tmp = GetComponent<TMP_Text>(); }
        private void Update()
        {
            _t += Time.deltaTime;
            transform.position += Vector3.up * (1.4f * Time.deltaTime);
            if (_cam != null) transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
            if (_tmp != null) { Color c = _tmp.color; c.a = Mathf.Clamp01(1f - _t / 0.82f); _tmp.color = c; }
        }
    }
}
