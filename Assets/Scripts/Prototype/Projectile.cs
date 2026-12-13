using System;
using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 2페이즈 총싸움에서 발사되는 총알 투사체.
    /// SphereCastAll + 거리순 정렬로 자기 자신은 무시하고 벽/컨테이너/적을 정확히 판정한다.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        public float speed = 42f;
        public float damage = 22f;
        public float knockback = 4.5f;
        public float lifetime = 2.5f;

        private FighterCharacter _owner;
        private Vector3 _direction;
        private float _spawnTime;

        public static void Spawn(FighterCharacter owner, Vector3 origin, Vector3 direction, float dmg = 22f)
        {
            Vector3 dir = direction.normalized;

            // 발사자 몸 중심에서 총구까지의 경로에 이미 벽/컨테이너가 가로막고 있으면 즉시 막힘 처리
            if (owner != null)
            {
                Vector3 bodyCenter = owner.transform.position + Vector3.up * 1.15f;
                Vector3 toMuzzle = origin - bodyCenter;
                float muzzleDist = toMuzzle.magnitude;
                if (muzzleDist > 0.05f)
                {
                    var preHits = Physics.RaycastAll(bodyCenter, toMuzzle.normalized, muzzleDist + 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < preHits.Length; i++)
                    {
                        var f = preHits[i].collider.GetComponentInParent<FighterCharacter>();
                        if (f == owner) continue;
                        // 총구가 벽/컨테이너 안에 파묻혀 있거나 바로 앞에 장애물이 있음
                        if (f == null) return;
                    }
                }
            }

            // 스폰 지점 자체가 벽/컨테이너 내부인지 체크
            var overlaps = Physics.OverlapSphere(origin, 0.14f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                var f = overlaps[i].GetComponentInParent<FighterCharacter>();
                if (f == owner) continue;
                if (f == null) return;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Bullet";
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * 0.22f;
            Destroy(go.GetComponent<Collider>());

            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = VisualFactory.CreateColorMaterial(new Color(1f, 0.92f, 0.25f), 0.8f);

            var proj = go.AddComponent<Projectile>();
            proj._owner = owner;
            proj._direction = dir;
            proj.damage = dmg;
            proj._spawnTime = Time.time;
        }

        private void Update()
        {
            if (Time.time - _spawnTime > lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float step = speed * Time.deltaTime;
            Vector3 nextPos = transform.position + _direction * step;

            // 이동 경로상 모든 충돌체를 거리순으로 검사하여 발사자만 건너뛰고 가장 가까운 벽/적에 명중 처리
            var hits = Physics.SphereCastAll(transform.position, 0.15f, _direction, step, ~0, QueryTriggerInteraction.Ignore);
            if (hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null) continue;

                    var target = col.GetComponentInParent<FighterCharacter>();
                    if (target != null)
                    {
                        if (target == _owner || !target.IsAlive) continue;

                        if (JuiceManager.Instance != null)
                        {
                            JuiceManager.Instance.SpawnImpactSpark(hits[i].point, hitCharacter: true);
                        }
                        target.TakeDamage(damage, _owner, _direction * knockback, false, "총");
                        Destroy(gameObject);
                        return;
                    }
                    else
                    {
                        // 컨테이너, 상자, 벽 등 장애물에 명중 -> 관통 불가
                        if (JuiceManager.Instance != null)
                        {
                            JuiceManager.Instance.SpawnImpactSpark(hits[i].point, hitCharacter: false);
                        }
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            transform.position = nextPos;
        }
    }
}
