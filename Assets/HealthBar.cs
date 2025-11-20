using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private Slider healthSlider;

    [Header("Colors")]
    [SerializeField] private Gradient healthGradient;
    [SerializeField] private bool useGradient = true;
    [SerializeField] private Color healthColor = Color.green;

    [Header("Animation")]
    [SerializeField] private float smoothSpeed = 10f;
    [SerializeField] private bool animateDecrease = true;

    private float currentValue;
    private float targetValue;
    private Image fillImage;

    void Start()
    {
        // Auto-find slider if not assigned
        if (healthSlider == null)
        {
            healthSlider = GetComponent<Slider>();
        }

        if (healthSlider != null)
        {
            currentValue = 1f;
            targetValue = 1f;
            healthSlider.value = 1f;

            // Get the fill image from the slider
            fillImage = healthSlider.fillRect?.GetComponent<Image>();
            UpdateColor(1f);
        }
    }

    void Update()
    {
        if (healthSlider == null) return;

        // Smoothly lerp slider value
        if (animateDecrease && Mathf.Abs(currentValue - targetValue) > 0.001f)
        {
            currentValue = Mathf.Lerp(currentValue, targetValue, Time.deltaTime * smoothSpeed);
            healthSlider.value = currentValue;
            UpdateColor(currentValue);
        }
    }

    public void SetHealth(float healthPercentage)
    {
        healthPercentage = Mathf.Clamp01(healthPercentage);
        targetValue = healthPercentage;

        if (!animateDecrease && healthSlider != null)
        {
            currentValue = targetValue;
            healthSlider.value = currentValue;
            UpdateColor(currentValue);
        }
    }

    private void UpdateColor(float value)
    {
        if (fillImage == null) return;

        if (useGradient && healthGradient != null)
        {
            fillImage.color = healthGradient.Evaluate(value);
        }
        else
        {
            fillImage.color = healthColor;
        }
    }

    public void Show()
    {
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
