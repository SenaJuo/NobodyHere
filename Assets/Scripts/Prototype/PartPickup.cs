using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 아레나 바닥에 스폰되거나 전투 중 떨어지는 팔/다리 파츠 픽업 아이템.
    /// </summary>
    public class PartPickup : MonoBehaviour
    {
        public PartType partType = PartType.Arms;
        public float pickupRadius = 1.6f;

        private float _unlockTime;
        private Vector3 _basePosition;
        private Transform _visualRoot;

        public bool IsAvailable => Time.time >= _unlockTime;

        public static PartPickup Spawn(PartType type, Vector3 position, float pickupDelay = 0f)
        {
            var go = new GameObject($"PartPickup_{type}");
            go.transform.position = new Vector3(position.x, 0.7f, position.z);

            var pickup = go.AddComponent<PartPickup>();
            pickup.partType = type;
            pickup._unlockTime = Time.time + pickupDelay;
            pickup._basePosition = go.transform.position;
            pickup.BuildVisual();

            return pickup;
        }

        private void BuildVisual()
        {
            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);

            Color mainColor = partType == PartType.Arms
                ? new Color(1f, 0.55f, 0.15f)
                : new Color(0.15f, 0.8f, 1f);

            Material mat = VisualFactory.CreateColorMaterial(mainColor, 0.25f);

            // 바닥 발광 링 느낌의 받침대
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(_visualRoot, false);
            ring.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            ring.transform.localScale = new Vector3(1.1f, 0.04f, 1.1f);
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = VisualFactory.CreateColorMaterial(mainColor * 0.85f, 0.5f);

            if (partType == PartType.Arms)
            {
                // 양팔 모양 아이콘
                CreatePartPiece("LeftArm", new Vector3(-0.32f, 0.1f, 0f), new Vector3(0.22f, 0.75f, 0.22f), new Vector3(0f, 0f, 20f), mat);
                CreatePartPiece("RightArm", new Vector3(0.32f, 0.1f, 0f), new Vector3(0.22f, 0.75f, 0.22f), new Vector3(0f, 0f, -20f), mat);
            }
            else
            {
                // 양다리 모양 아이콘
                CreatePartPiece("LeftLeg", new Vector3(-0.22f, 0.05f, 0f), new Vector3(0.26f, 0.85f, 0.26f), Vector3.zero, mat);
                CreatePartPiece("RightLeg", new Vector3(0.22f, 0.05f, 0f), new Vector3(0.26f, 0.85f, 0.26f), Vector3.zero, mat);
            }
        }

        private void CreatePartPiece(string pieceName, Vector3 localPos, Vector3 scale, Vector3 euler, Material mat)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            piece.name = pieceName;
            piece.transform.SetParent(_visualRoot, false);
            piece.transform.localPosition = localPos;
            piece.transform.localScale = scale;
            piece.transform.localRotation = Quaternion.Euler(euler);
            Destroy(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void Update()
        {
            if (_visualRoot != null)
            {
                _visualRoot.Rotate(Vector3.up, 95f * Time.deltaTime, Space.World);
                float bob = Mathf.Sin(Time.time * 3.2f) * 0.14f;
                transform.position = _basePosition + new Vector3(0f, bob, 0f);
            }

            if (!IsAvailable) return;
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.CurrentPhase == GamePhase.Waiting ||
                GameManager.Instance.CurrentPhase == GamePhase.GameOver)
            {
                return;
            }

            // 가까이 온 캐릭터 중 해당 파츠가 없는 캐릭터가 즉시 획득
            var fighters = GameManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                if (f.HasPart(partType)) continue;

                Vector3 delta = f.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= pickupRadius * pickupRadius)
                {
                    if (f.EquipPart(partType))
                    {
                        if (f.isPlayer)
                        {
                            string partName = partType == PartType.Arms ? "팔" : "다리";
                            GameManager.Instance.ShowBanner($"[{partName}] 파츠 장착!", 1.8f);
                        }
                        Destroy(gameObject);
                        return;
                    }
                }
            }
        }
    }
}
