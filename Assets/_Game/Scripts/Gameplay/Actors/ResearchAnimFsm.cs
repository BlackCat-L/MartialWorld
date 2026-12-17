using System;
using System.IO;
using EdgeGap.Core.Data;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Gameplay.Weapons;
using EdgeGap.Research.Character;
using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// 研究用 AMB 动画状态机（四向走 + 持武姿态 + 刀/匕首 AAA 连段）。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ResearchAmbPlayer))]
    [DefaultExecutionOrder(50)]
    public sealed class ResearchAnimFsm : MonoBehaviour
    {
        public enum State
        {
            Idle = 0,
            Move = 1,
            Attack = 2,
            Hurt = 3,
            Dead = 4
        }

        [Serializable]
        public struct ClipRef
        {
            public string ambPath;
            public int start;
            public int end;
            public bool loop;

            public bool IsValid => !string.IsNullOrEmpty(ambPath) && end >= start;

            public bool SameRange(in ClipRef other) =>
                ambPath == other.ambPath && start == other.start && end == other.end && loop == other.loop;
        }

        [Header("Refs")]
        [SerializeField] ResearchAmbPlayer amb;
        [SerializeField] CombatMotor combat;
        [SerializeField] Health health;
        [SerializeField] CharacterController controller;
        [SerializeField] PlayerMotor playerMotor;
        [SerializeField] WeaponSlots weapons;

        [Header("Parameters")]
        [SerializeField] float speed;
        [SerializeField] float moveX;
        [SerializeField] float moveY;
        [SerializeField] WeaponFamily weapon = WeaponFamily.Blade;
        [SerializeField] int comboStep;
        [SerializeField] bool attack;
        [SerializeField] bool hurt;
        [SerializeField] bool dead;
        [SerializeField] float moveSpeedThreshold = 0.35f;
        [SerializeField] float hurtLockSeconds = 0.35f;
        [SerializeField] float dirDeadzone = 0.25f;

        [Header("Clips — Idle / Stance")]
        [SerializeField] ClipRef idleClip;
        [SerializeField] ClipRef stanceBlade;
        [SerializeField] ClipRef stanceDagger;

        [Header("Clips — Locomotion 四向")]
        [SerializeField] ClipRef walkForward;
        [SerializeField] ClipRef walkRight;
        [SerializeField] ClipRef walkLeft;
        [SerializeField] ClipRef walkBack;

        [Header("Clips — Blade AAA")]
        [SerializeField] ClipRef attackBlade;
        [SerializeField] ClipRef attackBlade2;
        [SerializeField] ClipRef attackBlade3;

        [Header("Clips — Dagger AAA")]
        [SerializeField] ClipRef attackDagger;
        [SerializeField] ClipRef attackDagger2;
        [SerializeField] ClipRef attackDagger3;

        [SerializeField] ClipRef attackFallback;

        [Header("Clips — Hurt / Dead")]
        [SerializeField] ClipRef hurtClip;
        [SerializeField] ClipRef deadClip;

        State _state = State.Idle;
        MeteorPoseCatalog.Dir _moveDir = MeteorPoseCatalog.Dir.Idle;
        float _hurtTimer;
        bool _clipPlayingOneShot;
        ClipRef _playing;

        public State Current => _state;
        public float Speed { get => speed; set => speed = Mathf.Max(0f, value); }
        public WeaponFamily Weapon { get => weapon; set => weapon = value; }

        public void SetClips(ClipRef idle, ClipRef move, ClipRef attackClipIn, ClipRef hurt, ClipRef deadIn)
        {
            idleClip = idle;
            walkForward = move;
            attackFallback = attackClipIn;
            attackBlade = attackClipIn;
            hurtClip = hurt;
            deadClip = deadIn;
        }

        public void ApplyMeteorDefaults(string characterAmb, string sharedAmb = null)
        {
            if (string.IsNullOrEmpty(sharedAmb))
                sharedAmb = MeteorPoseCatalog.FindSharedAmb() ?? characterAmb;

            idleClip = MeteorPoseCatalog.Idle.ToClip(sharedAmb, characterAmb);
            stanceBlade = MeteorPoseCatalog.StanceBlade.ToClip(sharedAmb, characterAmb);
            stanceDagger = MeteorPoseCatalog.StanceDagger.ToClip(sharedAmb, characterAmb);

            walkForward = MeteorPoseCatalog.WalkForward.ToClip(sharedAmb, characterAmb);
            walkRight = MeteorPoseCatalog.WalkRight.ToClip(sharedAmb, characterAmb);
            walkLeft = MeteorPoseCatalog.WalkLeft.ToClip(sharedAmb, characterAmb);
            walkBack = MeteorPoseCatalog.WalkBack.ToClip(sharedAmb, characterAmb);

            attackBlade = MeteorPoseCatalog.BladeA.ToClip(sharedAmb, characterAmb);
            attackBlade2 = MeteorPoseCatalog.BladeAA.ToClip(sharedAmb, characterAmb);
            attackBlade3 = MeteorPoseCatalog.BladeAAA.ToClip(sharedAmb, characterAmb);

            attackDagger = MeteorPoseCatalog.DaggerA.ToClip(sharedAmb, characterAmb);
            attackDagger2 = MeteorPoseCatalog.DaggerAA.ToClip(sharedAmb, characterAmb);
            attackDagger3 = MeteorPoseCatalog.DaggerAAA.ToClip(sharedAmb, characterAmb);

            attackFallback = MeteorPoseCatalog.HiddenA.ToClip(sharedAmb, characterAmb);
            hurtClip = MeteorPoseCatalog.HurtBack.ToClip(sharedAmb, characterAmb);
            deadClip = hurtClip;
        }

        public void TriggerHurt()
        {
            if (dead) return;
            hurt = true;
            _hurtTimer = hurtLockSeconds;
        }

        public void SetDead(bool value) => dead = value;

        void Awake()
        {
            if (amb == null) amb = GetComponent<ResearchAmbPlayer>();
            if (combat == null) combat = GetComponent<CombatMotor>();
            if (health == null) health = GetComponent<Health>();
            if (controller == null) controller = GetComponent<CharacterController>();
            if (playerMotor == null) playerMotor = GetComponent<PlayerMotor>();
            if (weapons == null) weapons = GetComponent<WeaponSlots>();
        }

        void OnEnable()
        {
            if (amb != null) amb.OnClipFinished += OnAmbFinished;
            if (health != null)
            {
                health.OnDamaged += OnDamaged;
                health.OnDied += OnDied;
            }
            if (weapons != null)
                weapons.OnWeaponChanged += OnWeaponChanged;
            if (combat != null)
            {
                combat.OnAttackPoseStarted += OnAttackPoseStarted;
                combat.OnAttackEnded += OnAttackEnded;
            }
        }

        void OnDisable()
        {
            if (amb != null) amb.OnClipFinished -= OnAmbFinished;
            if (health != null)
            {
                health.OnDamaged -= OnDamaged;
                health.OnDied -= OnDied;
            }
            if (weapons != null)
                weapons.OnWeaponChanged -= OnWeaponChanged;
            if (combat != null)
            {
                combat.OnAttackPoseStarted -= OnAttackPoseStarted;
                combat.OnAttackEnded -= OnAttackEnded;
            }
        }

        void Start()
        {
            if (weapons != null)
                weapon = weapons.Equipped;
            EnterState(State.Idle, force: true);
        }

        void Update()
        {
            SampleParameters();
            TickHurtTimer();
            var next = EvaluateDesiredState();
            var dir = ResolveMoveDir();

            if (next != _state)
            {
                _moveDir = dir;
                EnterState(next, force: false);
            }
            else if (next == State.Move)
            {
                if (dir == MeteorPoseCatalog.Dir.Idle)
                    dir = _moveDir != MeteorPoseCatalog.Dir.Idle ? _moveDir : MeteorPoseCatalog.Dir.Forward;
                if (dir != _moveDir)
                {
                    _moveDir = dir;
                    PlayClip(ResolveMoveClip(dir), oneShot: false);
                }
            }
            else if (next == State.Idle && !_clipPlayingOneShot)
            {
                var idle = ResolveIdleClip();
                if (!idle.SameRange(_playing))
                    PlayClip(idle, oneShot: false);
            }
        }

        MeteorPoseCatalog.Dir ResolveMoveDir()
        {
            var dir = MeteorPoseCatalog.ResolveDir(moveX, moveY, dirDeadzone);
            if (dir != MeteorPoseCatalog.Dir.Idle)
                return dir;

            // 玩家无输入 → 绝不靠速度兜底续播走路（否则会原地绕圈）
            if (playerMotor != null)
                return MeteorPoseCatalog.Dir.Idle;

            if (speed < moveSpeedThreshold || controller == null)
                return MeteorPoseCatalog.Dir.Idle;

            Vector3 v = controller.velocity;
            v.y = 0f;
            if (v.sqrMagnitude < 0.01f)
                return MeteorPoseCatalog.Dir.Idle;
            Vector3 local = transform.InverseTransformDirection(v.normalized);
            return MeteorPoseCatalog.ResolveDir(local.x, local.z, dirDeadzone);
        }

        void SampleParameters()
        {
            if (playerMotor != null)
            {
                moveX = playerMotor.LocalMoveX;
                moveY = playerMotor.LocalMoveY;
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
                    moveX = local.x / Mathf.Max(speed, 0.01f);
                    moveY = local.z / Mathf.Max(speed, 0.01f);
                }
                else
                {
                    moveX = 0f;
                    moveY = 0f;
                }
            }

            if (combat != null)
            {
                attack = combat.IsAttacking;
                comboStep = combat.ComboIndex;
            }

            if (weapons != null)
                weapon = weapons.Equipped;

            if (health != null)
                dead = health.IsDead;
        }

        void TickHurtTimer()
        {
            if (!hurt) return;
            _hurtTimer -= Time.deltaTime;
            if (_hurtTimer <= 0f)
                hurt = false;
        }

        State EvaluateDesiredState()
        {
            if (dead) return State.Dead;
            if (hurt) return State.Hurt;
            if (attack) return State.Attack;
            // 玩家：必须有按键才走路；AI/无 Motor：仍用速度阈值
            if (playerMotor != null)
            {
                if (playerMotor.HasMoveInput)
                    return State.Move;
                return State.Idle;
            }
            if (speed >= moveSpeedThreshold) return State.Move;
            return State.Idle;
        }

        void EnterState(State next, bool force)
        {
            if (!force && next == _state) return;

            if (!force && _clipPlayingOneShot && _state == State.Attack && next == State.Move)
                return;

            _state = next;
            ClipRef clip;
            bool oneShot;
            switch (next)
            {
                case State.Move:
                {
                    var moveDir = ResolveMoveDir();
                    if (moveDir == MeteorPoseCatalog.Dir.Idle)
                        moveDir = _moveDir != MeteorPoseCatalog.Dir.Idle
                            ? _moveDir
                            : MeteorPoseCatalog.Dir.Forward;
                    _moveDir = moveDir;
                    clip = ResolveMoveClip(moveDir);
                    oneShot = false;
                    break;
                }
                case State.Attack:
                    clip = ResolveAttackClip(comboStep);
                    oneShot = true;
                    break;
                case State.Hurt:
                    clip = hurtClip.IsValid ? hurtClip : idleClip;
                    oneShot = true;
                    break;
                case State.Dead:
                    clip = deadClip.IsValid ? deadClip : (hurtClip.IsValid ? hurtClip : idleClip);
                    oneShot = !clip.loop;
                    break;
                default:
                    clip = ResolveIdleClip();
                    oneShot = false;
                    break;
            }

            PlayClip(clip, oneShot);
        }

        ClipRef ResolveIdleClip()
        {
            if (weapon == WeaponFamily.Dagger && stanceDagger.IsValid)
                return stanceDagger;
            if (weapon == WeaponFamily.Blade && stanceBlade.IsValid)
                return stanceBlade;
            return idleClip;
        }

        ClipRef ResolveMoveClip(MeteorPoseCatalog.Dir dir)
        {
            ClipRef c;
            switch (dir)
            {
                case MeteorPoseCatalog.Dir.Right: c = walkRight; break;
                case MeteorPoseCatalog.Dir.Left: c = walkLeft; break;
                case MeteorPoseCatalog.Dir.Back: c = walkBack; break;
                default: c = walkForward; break;
            }
            if (c.IsValid) return c;
            if (walkForward.IsValid) return walkForward;
            return idleClip;
        }

        ClipRef ResolveAttackClip(int step)
        {
            step = Mathf.Clamp(step, 0, 2);
            if (weapon == WeaponFamily.Dagger)
            {
                if (step == 1 && attackDagger2.IsValid) return attackDagger2;
                if (step == 2 && attackDagger3.IsValid) return attackDagger3;
                if (attackDagger.IsValid) return attackDagger;
            }

            if (weapon == WeaponFamily.Blade || weapon == WeaponFamily.Sword)
            {
                if (step == 1 && attackBlade2.IsValid) return attackBlade2;
                if (step == 2 && attackBlade3.IsValid) return attackBlade3;
                if (attackBlade.IsValid) return attackBlade;
            }

            if (attackFallback.IsValid) return attackFallback;
            if (attackBlade.IsValid) return attackBlade;
            return idleClip;
        }

        void PlayClip(ClipRef clip, bool oneShot)
        {
            if (!clip.IsValid || amb == null)
                return;
            if (!File.Exists(clip.ambPath))
            {
                Debug.LogWarning($"[ResearchAnimFsm] missing amb: {clip.ambPath}", this);
                return;
            }

            // 同区间不重复加载（换方向时 start/end 必变）
            if (clip.SameRange(_playing) && _clipPlayingOneShot == oneShot && amb.IsPlaying)
                return;

            _playing = clip;
            _clipPlayingOneShot = oneShot;
            amb.PlayClip(clip.ambPath, clip.start, clip.end, clip.loop);
        }

        void OnAttackPoseStarted(int step)
        {
            attack = true;
            comboStep = step;
            if (_state != State.Attack)
                EnterState(State.Attack, force: true);
            else
                PlayClip(ResolveAttackClip(step), oneShot: true);
        }

        void OnAttackEnded()
        {
            attack = false;
            comboStep = 0;
            _clipPlayingOneShot = false;
            if (_state == State.Attack)
            {
                SampleParameters();
                _moveDir = ResolveMoveDir();
                EnterState(EvaluateDesiredState(), force: true);
            }
        }

        void OnAmbFinished()
        {
            // 连段由 CombatMotor 切 Pose；AMB 播完且仍在攻击则等 Motor 结束
            if (_state == State.Attack && combat != null && combat.IsAttacking)
                return;

            _clipPlayingOneShot = false;
            if (_state == State.Attack)
                attack = false;
            if (_state == State.Hurt)
                hurt = false;

            EnterState(EvaluateDesiredState(), force: true);
        }

        void OnDamaged(float amount, float remaining) => TriggerHurt();

        void OnDied()
        {
            dead = true;
            EnterState(State.Dead, force: true);
        }

        void OnWeaponChanged(WeaponFamily family)
        {
            weapon = family;
            if (_state == State.Idle)
                PlayClip(ResolveIdleClip(), oneShot: false);
        }

        public static string FindCharacterAmb() => MeteorPoseCatalog.FindSharedAmb();
    }
}
