using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 사망한 캐릭터의 시체. 살아있는 플레이어나 AI가 가까이 와서 자신에게 없는 부위를 파밍할 수 있다.
    /// </summary>
    public class CorpseLoot : MonoBehaviour
    {
        public string ownerName;
        public bool hasArms;
        public bool hasLegs;
        public float lootRadius = 2.8f;

        private GameObject _armsVisual;
        private GameObject _legsVisual;
        private GameObject _beaconRing;

        public bool HasAnyPart => hasArms || hasLegs;

        public static CorpseLoot CreateFrom(FighterCharacter fighter)
        {
            var go = new GameObject($"Corpse_{fighter.displayName}");
            go.transform.position = new Vector3(fighter.transform.position.x, 0.35f, fighter.transform.position.z);
            go.transform.rotation = Quaternion.Euler(0f, fighter.transform.eulerAngles.y, 0f);

            var corpse = go.AddComponent<CorpseLoot>();
            corpse.ownerName = fighter.displayName;
            corpse.hasArms = fighter.HasArms;
            corpse.hasLegs = fighter.HasLegs;
            corpse.BuildVisual(fighter.bodyColor);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterCorpse(corpse);
            }

            return corpse;
        }

        private void BuildVisual(Color originalColor)
        {
            // 쓰러진 몸체 루트
            var bodyRoot = new GameObject("FallenBody").transform;
            bodyRoot.SetParent(transform, false);
            bodyRoot.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Color deadColor = Color.Lerp(originalColor, Color.gray, 0.55f);
            Material bodyMat = VisualFactory.CreateColorMaterial(deadColor);
            Material armMat = VisualFactory.CreateColorMaterial(new Color(1f, 0.55f, 0.15f), 0.2f);
            Material legMat = VisualFactory.CreateColorMaterial(new Color(0.15f, 0.8f, 1f), 0.2f);

            // 몸통
            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.transform.SetParent(bodyRoot, false);
            torso.transform.localScale = new Vector3(0.75f, 0.55f, 0.65f);
            Destroy(torso.GetComponent<Collider>());
            torso.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // 머리
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(bodyRoot, false);
            head.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            head.transform.localScale = Vector3.one * 0.55f;
            Destroy(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // 팔 비주얼
            _armsVisual = new GameObject("CorpseArms");
            _armsVisual.transform.SetParent(bodyRoot, false);
            CreateLimb(_armsVisual.transform, new Vector3(-0.55f, 0.1f, 0f), new Vector3(0.22f, 0.55f, 0.22f), new Vector3(0f, 0f, 20f), armMat);
            CreateLimb(_armsVisual.transform, new Vector3(0.55f, 0.1f, 0f), new Vector3(0.22f, 0.55f, 0.22f), new Vector3(0f, 0f, -20f), armMat);

            // 다리 비주얼
            _legsVisual = new GameObject("CorpseLegs");
            _legsVisual.transform.SetParent(bodyRoot, false);
            CreateLimb(_legsVisual.transform, new Vector3(-0.22f, -0.8f, 0f), new Vector3(0.25f, 0.55f, 0.25f), Vector3.zero, legMat);
            CreateLimb(_legsVisual.transform, new Vector3(0.22f, -0.8f, 0f), new Vector3(0.25f, 0.55f, 0.25f), Vector3.zero, legMat);

            // 파밍 가능한 파츠가 남아있음을 알리는 바닥 링
            _beaconRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _beaconRing.name = "LootBeacon";
            _beaconRing.transform.SetParent(transform, false);
            _beaconRing.transform.localPosition = new Vector3(0f, -0.32f, 0f);
            _beaconRing.transform.localScale = new Vector3(2.0f, 0.03f, 2.0f);
            Destroy(_beaconRing.GetComponent<Collider>());
            _beaconRing.GetComponent<Renderer>().sharedMaterial = VisualFactory.CreateColorMaterial(new Color(1f, 0.9f, 0.25f), 0.45f);

            RefreshVisuals();
        }

        private void CreateLimb(Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var limb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            limb.transform.SetParent(parent, false);
            limb.transform.localPosition = pos;
            limb.transform.localScale = scale;
            limb.transform.localRotation = Quaternion.Euler(euler);
            Destroy(limb.GetComponent<Collider>());
            limb.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public bool CanLootFor(FighterCharacter fighter)
        {
            if (fighter == null || !fighter.IsAlive) return false;
            return (hasArms && !fighter.HasArms) || (hasLegs && !fighter.HasLegs);
        }

        public string GetLootPromptFor(FighterCharacter fighter)
        {
            bool canArms = hasArms && !fighter.HasArms;
            bool canLegs = hasLegs && !fighter.HasLegs;

            if (canArms && canLegs) return "[E] 시체 파밍: 팔 & 다리";
            if (canArms) return "[E] 시체 파밍: 팔";
            if (canLegs) return "[E] 시체 파밍: 다리";
            return string.Empty;
        }

        /// <summary>
        /// 요청한 캐릭터에게 없는 부위만 시체에서 파밍하여 장착시킨다.
        /// </summary>
        public bool TryLootMissingParts(FighterCharacter fighter, out string lootedText)
        {
            lootedText = string.Empty;
            if (!CanLootFor(fighter)) return false;

            bool tookArms = false;
            bool tookLegs = false;

            if (hasArms && !fighter.HasArms)
            {
                hasArms = false;
                fighter.EquipPart(PartType.Arms);
                tookArms = true;
            }

            if (hasLegs && !fighter.HasLegs)
            {
                hasLegs = false;
                fighter.EquipPart(PartType.Legs);
                tookLegs = true;
            }

            RefreshVisuals();

            if (tookArms && tookLegs) lootedText = "팔, 다리";
            else if (tookArms) lootedText = "팔";
            else if (tookLegs) lootedText = "다리";

            return tookArms || tookLegs;
        }

        private void RefreshVisuals()
        {
            if (_armsVisual != null) _armsVisual.SetActive(hasArms);
            if (_legsVisual != null) _legsVisual.SetActive(hasLegs);
            if (_beaconRing != null) _beaconRing.SetActive(HasAnyPart);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.UnregisterCorpse(this);
            }
        }
    }
}
