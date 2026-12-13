using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 2페이즈에서 배틀그라운드처럼 서서히 줄어드는 원형 자기장.
    /// </summary>
    public class SafeZone : MonoBehaviour
    {
        public float startRadius = 38f;
        public float minRadius = 4f;
        public float shrinkDuration = 55f;
        public float damagePerSecond = 8f;

        public float CurrentRadius { get; private set; }
        public bool IsActive { get; private set; }

        private float _shrinkTimer;
        private LineRenderer _ringLine;

        private void Awake()
        {
            CurrentRadius = startRadius;
            SetupRingVisual();
        }

        private void SetupRingVisual()
        {
            _ringLine = gameObject.GetComponent<LineRenderer>();
            if (_ringLine == null) _ringLine = gameObject.AddComponent<LineRenderer>();

            _ringLine.useWorldSpace = true;
            _ringLine.loop = true;
            _ringLine.startWidth = 0.45f;
            _ringLine.endWidth = 0.45f;
            _ringLine.positionCount = 64;
            _ringLine.sharedMaterial = VisualFactory.CreateColorMaterial(new Color(0.2f, 0.65f, 1f), 0.7f);
            _ringLine.enabled = false;
        }

        public void ActivateZone()
        {
            IsActive = true;
            _shrinkTimer = 0f;
            CurrentRadius = startRadius;
            if (_ringLine != null) _ringLine.enabled = true;
            UpdateRingPositions();
        }

        public void ResetZone()
        {
            IsActive = false;
            _shrinkTimer = 0f;
            CurrentRadius = startRadius;
            if (_ringLine != null) _ringLine.enabled = false;
        }

        public bool IsOutside(Vector3 position)
        {
            if (!IsActive) return false;
            Vector2 flat = new Vector2(position.x, position.z);
            return flat.magnitude > CurrentRadius;
        }

        private void Update()
        {
            if (!IsActive) return;

            _shrinkTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_shrinkTimer / Mathf.Max(1f, shrinkDuration));
            CurrentRadius = Mathf.Lerp(startRadius, minRadius, t);
            UpdateRingPositions();

            if (GameManager.Instance == null || GameManager.Instance.CurrentPhase != GamePhase.Gunfight)
                return;

            var fighters = GameManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;

                if (IsOutside(f.transform.position))
                {
                    f.TakeZoneDamage(damagePerSecond * Time.deltaTime);
                }
            }
        }

        private void UpdateRingPositions()
        {
            if (_ringLine == null) return;
            int count = _ringLine.positionCount;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * CurrentRadius;
                float z = Mathf.Sin(angle) * CurrentRadius;
                _ringLine.SetPosition(i, new Vector3(x, 0.3f, z));
            }
        }
    }
}
