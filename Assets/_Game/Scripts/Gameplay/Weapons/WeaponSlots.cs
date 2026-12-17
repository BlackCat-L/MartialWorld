using System;
using EdgeGap.Core.Data;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Presentation.Ui;
using UnityEngine;

namespace EdgeGap.Gameplay.Weapons
{
    /// <summary>
    /// v0.1: Blade（默认 AAA）+ Dagger（拾取后可换）。E / Q 切换。
    /// </summary>
    public sealed class WeaponSlots : MonoBehaviour
    {
        [SerializeField] CombatMotor combatMotor;
        [SerializeField] CombatPose bladePose;
        [SerializeField] CombatPose daggerPose;
        [SerializeField] CombatPose[] bladeChain;
        [SerializeField] CombatPose[] daggerChain;
        [SerializeField] HudView hud;
        [SerializeField] Transform bladeVisual;
        [SerializeField] Transform daggerVisual;
        [SerializeField] bool hasDagger;

        WeaponFamily _equipped = WeaponFamily.Blade;

        public WeaponFamily Equipped => _equipped;
        public bool HasDagger => hasDagger;
        public event Action<WeaponFamily> OnWeaponChanged;

        void Awake()
        {
            if (combatMotor == null)
                combatMotor = GetComponent<CombatMotor>();
            if (hud == null)
                hud = FindObjectOfType<HudView>();
            ApplyVisuals();
            Equip(_equipped, force: true);
        }

        void Update()
        {
            if (!hasDagger)
                return;
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Q))
                Toggle();
        }

        public void PickupDagger()
        {
            hasDagger = true;
            Equip(WeaponFamily.Dagger, force: true);
        }

        public void Equip(WeaponFamily family, bool force = false)
        {
            if (!force && family == _equipped)
                return;
            if (family == WeaponFamily.Dagger && !hasDagger)
                return;

            _equipped = family;
            ApplyCombatChain();
            ApplyVisuals();
            if (hud != null)
                hud.SetWeaponName(family == WeaponFamily.Dagger ? "匕首" : "刀");

            OnWeaponChanged?.Invoke(_equipped);
        }

        public void Toggle()
        {
            if (!hasDagger)
                return;
            Equip(_equipped == WeaponFamily.Dagger ? WeaponFamily.Blade : WeaponFamily.Dagger);
        }

        public void BindPoses(CombatPose blade, CombatPose dagger)
        {
            bladePose = blade;
            daggerPose = dagger;
            if (bladeChain == null || bladeChain.Length == 0)
                bladeChain = blade != null ? new[] { blade } : null;
            if (daggerChain == null || daggerChain.Length == 0)
                daggerChain = dagger != null ? new[] { dagger } : null;
        }

        public void BindChains(CombatPose[] blade, CombatPose[] dagger)
        {
            bladeChain = blade;
            daggerChain = dagger;
            bladePose = blade != null && blade.Length > 0 ? blade[0] : null;
            daggerPose = dagger != null && dagger.Length > 0 ? dagger[0] : null;
        }

        public void BindVisuals(Transform blade, Transform dagger)
        {
            bladeVisual = blade;
            daggerVisual = dagger;
            ApplyVisuals();
        }

        void ApplyCombatChain()
        {
            if (combatMotor == null)
                return;

            if (_equipped == WeaponFamily.Dagger)
            {
                if (daggerChain != null && daggerChain.Length > 0)
                    combatMotor.SetLightChain(daggerChain);
                else if (daggerPose != null)
                    combatMotor.SetLightPose(daggerPose);
            }
            else
            {
                if (bladeChain != null && bladeChain.Length > 0)
                    combatMotor.SetLightChain(bladeChain);
                else if (bladePose != null)
                    combatMotor.SetLightPose(bladePose);
            }
        }

        void ApplyVisuals()
        {
            if (bladeVisual != null)
                bladeVisual.gameObject.SetActive(_equipped == WeaponFamily.Blade);
            if (daggerVisual != null)
                daggerVisual.gameObject.SetActive(_equipped == WeaponFamily.Dagger && hasDagger);
        }
    }
}
