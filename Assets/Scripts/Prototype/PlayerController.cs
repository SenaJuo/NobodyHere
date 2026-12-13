using UnityEngine;
using UnityEngine.InputSystem;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 플레이어 입력(WASD, 마우스 시점, Space 점프, 좌클릭 공격/발차기/총격, E 시체 파밍) 및 3인칭 카메라 제어.
    /// </summary>
    [RequireComponent(typeof(FighterCharacter))]
    public class PlayerController : MonoBehaviour
    {
        public float mouseSensitivity = 0.18f;
        public float cameraDistance = 6.2f;
        public float cameraHeight = 2.6f;
        public float shoulderOffset = 0.65f;

        private FighterCharacter _fighter;
        private Camera _cam;
        private float _yaw;
        private float _pitch = 16f;

        private void Awake()
        {
            _fighter = GetComponent<FighterCharacter>();
        }

        private void Start()
        {
            if (_cam == null) _cam = Camera.main;
            _yaw = transform.eulerAngles.y;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SetCamera(Camera cam)
        {
            _cam = cam;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (GameManager.Instance != null && GameManager.Instance.CurrentPhase == GamePhase.GameOver)
            {
                return;
            }

            // ESC로 커서 잠금 토글
            if (kb.escapeKey.wasPressedThisFrame)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }
            else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (!_fighter.IsAlive) return;

            // 마우스 회전
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, -25f, 55f);
            }

            // 이동 입력
            float h = 0f;
            float v = 0f;
            if (kb.aKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed) h += 1f;
            if (kb.sKey.isPressed) v -= 1f;
            if (kb.wKey.isPressed) v += 1f;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 forward = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;
            Vector3 moveDir = forward * v + right * h;

            bool jumpPressed = kb.spaceKey.wasPressedThisFrame;
            _fighter.Move(moveDir, jumpPressed);

            // 바라보는 방향: 2페이즈 총기 보유 시 항상 카메라 정면, 그 외에는 이동 방향 또는 카메라 정면
            bool aimForward = GameManager.Instance != null &&
                              GameManager.Instance.CurrentPhase == GamePhase.Gunfight &&
                              _fighter.HasArms;

            if (aimForward || moveDir.sqrMagnitude < 0.01f)
            {
                _fighter.FaceDirection(forward);
            }
            else
            {
                _fighter.FaceDirection(moveDir);
            }

            // 좌클릭: 펀치(1페이즈) / 총격(2페이즈) — 팔 필요
            if (mouse.leftButton.isPressed)
            {
                Vector3 aimDir = GetCameraAimDirection();
                _fighter.TryPrimaryAttack(aimDir);
            }

            // 우클릭: 발차기 — 다리 필요
            if (mouse.rightButton.isPressed)
            {
                _fighter.TryKickAttack();
            }

            // 시체 파밍 (E키)
            if (kb.eKey.wasPressedThisFrame)
            {
                _fighter.TryLootNearbyCorpse();
            }
        }

        private void LateUpdate()
        {
            if (_cam == null) return;

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pivot = transform.position + Vector3.up * cameraHeight;
            Vector3 desiredOffset = rot * new Vector3(shoulderOffset, 0f, -cameraDistance);
            Vector3 desiredPos = pivot + desiredOffset;

            // 벽 충돌 방지
            Vector3 dir = desiredPos - pivot;
            if (Physics.Raycast(pivot, dir.normalized, out RaycastHit hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<FighterCharacter>() == null)
                {
                    desiredPos = hit.point - dir.normalized * 0.3f;
                }
            }

            // 카메라 쉐이크 적용
            if (JuiceManager.Instance != null && JuiceManager.Instance.CameraShakeAmount > 0.001f)
            {
                desiredPos += Random.insideUnitSphere * JuiceManager.Instance.CameraShakeAmount;
            }

            _cam.transform.position = desiredPos;
            _cam.transform.LookAt(pivot + rot * Vector3.forward * 12f);
        }

        private Vector3 GetCameraAimDirection()
        {
            if (_cam == null) return transform.forward;

            Ray ray = _cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = ray.origin + ray.direction * 60f;

            if (Physics.Raycast(ray, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<FighterCharacter>() != _fighter)
                {
                    targetPoint = hit.point;
                }
            }

            Vector3 origin = transform.position + Vector3.up * 1.2f;
            return (targetPoint - origin).normalized;
        }
    }
}
