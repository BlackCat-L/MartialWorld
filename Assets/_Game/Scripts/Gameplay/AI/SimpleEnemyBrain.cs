using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Gameplay.AI
{
    /// <summary>
    /// Whitebox AI: chase player, attack in range, die → notify wave director.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(CombatMotor))]
    public sealed class SimpleEnemyBrain : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 3.2f;
        [SerializeField] float attackRange = 1.7f;
        [SerializeField] float attackCooldown = 1.1f;
        [SerializeField] float gravity = -20f;
        [SerializeField] Transform target;

        CharacterController _cc;
        CombatMotor _motor;
        Health _health;
        float _cooldown;
        float _vertical;

        public Health Health => _health;
        public System.Action<SimpleEnemyBrain> OnDied;

        public void SetTarget(Transform t) => target = t;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _motor = GetComponent<CombatMotor>();
            _health = GetComponent<Health>();
            _motor.SetPlayerControlled(false);
        }

        void OnEnable()
        {
            _health.OnDied += HandleDied;
        }

        void OnDisable()
        {
            _health.OnDied -= HandleDied;
        }

        void Update()
        {
            if (_health.IsDead)
                return;

            if (target == null)
            {
                var player = GameObject.Find("Player");
                if (player != null)
                    target = player.transform;
            }

            _cooldown -= Time.deltaTime;

            Vector3 move = Vector3.zero;
            if (target != null)
            {
                Vector3 to = target.position - transform.position;
                to.y = 0f;
                float dist = to.magnitude;

                if (dist > 0.05f)
                {
                    Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
                }

                if (dist > attackRange)
                {
                    move = to.normalized * moveSpeed;
                }
                else if (_cooldown <= 0f && !_motor.IsAttacking)
                {
                    if (_motor.RequestAttack())
                        _cooldown = attackCooldown;
                }
            }

            if (_cc.isGrounded && _vertical < 0f)
                _vertical = -2f;
            _vertical += gravity * Time.deltaTime;
            move.y = _vertical;
            _cc.Move(move * Time.deltaTime);
        }

        void HandleDied()
        {
            OnDied?.Invoke(this);
            gameObject.SetActive(false);
        }
    }
}
