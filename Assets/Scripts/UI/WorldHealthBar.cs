using UnityEngine;
using UnityEngine.UI;

public class WorldHealthBar : MonoBehaviour
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private RectTransform fillRect;
    [SerializeField] private float maxHealth = 100f;

    private void Awake()
    {
        if (playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.CurrentHealth.OnValueChanged += HandleHealthChanged;
            UpdateBar(playerHealth.CurrentHealth.Value);
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.CurrentHealth.OnValueChanged -= HandleHealthChanged;
        }
    }

    private void HandleHealthChanged(float previousValue, float newValue)
    {
        UpdateBar(newValue);
    }

    private void UpdateBar(float currentHealth)
    {
        if (fillRect == null || maxHealth <= 0f)
            return;

        float ratio = Mathf.Clamp01(currentHealth / maxHealth);
        Vector3 scale = fillRect.localScale;
        scale.x = ratio;
        fillRect.localScale = scale;
    }
}