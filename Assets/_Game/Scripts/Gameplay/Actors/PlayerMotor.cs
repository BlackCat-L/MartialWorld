using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// 第三人称移动。默认「朝向相机 + 四向相对位移」，喂给 ResearchAnimFsm / Animator 的 MoveX/MoveY。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 5.5f;
        [SerializeField] float rotateSpeed = 12f;
        [SerializeField] float gravity = -20f;
        [SerializeField] Transform cameraPivot;
        [Tooltip("关=保持面朝相机前方并播前/后/左/右走；开=转身朝移动方向（旧白盒）")]
        [SerializeField] bool faceMoveDirection;
        [Tooltip("流星角色网格朝 -Z，需 +180° 才让视觉背对镜头、面朝世界前方")]
        [SerializeField] float yawOffsetDegrees = 180f;

        CharacterController _controller;
        CombatMotor _combat;
        float _verticalVelocity;
        float _localMoveX;
        float _localMoveY;
        float _planarSpeed;
        bool _hasMoveInput;

        public float LocalMoveX => _localMoveX;
        public float LocalMoveY => _localMoveY;
        public float PlanarSpeed => _planarSpeed;
        /// <summary>有 WASD 输入才为 true；FSM 用它进走路，避免无操作时被速度噪声拖进 Move。</summary>
        public bool HasMoveInput => _hasMoveInput;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _combat = GetComponent<CombatMotor>();
            if (cameraPivot == null && Camera.main != null)
                cameraPivot = Camera.main.transform;
        }

        void Start()
        {
            // 出生对齐一次：背对镜头；之后无输入不转，避免跟相机空转绕圈
            SnapFacing(GetPlanarForward());
        }

        void Update()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 input = new Vector3(h, 0f, v);
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            bool attacking = _combat != null && _combat.IsAttacking;
            _hasMoveInput = !attacking && input.sqrMagnitude > 0.0001f;

            Vector3 camForward = GetPlanarForward();
            Vector3 camRight = Vector3.Cross(Vector3.up, camForward).normalized;

            Vector3 move = Vector3.zero;
            if (_hasMoveInput)
            {
                move = (camForward * input.z + camRight * input.x) * moveSpeed;

                Vector3 faceDir = faceMoveDirection ? move.normalized : camForward;
                if (faceDir.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(faceDir, Vector3.up)
                                          * Quaternion.Euler(0f, yawOffsetDegrees, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotateSpeed * Time.deltaTime);
                }
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            _verticalVelocity += gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _controller.Move(move * Time.deltaTime);

            Vector3 planar = _controller.velocity;
            planar.y = 0f;
            // 无输入时平面速度清零上报，防止残留/滑步把动画顶进走路
            _planarSpeed = _hasMoveInput ? planar.magnitude : 0f;

            if (!_hasMoveInput)
            {
                _localMoveX = 0f;
                _localMoveY = 0f;
            }
            else if (faceMoveDirection)
            {
                _localMoveX = 0f;
                _localMoveY = 1f;
            }
            else
            {
                _localMoveX = input.x;
                _localMoveY = input.z;
            }
        }

        void SnapFacing(Vector3 faceDir)
        {
            if (faceDir.sqrMagnitude < 0.0001f)
                faceDir = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up)
                                 * Quaternion.Euler(0f, yawOffsetDegrees, 0f);
        }

        Vector3 GetPlanarForward()
        {
            if (cameraPivot == null)
                return transform.forward;

            Vector3 f = cameraPivot.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.0001f)
                f = transform.forward;
            return f.normalized;
        }
    }
}
