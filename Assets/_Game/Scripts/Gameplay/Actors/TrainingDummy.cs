using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// Flash on hit; optional auto-reset for tutorial.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [SerializeField] float resetDelay = 2.5f;
        [SerializeField] Renderer bodyRenderer;
        [SerializeField] Color hitFlash = new Color(1f, 0.45f, 0.25f);

        Health _health;
        Color _baseColor;
        float _flashUntil;
        float _resetAt = -1f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            _health = GetComponent<Health>();
            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<Renderer>();
            if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
            {
                if (bodyRenderer.sharedMaterial.HasProperty(BaseColorId))
                    _baseColor = bodyRenderer.sharedMaterial.GetColor(BaseColorId);
                else if (bodyRenderer.sharedMaterial.HasProperty("_Color"))
                    _baseColor = bodyRenderer.sharedMaterial.GetColor("_Color");
                else
                    _baseColor = Color.white;
            }
        }

        void OnEnable()
        {
            _health.OnDamaged += HandleDamaged;
            _health.OnDied += HandleDied;
        }

        void OnDisable()
        {
            _health.OnDamaged -= HandleDamaged;
            _health.OnDied -= HandleDied;
        }

        void Update()
        {
            if (bodyRenderer != null && Time.time < _flashUntil)
                SetColor(hitFlash);
            else if (bodyRenderer != null)
                SetColor(_baseColor);

            if (_resetAt > 0f && Time.time >= _resetAt)
            {
                _resetAt = -1f;
                _health.ResetFull();
                if (!gameObject.activeSelf)
                    gameObject.SetActive(true);
                SetColor(_baseColor);
            }
        }

        void HandleDamaged(float amount, float remaining)
        {
            _flashUntil = Time.time + 0.12f;
        }

        void HandleDied()
        {
            _resetAt = Time.time + resetDelay;
        }

        void SetColor(Color c)
        {
            if (bodyRenderer == null)
                return;
            var mat = bodyRenderer.material;
            if (mat.HasProperty(BaseColorId))
                mat.SetColor(BaseColorId, c);
            else if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", c);
        }
    }
}
