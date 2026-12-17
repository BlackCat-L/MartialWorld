using System;
using System.Collections.Generic;
using EdgeGap.Core.Data;
using UnityEngine;

namespace EdgeGap.Gameplay.Combat
{
    /// <summary>
    /// Pose 时间轴攻击：左键起招，NextPose 窗内再按进入下一段（A→AA→AAA）。
    /// </summary>
    public sealed class CombatMotor : MonoBehaviour
    {
        [SerializeField] CombatPose lightPose;
        [SerializeField] CombatPose[] lightChain;
        [SerializeField] Transform weaponPoint;
        [SerializeField] LayerMask hurtboxMask = ~0;
        [SerializeField] bool playerControlled = true;
        [SerializeField] bool debugDraw = true;

        CombatPose _active;
        float _poseElapsed;
        int _poseFrame;
        int _comboIndex;
        bool _comboBuffered;
        readonly HashSet<int> _hitIds = new HashSet<int>();
        bool _inAttack;
        bool _inputLocked;
        bool? _selfFriendly;

        public bool IsAttacking => _inAttack;
        public int ComboIndex => _comboIndex;
        public CombatPose ActivePose => _active;
        public CombatPose LightPose => lightPose;

        /// <summary>起招或连段切入新 Pose 时触发（参数=comboIndex）。</summary>
        public event Action<int> OnAttackPoseStarted;
        public event Action OnAttackEnded;

        public void SetLightPose(CombatPose pose)
        {
            lightPose = pose;
            if (pose != null)
                lightChain = new[] { pose };
        }

        public void SetLightChain(params CombatPose[] chain)
        {
            lightChain = chain;
            lightPose = chain != null && chain.Length > 0 ? chain[0] : null;
        }

        public void SetPlayerControlled(bool value) => playerControlled = value;
        public void SetInputLocked(bool locked) => _inputLocked = locked;

        public bool RequestAttack() => TryStartChain(0);

        void Awake()
        {
            var selfHurt = GetComponentInChildren<Hurtbox>();
            if (selfHurt != null)
                _selfFriendly = selfHurt.IsFriendly;
            if ((lightChain == null || lightChain.Length == 0) && lightPose != null)
                lightChain = new[] { lightPose };
        }

        void Update()
        {
            bool pressed = !_inputLocked && playerControlled && WantAttack();

            if (!_inAttack)
            {
                if (pressed)
                    TryStartChain(0);
                return;
            }

            if (_active == null)
            {
                EndAttack();
                return;
            }

            if (pressed && InNextPoseWindow() && HasNextCombo())
                _comboBuffered = true;

            _poseElapsed += Time.deltaTime;
            int fps = Mathf.Max(1, _active.clipFps);
            _poseFrame = Mathf.FloorToInt(_poseElapsed * fps);

            EvaluateHitWindows();

            if (_comboBuffered && InNextPoseWindow() && HasNextCombo())
            {
                _comboBuffered = false;
                TryStartChain(_comboIndex + 1);
                return;
            }

            if (_poseFrame > _active.total.end)
                EndAttack();
        }

        bool WantAttack()
        {
            return Input.GetButtonDown("Fire1") || Input.GetMouseButtonDown(0);
        }

        bool HasNextCombo()
        {
            return lightChain != null && _comboIndex + 1 < lightChain.Length && lightChain[_comboIndex + 1] != null;
        }

        bool InNextPoseWindow()
        {
            if (_active == null) return false;
            return _active.nextPoseWindow.Contains(_poseFrame);
        }

        bool TryStartChain(int index)
        {
            if (_inputLocked)
                return false;
            if (lightChain == null || index < 0 || index >= lightChain.Length)
                return false;

            var pose = lightChain[index];
            if (pose == null)
            {
                if (index == 0)
                    Debug.LogWarning("[EdgeGap] CombatMotor: lightChain[0] missing.", this);
                return false;
            }

            _active = pose;
            _comboIndex = index;
            _poseElapsed = 0f;
            _poseFrame = 0;
            _hitIds.Clear();
            _inAttack = true;
            _comboBuffered = false;
            OnAttackPoseStarted?.Invoke(_comboIndex);
            return true;
        }

        void EndAttack()
        {
            bool was = _inAttack;
            _inAttack = false;
            _active = null;
            _comboIndex = 0;
            _comboBuffered = false;
            _hitIds.Clear();
            if (was)
                OnAttackEnded?.Invoke();
        }

        void EvaluateHitWindows()
        {
            if (_active.attackWindows == null)
                return;

            var origin = weaponPoint != null ? weaponPoint : transform;
            for (int i = 0; i < _active.attackWindows.Length; i++)
            {
                var window = _active.attackWindows[i];
                if (window == null || _poseFrame < window.start || _poseFrame > window.end)
                    continue;

                Vector3 center = origin.TransformPoint(window.box.offset);
                Quaternion rot = origin.rotation * Quaternion.Euler(0f, window.box.rotationDeg, 0f);
                var hits = Physics.OverlapBox(center, window.box.size * 0.5f, rot, hurtboxMask, QueryTriggerInteraction.Collide);
                for (int h = 0; h < hits.Length; h++)
                {
                    var col = hits[h];
                    if (col.transform.IsChildOf(transform) || col.transform == transform)
                        continue;

                    var hurt = col.GetComponentInParent<Hurtbox>();
                    if (hurt == null || hurt.Health == null || hurt.Health.IsDead)
                        continue;

                    if (_selfFriendly.HasValue && hurt.IsFriendly == _selfFriendly.Value)
                        continue;

                    int id = hurt.Health.GetInstanceID();
                    if (window.oncePerTarget && !_hitIds.Add(id))
                        continue;

                    hurt.Health.ApplyDamage(window.damage);
                    Debug.Log($"[Combat] {name} hit {hurt.Health.name} dmg={window.damage} hp={hurt.Health.CurrentHp}/{hurt.Health.MaxHp} combo={_comboIndex}", this);
                }
            }
        }

        void OnDrawGizmos()
        {
            if (!debugDraw || !_inAttack || _active == null || _active.attackWindows == null)
                return;

            var origin = weaponPoint != null ? weaponPoint : transform;
            Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.35f);
            for (int i = 0; i < _active.attackWindows.Length; i++)
            {
                var window = _active.attackWindows[i];
                if (window == null || _poseFrame < window.start || _poseFrame > window.end)
                    continue;
                Vector3 center = origin.TransformPoint(window.box.offset);
                Matrix4x4 m = Matrix4x4.TRS(center, origin.rotation * Quaternion.Euler(0f, window.box.rotationDeg, 0f), Vector3.one);
                Gizmos.matrix = m;
                Gizmos.DrawCube(Vector3.zero, window.box.size);
                Gizmos.matrix = Matrix4x4.identity;
            }
        }
    }
}
