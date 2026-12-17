using EdgeGap.Core.Data;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Gameplay.Weapons;
using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// 把移动/武器/连段参数灌进 Unity Animator（与 AC_Research_Player 对齐）。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class ResearchAnimatorDriver : MonoBehaviour
    {
        static readonly int MoveXId = Animator.StringToHash("MoveX");
        static readonly int MoveYId = Animator.StringToHash("MoveY");
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int WeaponId = Animator.StringToHash("Weapon");
        static readonly int ComboStepId = Animator.StringToHash("ComboStep");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HurtId = Animator.StringToHash("Hurt");
        static readonly int DeadId = Animator.StringToHash("Dead");

        [SerializeField] Animator animator;
        [SerializeField] CombatMotor combat;
        [SerializeField] Health health;
        [SerializeField] PlayerMotor playerMotor;
        [SerializeField] WeaponSlots weapons;
        [SerializeField] CharacterController controller;

        int _lastCombo = -1;
        bool _wasAttacking;

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (combat == null) combat = GetComponent<CombatMotor>();
            if (health == null) health = GetComponent<Health>();
            if (playerMotor == null) playerMotor = GetComponent<PlayerMotor>();
            if (weapons == null) weapons = GetComponent<WeaponSlots>();
            if (controller == null) controller = GetComponent<CharacterController>();
        }

        void OnEnable()
        {
            if (health != null)
            {
                health.OnDamaged += HandleDamaged;
                health.OnDied += HandleDied;
            }
            if (combat != null)
                combat.OnAttackPoseStarted += HandleAttackPose;
        }

        void OnDisable()
        {
            if (health != null)
            {
                health.OnDamaged -= HandleDamaged;
                health.OnDied -= HandleDied;
            }
            if (combat != null)
                combat.OnAttackPoseStarted -= HandleAttackPose;
        }

        void Update()
        {
            if (animator == null || !animator.isActiveAndEnabled)
                return;

            float mx = 0f, my = 0f, speed = 0f;
            if (playerMotor != null)
            {
                mx = playerMotor.LocalMoveX;
                my = playerMotor.LocalMoveY;
                speed = playerMotor.PlanarSpeed;
            }
            else if (controller != null)
            {
                Vector3 v = controller.velocity;
                v.y = 0f;
                speed = v.magnitude;
                Vector3 local = transform.InverseTransformDirection(v);
                if (speed > 0.01f)
                {
                    mx = local.x / speed;
                    my = local.z / speed;
                }
            }

            animator.SetFloat(MoveXId, mx);
            animator.SetFloat(MoveYId, my);
            animator.SetFloat(SpeedId, speed);

            WeaponFamily family = weapons != null ? weapons.Equipped : WeaponFamily.Blade;
            animator.SetInteger(WeaponId, (int)family);

            int combo = combat != null ? combat.ComboIndex : 0;
            animator.SetInteger(ComboStepId, combo);

            bool attacking = combat != null && combat.IsAttacking;
            if (attacking && !_wasAttacking)
                animator.SetTrigger(AttackId);
            _wasAttacking = attacking;

            if (health != null)
                animator.SetBool(DeadId, health.IsDead);
        }

        void HandleAttackPose(int step)
        {
            if (animator == null) return;
            animator.SetInteger(ComboStepId, step);
            if (step != _lastCombo)
            {
                animator.SetTrigger(AttackId);
                _lastCombo = step;
            }
        }

        void HandleDamaged(float amount, float remaining) => animator?.SetTrigger(HurtId);

        void HandleDied() => animator?.SetBool(DeadId, true);
    }
}
