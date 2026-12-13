using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// AI 봇 컨트롤러.
    /// - 1페이즈: 없는 파츠(필드 픽업 또는 시체) 탐색 -> 파츠 획득 시 주변 적 추격 & 강탈
    /// - 2페이즈: 자기장 안으로 이동, 없는 부위가 있는 시체 파밍, 팔 있으면 총격(팔만 있으면 점프 이동), 다리만 있으면 돌진 발차기
    /// </summary>
    [RequireComponent(typeof(FighterCharacter))]
    public class BotAIController : MonoBehaviour
    {
        private FighterCharacter _fighter;
        private Vector3 _wanderTarget;
        private float _nextWanderTime;
        private float _nextLootCheckTime;

        private void Awake()
        {
            _fighter = GetComponent<FighterCharacter>();
        }

        private void Update()
        {
            if (!_fighter.IsAlive || GameManager.Instance == null) return;

            GamePhase phase = GameManager.Instance.CurrentPhase;
            if (phase == GamePhase.Waiting || phase == GamePhase.GameOver) return;

            // 가까이 파밍 가능한 시체가 있으면 자동 파밍
            if (Time.time >= _nextLootCheckTime)
            {
                _nextLootCheckTime = Time.time + 0.35f;
                _fighter.TryLootNearbyCorpse();
            }

            if (phase == GamePhase.Scavenge)
            {
                RunScavengeAI();
            }
            else if (phase == GamePhase.Gunfight)
            {
                RunGunfightAI();
            }
        }

        private void RunScavengeAI()
        {
            // 1순위: 아직 완전체가 아니면 가장 가까운 필요한 파츠 또는 시체로 이동
            if (!_fighter.HasArms || !_fighter.HasLegs)
            {
                Vector3? lootTarget = FindNearestNeededLoot();
                if (lootTarget.HasValue)
                {
                    MoveToward(lootTarget.Value, jumpChance: 0.01f);
                    return;
                }
            }

            // 2순위: 파츠가 하나 이상 있으면 가장 가까운 적을 쫓아가서 때리기 / 파츠 뺏기
            if (_fighter.HasAnyPart)
            {
                var enemy = FindNearestEnemy();
                if (enemy != null)
                {
                    Vector3 toEnemy = enemy.transform.position - transform.position;
                    toEnemy.y = 0f;

                    MoveToward(enemy.transform.position, jumpChance: 0.01f);
                    if (toEnemy.magnitude <= _fighter.meleeRange + 0.2f)
                    {
                        _fighter.FaceDirection(toEnemy);
                        _fighter.TryAttack(toEnemy.normalized);
                    }
                    return;
                }
            }

            // 3순위: 배회 (도망)
            Wander();
        }

        private void RunGunfightAI()
        {
            // 1순위: 자기장 밖이면 중앙으로 복귀
            if (GameManager.Instance.SafeZone != null && GameManager.Instance.SafeZone.IsOutside(transform.position))
            {
                MoveToward(Vector3.zero, jumpChance: 0.03f);
                return;
            }

            // 2순위: 없는 부위가 있고 가까운 시체(10m 이내)가 있으면 시체 파밍 우선!
            if (!_fighter.HasArms || !_fighter.HasLegs)
            {
                var corpse = FindNearestNeededCorpse(10f);
                if (corpse != null)
                {
                    MoveToward(corpse.transform.position, jumpChance: 0.02f);
                    return;
                }
            }

            // 3순위: 전투
            var enemy = FindNearestEnemy();
            if (enemy == null)
            {
                Wander();
                return;
            }

            Vector3 toEnemy = enemy.transform.position - transform.position;
            float dist = new Vector2(toEnemy.x, toEnemy.z).magnitude;

            if (_fighter.HasArms)
            {
                // 총 보유: 시야가 확보된 경우에만 사격, 벽/컨테이너에 가려져 있으면 우회 접근
                _fighter.FaceDirection(toEnemy);
                bool canSeeEnemy = HasLineOfSight(enemy);

                if (!canSeeEnemy || dist > 16f)
                {
                    MoveToward(enemy.transform.position, jumpChance: 0f);
                }
                else if (dist < 6f && _fighter.HasLegs)
                {
                    // 너무 가까우면 뒤로 물러남
                    _fighter.Move(-toEnemy.normalized, false);
                }
                else
                {
                    // 좌우 무빙 (팔만 있으면 깡충 점프 무빙)
                    Vector3 strafe = Vector3.Cross(Vector3.up, toEnemy.normalized);
                    if (Mathf.Sin(Time.time * 1.4f + GetInstanceID()) < 0f) strafe = -strafe;
                    _fighter.Move(strafe, false);
                }

                // 시야에 적이 보일 때만 발사 (약간의 오차 추가)
                if (canSeeEnemy && dist <= 28f)
                {
                    Vector3 aim = (enemy.transform.position + Vector3.up * 0.9f) - (transform.position + Vector3.up * 1.1f);
                    aim += Random.insideUnitSphere * 0.45f;
                    _fighter.TryAttack(aim.normalized);
                }
            }
            else if (_fighter.HasLegs)
            {
                // 다리만 있음: 빠르게 돌진해서 발차기!
                MoveToward(enemy.transform.position, jumpChance: 0f);
                if (dist <= _fighter.meleeRange + 0.4f)
                {
                    _fighter.FaceDirection(toEnemy);
                    _fighter.TryAttack(toEnemy.normalized);
                }
            }
        }

        private bool HasLineOfSight(FighterCharacter target)
        {
            Vector3 origin = transform.position + Vector3.up * 1.15f;
            Vector3 targetPos = target.transform.position + Vector3.up * 1.0f;
            Vector3 dir = targetPos - origin;
            float dist = dir.magnitude;
            if (dist < 0.1f) return true;

            var hits = Physics.RaycastAll(origin, dir.normalized, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var f = hits[i].collider.GetComponentInParent<FighterCharacter>();
                if (f == _fighter || f == target) continue;
                // 사이에 벽이나 컨테이너가 가로막고 있음
                return false;
            }
            return true;
        }

        private Vector3? FindNearestNeededLoot()
        {
            Vector3? bestPos = null;
            float bestDistSq = float.MaxValue;

            // 필드 파츠 픽업 탐색
            var pickups = FindObjectsByType<PartPickup>(FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                var p = pickups[i];
                if (p == null || !p.IsAvailable) continue;
                if (_fighter.HasPart(p.partType)) continue;

                float dSq = (p.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPos = p.transform.position;
                }
            }

            // 파밍 가능한 시체 탐색
            var corpses = GameManager.Instance.Corpses;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                if (c == null || !c.CanLootFor(_fighter)) continue;

                float dSq = (c.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPos = c.transform.position;
                }
            }

            return bestPos;
        }

        private CorpseLoot FindNearestNeededCorpse(float maxDistance)
        {
            CorpseLoot best = null;
            float bestDistSq = maxDistance * maxDistance;

            var corpses = GameManager.Instance.Corpses;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                if (c == null || !c.CanLootFor(_fighter)) continue;

                float dSq = (c.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                }
            }
            return best;
        }

        private FighterCharacter FindNearestEnemy()
        {
            FighterCharacter best = null;
            float bestDistSq = float.MaxValue;

            var fighters = GameManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other == _fighter || !other.IsAlive) continue;

                float dSq = (other.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = other;
                }
            }
            return best;
        }

        private void MoveToward(Vector3 target, float jumpChance)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.05f) return;

            _fighter.Move(dir.normalized, false);
            _fighter.FaceDirection(dir.normalized);
        }

        private void Wander()
        {
            if (Time.time >= _nextWanderTime || (transform.position - _wanderTarget).sqrMagnitude < 4f)
            {
                _nextWanderTime = Time.time + Random.Range(2f, 4f);
                float r = Random.Range(5f, 24f);
                float a = Random.Range(0f, Mathf.PI * 2f);
                _wanderTarget = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }

            MoveToward(_wanderTarget, jumpChance: 0.005f);
        }
    }
}
