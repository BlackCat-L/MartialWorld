using UnityEngine;

namespace EdgeGap.Presentation.CameraRig
{
    /// <summary>
    /// Simple orbit follow camera for whitebox. Replaceable later without touching combat.
    /// Pulls in on wall hits so the view does not clip inside dense market geometry.
    /// </summary>
    public sealed class ThirdPersonCameraFollow : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Vector3 pivotOffset = new Vector3(0f, 1.4f, 0f);
        [SerializeField] float distance = 3.2f;
        [SerializeField] float minDistance = 0.85f;
        [SerializeField] float collisionRadius = 0.28f;
        [SerializeField] float shoulderOffset = 0.28f;
        [SerializeField] float minPitch = -12f;
        [SerializeField] float maxPitch = 48f;
        [SerializeField] float mouseSensitivity = 1.8f;
        [SerializeField] float followLerp = 16f;
        [SerializeField] float recoverLerp = 6f;
        [SerializeField] LayerMask collisionMask = ~0;

        float _yaw;
        float _pitch = 18f;
        float _currentDistance;
        bool _snapped;

        public void SetTarget(Transform t)
        {
            target = t;
            _snapped = false;
            _currentDistance = distance;
        }

        void LateUpdate()
        {
            if (target == null)
                return;

            if (Input.GetMouseButtonDown(1))
                Cursor.lockState = CursorLockMode.Locked;
            if (Input.GetKeyDown(KeyCode.Escape))
                Cursor.lockState = CursorLockMode.None;

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                _pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }

            Vector3 pivot = target.position + pivotOffset;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 offset = rot * new Vector3(shoulderOffset, 0f, -distance);
            Vector3 desired = pivot + offset;

            float blocked = ResolveDistance(pivot, desired);
            // 遇障立刻缩进，离开障碍再慢慢拉远——避免插值把镜头留在墙里
            if (blocked < _currentDistance - 0.01f)
                _currentDistance = blocked;
            else
                _currentDistance = Mathf.Lerp(_currentDistance, blocked, 1f - Mathf.Exp(-recoverLerp * Time.deltaTime));

            Vector3 dir = offset.sqrMagnitude > 1e-6f ? offset.normalized : (rot * Vector3.back);
            Vector3 pos = pivot + dir * _currentDistance;

            if (!_snapped || (transform.position - pos).sqrMagnitude > 36f)
            {
                transform.position = pos;
                transform.rotation = rot;
                _currentDistance = blocked;
                _snapped = true;
                return;
            }

            transform.position = pos;
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-followLerp * Time.deltaTime));
        }

        float ResolveDistance(Vector3 pivot, Vector3 desired)
        {
            Vector3 toCam = desired - pivot;
            float want = toCam.magnitude;
            if (want < 1e-4f)
                return minDistance;

            Vector3 dir = toCam / want;

            // 起点略离开角色，减少打到自身 Hurtbox / 地面误判
            float startPad = 0.12f;
            Vector3 origin = pivot + dir * startPad;
            float castDist = Mathf.Max(0f, want - startPad);

            float best = want;
            if (Physics.SphereCast(origin, collisionRadius, dir, out var hit, castDist, collisionMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (!IsTargetCollider(hit.collider))
                    best = Mathf.Min(best, hit.distance + startPad - collisionRadius * 0.35f);
            }

            // 再扫一遍，抓住 SphereCast 起点已在碰撞体内的情况
            var hits = Physics.OverlapSphere(desired, collisionRadius, collisionMask, QueryTriggerInteraction.Ignore);
            if (hits != null)
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i] == null || IsTargetCollider(hits[i]))
                        continue;
                    // 镜头目标点已在墙内：压到最小距离
                    best = Mathf.Min(best, minDistance);
                    break;
                }
            }

            return Mathf.Clamp(best, minDistance, want);
        }

        bool IsTargetCollider(Collider c)
        {
            if (target == null || c == null)
                return false;
            var t = c.transform;
            return t == target || t.IsChildOf(target);
        }
    }
}
