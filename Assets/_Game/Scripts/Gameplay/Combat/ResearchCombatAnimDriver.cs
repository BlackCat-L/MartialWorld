using System.IO;
using EdgeGap.Research.Character;
using UnityEngine;

namespace EdgeGap.Gameplay.Combat
{
    /// <summary>
    /// 已由 <see cref="EdgeGap.Gameplay.Actors.ResearchAnimFsm"/> 取代，保留仅为兼容旧场景。
    /// </summary>
    [System.Obsolete("Use ResearchAnimFsm instead.")]
    [RequireComponent(typeof(CombatMotor))]
    [RequireComponent(typeof(ResearchAmbPlayer))]
    public sealed class ResearchCombatAnimDriver : MonoBehaviour
    {
        [SerializeField] CombatMotor motor;
        [SerializeField] ResearchAmbPlayer amb;

        [SerializeField] string idleAmbPath;
        [SerializeField] int idleStart = 1;
        [SerializeField] int idleEnd = 65;

        [SerializeField] string attackAmbPath;
        [SerializeField] int attackStart = 3511;
        [SerializeField] int attackEnd = 3533;

        bool _wasAttacking;

        public void Configure(string idlePath, int idleS, int idleE, string attackPath, int atkS, int atkE)
        {
            idleAmbPath = idlePath;
            idleStart = idleS;
            idleEnd = idleE;
            attackAmbPath = attackPath;
            attackStart = atkS;
            attackEnd = atkE;
        }

        void Awake()
        {
            if (motor == null) motor = GetComponent<CombatMotor>();
            if (amb == null) amb = GetComponent<ResearchAmbPlayer>();
        }

        void OnEnable()
        {
            if (amb != null)
                amb.OnClipFinished += HandleClipFinished;
        }

        void OnDisable()
        {
            if (amb != null)
                amb.OnClipFinished -= HandleClipFinished;
        }

        void Start()
        {
            if (string.IsNullOrEmpty(idleAmbPath) && amb != null)
                idleAmbPath = amb.AmbPath;
            if (string.IsNullOrEmpty(attackAmbPath))
                attackAmbPath = ResolveCharacterAmb();

            PlayIdle();
        }

        void Update()
        {
            if (motor == null || amb == null)
                return;

            bool attacking = motor.IsAttacking;
            if (attacking && !_wasAttacking)
                PlayAttack();
            _wasAttacking = attacking;
        }

        void HandleClipFinished()
        {
            if (motor != null && motor.IsAttacking)
                return;
            PlayIdle();
        }

        void PlayIdle()
        {
            if (amb == null || string.IsNullOrEmpty(idleAmbPath) || !File.Exists(idleAmbPath))
                return;
            amb.PlayClip(idleAmbPath, idleStart, idleEnd, loop: true);
        }

        void PlayAttack()
        {
            if (amb == null)
                return;
            string path = !string.IsNullOrEmpty(attackAmbPath) && File.Exists(attackAmbPath)
                ? attackAmbPath
                : idleAmbPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;
            amb.PlayClip(path, attackStart, attackEnd, loop: false);
        }

        static string ResolveCharacterAmb()
        {
            string[] candidates =
            {
                Path.Combine(Application.dataPath, "Art/流星素材/01-美术/模型-角色骨骼皮肤/Common/character.amb"),
                Path.GetFullPath("Assets/Art/流星素材/01-美术/模型-角色骨骼皮肤/Common/character.amb")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                    return candidates[i];
            }
            return null;
        }
    }
}
