using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 플레이어와 AI 봇이 공통으로 사용하는 캐릭터 컨트롤러.
    /// 기본은 머리+몸통이며, 팔/다리 파츠 상태에 따라 이동 방식과 공격 방식이 실시간으로 바뀐다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class FighterCharacter : MonoBehaviour
    {
        [Header("Identity")]
        public string displayName = "Fighter";
        public bool isPlayer;
        public Color bodyColor = new Color(0.25f, 0.7f, 0.95f);

        [Header("Stats")]
        public float maxHp = 100f;
        public float runSpeed = 7.6f;
        public float torsoMoveSpeed = 4.8f;
        public float jumpForce = 6.5f;

        [Header("Arm-Only Hop Movement")]
        public float armHopCooldown = 0.52f;
        public float armHopForwardForce = 5.8f;
        public float armHopUpForce = 4.8f;

        [Header("Combat")]
        public float meleeRange = 2.35f;
        public float punchDamage = 13f;
        public float scavengeKickDamage = 18f;
        public float gunfightKickDamage = 38f;
        public float meleeCooldown = 0.55f;
        public float gunCooldown = 0.25f;
        public float gunDamage = 22f;

        public float CurrentHp { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public bool HasArms { get; private set; }
        public bool HasLegs { get; private set; }
        public bool HasAnyPart => HasArms || HasLegs;
        public bool IsGrounded { get; private set; }

        private Rigidbody _rb;
        private CapsuleCollider _col;

        // 비주얼 파츠 참조
        private Transform _visualRoot;
        private GameObject _armsGroup;
        private GameObject _legsGroup;
        private GameObject _gunVisual;
        private Transform _muzzlePoint;
        private Renderer[] _bodyRenderers;
        private Color[] _originalColors;

        private float _nextAttackTime;
        private float _nextArmHopTime;
        private float _nextJumpTime;
        private float _groundCheckBlockUntil;
        private float _attackAnimTimer;
        private bool _lastAttackWasKick;
        private float _hitFlashTimer;
        private float _knockbackStunTimer;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<CapsuleCollider>();

            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.mass = 1.2f;
            _rb.linearDamping = 0.5f;

            // 착지 시 반발력으로 통통 튀는 현상 방지용 무탄성 PhysicsMaterial 적용
            var noBounceMat = new PhysicsMaterial("FighterNoBounce")
            {
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            _col.material = noBounceMat;

            CurrentHp = maxHp;
        }

        public void Initialize(string fighterName, bool playerControlled, Color color)
        {
            displayName = fighterName;
            isPlayer = playerControlled;
            bodyColor = color;
            CurrentHp = maxHp;
            IsAlive = true;
            HasArms = false;
            HasLegs = false;

            BuildVisuals();
            RefreshBodyState();
        }

        private void BuildVisuals()
        {
            if (_visualRoot != null) Destroy(_visualRoot.gameObject);

            _visualRoot = new GameObject("VisualRoot").transform;
            _visualRoot.SetParent(transform, false);

            Material bodyMat = VisualFactory.CreateColorMaterial(bodyColor);
            Material headMat = VisualFactory.CreateColorMaterial(Color.Lerp(bodyColor, Color.white, 0.25f));
            Material visorMat = VisualFactory.CreateColorMaterial(new Color(0.1f, 0.12f, 0.16f));
            Material armMat = VisualFactory.CreateColorMaterial(new Color(1f, 0.55f, 0.15f));
            Material legMat = VisualFactory.CreateColorMaterial(new Color(0.15f, 0.8f, 1f));
            Material gunMat = VisualFactory.CreateColorMaterial(new Color(0.18f, 0.2f, 0.24f));

            // 몸통 (기본)
            var torso = CreatePrimitivePart("Torso", PrimitiveType.Capsule, _visualRoot,
                new Vector3(0f, 0.55f, 0f), new Vector3(0.75f, 0.52f, 0.65f), Vector3.zero, bodyMat);

            // 머리 (기본)
            var head = CreatePrimitivePart("Head", PrimitiveType.Sphere, _visualRoot,
                new Vector3(0f, 1.32f, 0f), Vector3.one * 0.56f, Vector3.zero, headMat);

            // 앞면 바이저(눈) - 바라보는 방향 구분용
            CreatePrimitivePart("Visor", PrimitiveType.Cube, head.transform,
                new Vector3(0f, 0.08f, 0.42f), new Vector3(0.62f, 0.24f, 0.25f), Vector3.zero, visorMat);

            // 팔 파츠 그룹
            _armsGroup = new GameObject("ArmsGroup");
            _armsGroup.transform.SetParent(_visualRoot, false);
            CreatePrimitivePart("LeftArm", PrimitiveType.Capsule, _armsGroup.transform,
                new Vector3(-0.56f, 0.6f, 0.08f), new Vector3(0.22f, 0.48f, 0.22f), new Vector3(12f, 0f, 16f), armMat);
            CreatePrimitivePart("RightArm", PrimitiveType.Capsule, _armsGroup.transform,
                new Vector3(0.56f, 0.6f, 0.08f), new Vector3(0.22f, 0.48f, 0.22f), new Vector3(12f, 0f, -16f), armMat);

            // 2페이즈 총 (팔이 있을 때만 활성화)
            _gunVisual = new GameObject("GunVisual");
            _gunVisual.transform.SetParent(_armsGroup.transform, false);
            _gunVisual.transform.localPosition = new Vector3(0.56f, 0.55f, 0.55f);
            CreatePrimitivePart("GunBody", PrimitiveType.Cube, _gunVisual.transform,
                Vector3.zero, new Vector3(0.16f, 0.2f, 0.78f), Vector3.zero, gunMat);

            _muzzlePoint = new GameObject("Muzzle").transform;
            _muzzlePoint.SetParent(_gunVisual.transform, false);
            _muzzlePoint.localPosition = new Vector3(0f, 0.04f, 0.52f);

            // 다리 파츠 그룹
            _legsGroup = new GameObject("LegsGroup");
            _legsGroup.transform.SetParent(_visualRoot, false);
            CreatePrimitivePart("LeftLeg", PrimitiveType.Capsule, _legsGroup.transform,
                new Vector3(-0.22f, -0.32f, 0f), new Vector3(0.25f, 0.48f, 0.25f), Vector3.zero, legMat);
            CreatePrimitivePart("RightLeg", PrimitiveType.Capsule, _legsGroup.transform,
                new Vector3(0.22f, -0.32f, 0f), new Vector3(0.25f, 0.48f, 0.25f), Vector3.zero, legMat);

            _bodyRenderers = new[] { torso.GetComponent<Renderer>(), head.GetComponent<Renderer>() };
            _originalColors = new[] { bodyColor, Color.Lerp(bodyColor, Color.white, 0.25f) };
        }

        private GameObject CreatePrimitivePart(string partName, PrimitiveType type, Transform parent,
            Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public bool HasPart(PartType type)
        {
            return type == PartType.Arms ? HasArms : (type == PartType.Legs && HasLegs);
        }

        public bool EquipPart(PartType type)
        {
            if (!IsAlive) return false;
            if (type == PartType.Arms && !HasArms)
            {
                HasArms = true;
                RefreshBodyState();
                if (JuiceManager.Instance != null) JuiceManager.Instance.PlayEquip(isPlayer);
                return true;
            }
            if (type == PartType.Legs && !HasLegs)
            {
                HasLegs = true;
                RefreshBodyState();
                if (JuiceManager.Instance != null) JuiceManager.Instance.PlayEquip(isPlayer);
                return true;
            }
            return false;
        }

        public bool RemovePart(PartType type)
        {
            if (type == PartType.Arms && HasArms)
            {
                HasArms = false;
                RefreshBodyState();
                return true;
            }
            if (type == PartType.Legs && HasLegs)
            {
                HasLegs = false;
                RefreshBodyState();
                return true;
            }
            return false;
        }

        public void RefreshBodyState()
        {
            if (_armsGroup != null) _armsGroup.SetActive(HasArms);
            if (_legsGroup != null) _legsGroup.SetActive(HasLegs);

            bool isGunfight = GameManager.Instance != null && GameManager.Instance.CurrentPhase == GamePhase.Gunfight;
            if (_gunVisual != null) _gunVisual.SetActive(HasArms && isGunfight);

            // 다리 유무에 따라 콜라이더 높이와 비주얼 오프셋 조정
            if (HasLegs)
            {
                _col.height = 2.45f;
                _col.radius = 0.48f;
                _col.center = new Vector3(0f, 1.22f, 0f);
                if (_visualRoot != null) _visualRoot.localPosition = new Vector3(0f, 0.8f, 0f);
            }
            else
            {
                _col.height = 1.65f;
                _col.radius = 0.48f;
                _col.center = new Vector3(0f, 0.82f, 0f);
                if (_visualRoot != null) _visualRoot.localPosition = new Vector3(0f, 0.05f, 0f);
            }
        }

        private void Update()
        {
            if (!IsAlive) return;

            CheckGround();
            UpdateHitFlash();
            UpdateAttackAnimation();
        }

        private void CheckGround()
        {
            if (Time.time < _groundCheckBlockUntil)
            {
                IsGrounded = false;
                return;
            }

            Vector3 checkPos = transform.position + Vector3.up * 0.12f;
            Collider[] hits = Physics.OverlapSphere(checkPos, 0.30f, ~0, QueryTriggerInteraction.Ignore);
            IsGrounded = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] != _col && !hits[i].transform.IsChildOf(transform))
                {
                    IsGrounded = true;
                    break;
                }
            }
        }

        /// <summary>
        /// 파츠 상태에 따라 이동을 처리한다.
        /// - 다리 있음: 빠른 달리기 + 일반 점프
        /// - 팔만 있음: 점프(깡충깡충)하면서 이동
        /// - 파츠 없음: 느리게 통통 구르듯 이동
        /// </summary>
        public void Move(Vector3 worldMoveDir, bool jumpPressed)
        {
            if (!IsAlive) return;
            if (GameManager.Instance != null &&
                (GameManager.Instance.CurrentPhase == GamePhase.Waiting ||
                 GameManager.Instance.CurrentPhase == GamePhase.Transition))
                return;

            if (_knockbackStunTimer > 0f)
            {
                _knockbackStunTimer -= Time.deltaTime;
                return;
            }

            worldMoveDir.y = 0f;
            bool hasInput = worldMoveDir.sqrMagnitude > 0.01f;
            if (hasInput) worldMoveDir.Normalize();

            if (HasLegs)
            {
                // 다리 있음: 자유로운 달리기 + 점프
                Vector3 vel = _rb.linearVelocity;
                Vector3 targetHoriz = worldMoveDir * runSpeed;
                vel.x = Mathf.Lerp(vel.x, targetHoriz.x, Time.deltaTime * 12f);
                vel.z = Mathf.Lerp(vel.z, targetHoriz.z, Time.deltaTime * 12f);

                if (jumpPressed && IsGrounded && Time.time >= _nextJumpTime)
                {
                    vel.y = jumpForce;
                    _nextJumpTime = Time.time + 0.25f;
                    _groundCheckBlockUntil = Time.time + 0.15f;
                    IsGrounded = false;
                }
                _rb.linearVelocity = vel;

                // 달릴 때 살짝 좌우 흔들림
                if (_visualRoot != null)
                {
                    float tilt = hasInput ? Mathf.Sin(Time.time * 14f) * 5f : 0f;
                    _visualRoot.localRotation = Quaternion.Lerp(_visualRoot.localRotation, Quaternion.Euler(0f, 0f, tilt), Time.deltaTime * 10f);
                }
            }
            else if (HasArms)
            {
                // 팔만 있음: 점프하면서 이동! (지면에 있을 때 주기적으로 앞으로 깡충 점프)
                if (IsGrounded)
                {
                    if ((hasInput || jumpPressed) && Time.time >= _nextArmHopTime)
                    {
                        _nextArmHopTime = Time.time + armHopCooldown;
                        _groundCheckBlockUntil = Time.time + 0.15f;
                        IsGrounded = false;
                        Vector3 hopDir = hasInput ? worldMoveDir : transform.forward;
                        _rb.linearVelocity = new Vector3(
                            hopDir.x * armHopForwardForce,
                            armHopUpForce,
                            hopDir.z * armHopForwardForce);
                    }
                    else
                    {
                        // 착지 시 마찰 감속
                        Vector3 vel = _rb.linearVelocity;
                        vel.x = Mathf.Lerp(vel.x, 0f, Time.deltaTime * 9f);
                        vel.z = Mathf.Lerp(vel.z, 0f, Time.deltaTime * 9f);
                        _rb.linearVelocity = vel;
                    }
                }

                // 공중에서 앞으로 기울어지는 코믹한 연출
                if (_visualRoot != null)
                {
                    float pitch = !IsGrounded ? 18f : 0f;
                    _visualRoot.localRotation = Quaternion.Lerp(_visualRoot.localRotation, Quaternion.Euler(pitch, 0f, 0f), Time.deltaTime * 10f);
                }
            }
            else
            {
                // 파츠 없음 (몸통+머리만): 느리게 이동, Space를 눌렀을 때만 점프
                Vector3 vel = _rb.linearVelocity;
                Vector3 targetHoriz = worldMoveDir * torsoMoveSpeed;
                vel.x = Mathf.Lerp(vel.x, targetHoriz.x, Time.deltaTime * 8f);
                vel.z = Mathf.Lerp(vel.z, targetHoriz.z, Time.deltaTime * 8f);

                if (jumpPressed && IsGrounded && Time.time >= _nextJumpTime)
                {
                    vel.y = 4.4f;
                    _nextJumpTime = Time.time + 0.25f;
                    _groundCheckBlockUntil = Time.time + 0.15f;
                    IsGrounded = false;
                }
                _rb.linearVelocity = vel;

                if (_visualRoot != null)
                {
                    float wobble = hasInput ? Mathf.Sin(Time.time * 12f) * 14f : 0f;
                    _visualRoot.localRotation = Quaternion.Lerp(_visualRoot.localRotation, Quaternion.Euler(wobble * 0.5f, 0f, wobble), Time.deltaTime * 10f);
                }
            }
        }

        public void FaceDirection(Vector3 flatDir)
        {
            if (!IsAlive) return;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.001f) return;

            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 16f);
        }

        /// <summary>
        /// 좌클릭(팔 공격): 팔이 있을 때 1페이즈는 펀치, 2페이즈는 총격.
        /// </summary>
        public bool TryPrimaryAttack(Vector3 aimDirection)
        {
            if (!IsAlive || Time.time < _nextAttackTime) return false;
            if (GameManager.Instance == null) return false;

            GamePhase phase = GameManager.Instance.CurrentPhase;
            if (phase == GamePhase.Waiting || phase == GamePhase.GameOver) return false;
            if (!HasArms) return false;

            if (phase == GamePhase.Gunfight)
            {
                FireGun(aimDirection);
                return true;
            }
            if (phase == GamePhase.Scavenge)
            {
                PerformMelee(isKick: false);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 우클릭(다리 공격): 다리가 있을 때 1·2페이즈 모두 발차기 실행.
        /// </summary>
        public bool TryKickAttack()
        {
            if (!IsAlive || Time.time < _nextAttackTime) return false;
            if (GameManager.Instance == null) return false;

            GamePhase phase = GameManager.Instance.CurrentPhase;
            if (phase == GamePhase.Waiting || phase == GamePhase.GameOver) return false;
            if (!HasLegs) return false;

            PerformMelee(isKick: true);
            return true;
        }

        /// <summary>
        /// AI 봇용 통합 공격 호출 (팔이 있으면 주 공격, 다리만 있으면 발차기).
        /// </summary>
        public bool TryAttack(Vector3 aimDirection)
        {
            if (HasArms) return TryPrimaryAttack(aimDirection);
            if (HasLegs) return TryKickAttack();
            return false;
        }

        private void FireGun(Vector3 aimDirection)
        {
            _nextAttackTime = Time.time + gunCooldown;
            _attackAnimTimer = 0.12f;
            _lastAttackWasKick = false;

            Vector3 origin = _muzzlePoint != null
                ? _muzzlePoint.position
                : transform.position + Vector3.up * 1.1f + transform.forward * 0.7f;

            Vector3 dir = aimDirection.sqrMagnitude > 0.01f ? aimDirection.normalized : transform.forward;
            Projectile.Spawn(this, origin, dir, gunDamage);

            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.PlayGunshot(origin, isPlayer);
            }
        }

        private void PerformMelee(bool isKick)
        {
            _nextAttackTime = Time.time + meleeCooldown;
            _attackAnimTimer = 0.24f;
            _lastAttackWasKick = isKick;

            bool isGunfight = GameManager.Instance != null && GameManager.Instance.CurrentPhase == GamePhase.Gunfight;
            float dmg = isKick ? (isGunfight ? gunfightKickDamage : scavengeKickDamage) : punchDamage;
            float knock = isKick ? 12.5f : 7.8f;
            float range = isKick ? meleeRange + 0.35f : meleeRange;

            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.PlayMeleeSwing(isKick, isPlayer);
            }

            // 발차기 시 살짝 앞으로 돌진감 부여
            if (isKick)
            {
                _rb.AddForce(transform.forward * 4.5f, ForceMode.VelocityChange);
            }

            if (GameManager.Instance == null) return;

            var fighters = GameManager.Instance.Fighters;
            FighterCharacter bestTarget = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other == this || !other.IsAlive) continue;

                Vector3 toOther = other.transform.position - transform.position;
                toOther.y = 0f;
                float dist = toOther.magnitude;
                if (dist > range) continue;

                float dot = Vector3.Dot(transform.forward, toOther.normalized);
                if (dot < 0.25f) continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestTarget = other;
                }
            }

            if (bestTarget != null)
            {
                Vector3 knockDir = (bestTarget.transform.position - transform.position);
                knockDir.y = 0.25f;
                knockDir.Normalize();

                if (JuiceManager.Instance != null)
                {
                    JuiceManager.Instance.SpawnImpactSpark(bestTarget.transform.position + Vector3.up * 1.0f, hitCharacter: true);
                }

                bool canSteal = GameManager.Instance.CurrentPhase == GamePhase.Scavenge;
                bestTarget.TakeDamage(dmg, this, knockDir * knock, canSteal, isKick ? "발차기" : "펀치");
            }
        }

        public void TakeDamage(float amount, FighterCharacter attacker, Vector3 knockbackImpulse, bool allowPartSteal, string weaponLabel = "공격")
        {
            if (!IsAlive) return;

            CurrentHp -= amount;
            _hitFlashTimer = 0.16f;
            bool willDie = CurrentHp <= 0f;

            if (isPlayer && JuiceManager.Instance != null)
            {
                JuiceManager.Instance.AddCameraShake(0.22f);
            }
            if (attacker != null && attacker.isPlayer && JuiceManager.Instance != null)
            {
                JuiceManager.Instance.TriggerHitmarker(willDie);
            }

            if (knockbackImpulse.sqrMagnitude > 0.01f)
            {
                _rb.AddForce(knockbackImpulse, ForceMode.VelocityChange);
                _knockbackStunTimer = 0.15f;
            }

            // 1페이즈 근접 타격 시 상대 파츠 강탈 또는 튕겨내기
            if (allowPartSteal && attacker != null && attacker.IsAlive && !willDie)
            {
                TryStealOrKnockPart(attacker);
            }

            if (willDie)
            {
                Die(spawnCorpse: true, killer: attacker, weaponLabel: weaponLabel);
            }
        }

        private void TryStealOrKnockPart(FighterCharacter attacker)
        {
            // 공격자에게 없는 부위를 우선적으로 강탈
            PartType targetPart = PartType.None;
            if (HasArms && !attacker.HasArms) targetPart = PartType.Arms;
            else if (HasLegs && !attacker.HasLegs) targetPart = PartType.Legs;
            else if (HasArms && Random.value < 0.45f) targetPart = PartType.Arms;
            else if (HasLegs && Random.value < 0.45f) targetPart = PartType.Legs;

            if (targetPart == PartType.None) return;

            if (!RemovePart(targetPart)) return;

            string partName = targetPart == PartType.Arms ? "팔" : "다리";

            if (!attacker.HasPart(targetPart))
            {
                attacker.EquipPart(targetPart);
                if (attacker.isPlayer)
                {
                    GameManager.Instance.ShowBanner($"{displayName}의 [{partName}]을 뺏었다!", 1.8f);
                }
                else if (isPlayer)
                {
                    GameManager.Instance.ShowBanner($"[{partName}] 파츠를 뺏겼다!", 1.8f);
                }
            }
            else
            {
                // 이미 가진 부위라면 바닥으로 튕겨냄
                Vector3 dropOffset = Random.insideUnitSphere;
                dropOffset.y = 0f;
                dropOffset = dropOffset.normalized * 2.2f;
                PartPickup.Spawn(targetPart, transform.position + dropOffset, pickupDelay: 0.9f);
            }
        }

        public void TakeZoneDamage(float amount)
        {
            if (!IsAlive) return;
            CurrentHp -= amount;
            if (CurrentHp <= 0f)
            {
                Die(spawnCorpse: true, killer: null, weaponLabel: "자기장");
            }
        }

        /// <summary>
        /// 앞에 있는 가장 가까운 파밍 가능 시체를 찾아 반환한다.
        /// </summary>
        public CorpseLoot FindLootableCorpseAhead()
        {
            if (!IsAlive || GameManager.Instance == null) return null;
            if (HasArms && HasLegs) return null;

            CorpseLoot best = null;
            float bestDist = float.MaxValue;

            var corpses = GameManager.Instance.Corpses;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                if (c == null || !c.CanLootFor(this)) continue;

                Vector3 delta = c.transform.position - transform.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > c.lootRadius) continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = c;
                }
            }

            return best;
        }

        public bool TryLootNearbyCorpse()
        {
            var corpse = FindLootableCorpseAhead();
            if (corpse == null) return false;

            if (corpse.TryLootMissingParts(this, out string lootedText))
            {
                if (isPlayer)
                {
                    GameManager.Instance.ShowBanner($"시체에서 [{lootedText}] 파밍 성공!", 2.0f);
                }
                return true;
            }

            return false;
        }

        public void EliminateNoParts()
        {
            if (!IsAlive) return;
            Die(spawnCorpse: false, killer: null, weaponLabel: "파츠 없음");
        }

        private void Die(bool spawnCorpse, FighterCharacter killer, string weaponLabel = "처치")
        {
            if (!IsAlive) return;
            IsAlive = false;
            CurrentHp = 0f;

            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.PushKillFeed(killer != null ? killer.displayName : null, weaponLabel, displayName);
            }

            if (spawnCorpse)
            {
                CorpseLoot.CreateFrom(this);
            }

            if (isPlayer && GameManager.Instance != null)
            {
                string reason = killer != null ? $"{killer.displayName}에게 처치당했습니다!" : "탈락했습니다!";
                GameManager.Instance.ShowBanner(reason, 3.0f);
            }

            gameObject.SetActive(false);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnFighterEliminated(this);
            }
        }

        private void UpdateHitFlash()
        {
            if (_bodyRenderers == null) return;
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.deltaTime;
                for (int i = 0; i < _bodyRenderers.Length; i++)
                {
                    if (_bodyRenderers[i] != null)
                    {
                        _bodyRenderers[i].material.color = _hitFlashTimer > 0f ? Color.red : _originalColors[i];
                    }
                }
            }
        }

        private void UpdateAttackAnimation()
        {
            if (_attackAnimTimer <= 0f)
            {
                if (_armsGroup != null) _armsGroup.transform.localRotation = Quaternion.identity;
                if (_legsGroup != null) _legsGroup.transform.localRotation = Quaternion.identity;
                return;
            }

            _attackAnimTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(_attackAnimTimer / 0.24f);
            float swing = Mathf.Sin(t * Mathf.PI);

            if (_lastAttackWasKick && _legsGroup != null)
            {
                // 발차기 모션: 다리를 앞으로 크게 뻗음
                _legsGroup.transform.localRotation = Quaternion.Euler(-65f * swing, 0f, 0f);
            }
            else if (_armsGroup != null)
            {
                // 펀치 / 사격 반동 모션
                _armsGroup.transform.localRotation = Quaternion.Euler(-40f * swing, 0f, 0f);
            }
        }
    }
}
