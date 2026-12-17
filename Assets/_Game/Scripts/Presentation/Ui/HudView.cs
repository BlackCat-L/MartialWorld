using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace EdgeGap.Presentation.Ui
{
    /// <summary>
    /// In-level HUD shell. Combat logic will drive these later.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] Image hpFill;
        [SerializeField] TMP_Text weaponLabel;
        [SerializeField] TMP_Text objectiveLabel;

        [SerializeField] string defaultWeapon = "武器：刀";
        [SerializeField] string defaultObjective = "Sn04 研究可玩：打败对面敌人。WASD 移动，右键锁视角，左键攻击。";

        void Awake()
        {
            if (hpFill == null)
            {
                var fillGo = GameObject.Find("HpFill");
                if (fillGo != null)
                    hpFill = fillGo.GetComponent<Image>();
            }

            if (weaponLabel == null)
            {
                var go = GameObject.Find("WeaponLabel");
                if (go != null)
                    weaponLabel = go.GetComponent<TMP_Text>();
            }

            if (objectiveLabel == null)
            {
                var go = GameObject.Find("ObjectiveLabel");
                if (go != null)
                    objectiveLabel = go.GetComponent<TMP_Text>();
            }

            SetHpNormalized(1f);

            // 不覆盖场景里已经写好的文案（例如 Sn04 中文目标）
            if (weaponLabel != null && string.IsNullOrWhiteSpace(weaponLabel.text))
                SetWeaponName(defaultWeapon);
            if (objectiveLabel != null && string.IsNullOrWhiteSpace(objectiveLabel.text))
                SetObjective(defaultObjective);
        }

        public void SetHpNormalized(float value)
        {
            if (hpFill == null)
                return;
            hpFill.fillAmount = Mathf.Clamp01(value);
        }

        public void SetWeaponName(string weaponName)
        {
            if (weaponLabel != null)
                weaponLabel.text = string.IsNullOrEmpty(weaponName) ? "—" : weaponName;
        }

        public void SetObjective(string text)
        {
            if (objectiveLabel != null)
                objectiveLabel.text = text ?? string.Empty;
        }
    }
}
