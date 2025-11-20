using UnityEngine;
using TMPro;

public class DamagePopup : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float lifetime = 1f;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float fadeStartTime = 0.5f; // When to start fading (as percentage of lifetime)

    [Header("Movement")]
    [SerializeField] private Vector2 moveDirection = new Vector2(0f, 1f); // Default: move upward
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Scale Animation")]
    [SerializeField] private bool useScaleAnimation = true;
    [SerializeField] private AnimationCurve scaleCurve = AnimationCurve.EaseInOut(0, 0.5f, 1, 1f);

    private TextMeshProUGUI textMesh;
    private float spawnTime;
    private Color initialColor;
    private Vector3 startPosition;

    void Awake()
    {
        textMesh = GetComponent<TextMeshProUGUI>();
        if (textMesh == null)
        {
            Debug.LogError("DamagePopup requires a TextMeshProUGUI component!");
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        spawnTime = Time.time;
        initialColor = textMesh.color;
        startPosition = transform.position;

        // Start with initial scale if scale animation is enabled
        if (useScaleAnimation)
        {
            transform.localScale = Vector3.one * scaleCurve.Evaluate(0f);
        }
    }

    void Update()
    {
        float elapsed = Time.time - spawnTime;
        float normalizedTime = Mathf.Clamp01(elapsed / lifetime);

        // Movement with curve
        float movementProgress = movementCurve.Evaluate(normalizedTime);
        transform.position = startPosition + (Vector3)moveDirection * moveSpeed * movementProgress;

        // Scale animation
        if (useScaleAnimation)
        {
            float scaleValue = scaleCurve.Evaluate(normalizedTime);
            transform.localScale = Vector3.one * scaleValue;
        }

        // Fade out
        if (normalizedTime >= fadeStartTime)
        {
            float fadeProgress = (normalizedTime - fadeStartTime) / (1f - fadeStartTime);
            Color color = initialColor;
            color.a = Mathf.Lerp(initialColor.a, 0f, fadeProgress);
            textMesh.color = color;
        }

        // Destroy when lifetime is complete
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Set the damage text to display
    /// </summary>
    public void SetDamage(float damage)
    {
        if (textMesh != null)
        {
            textMesh.text = Mathf.RoundToInt(damage).ToString();
        }
    }

    /// <summary>
    /// Set the damage text with custom formatting
    /// </summary>
    public void SetText(string text)
    {
        if (textMesh != null)
        {
            textMesh.text = text;
        }
    }

    /// <summary>
    /// Set the color of the damage text
    /// </summary>
    public void SetColor(Color color)
    {
        if (textMesh != null)
        {
            textMesh.color = color;
            initialColor = color;
        }
    }

    /// <summary>
    /// Static helper method to spawn a damage popup on a parent canvas
    /// </summary>
    public static DamagePopup Create(GameObject prefab, Transform parentCanvas, Vector3 localPosition, float damage)
    {
        if (prefab == null)
        {
            Debug.LogError("DamagePopup prefab is null!");
            return null;
        }

        if (parentCanvas == null)
        {
            Debug.LogError("Parent canvas is null!");
            return null;
        }

        GameObject popupObj = Instantiate(prefab, parentCanvas);
        popupObj.transform.localPosition = localPosition;
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();

        if (popup != null)
        {
            popup.SetDamage(damage);
        }

        return popup;
    }

    /// <summary>
    /// Static helper method to spawn a damage popup on a parent canvas with custom text
    /// </summary>
    public static DamagePopup Create(GameObject prefab, Transform parentCanvas, Vector3 localPosition, string text)
    {
        if (prefab == null)
        {
            Debug.LogError("DamagePopup prefab is null!");
            return null;
        }

        if (parentCanvas == null)
        {
            Debug.LogError("Parent canvas is null!");
            return null;
        }

        GameObject popupObj = Instantiate(prefab, parentCanvas);
        popupObj.transform.localPosition = localPosition;
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();

        if (popup != null)
        {
            popup.SetText(text);
        }

        return popup;
    }

    /// <summary>
    /// Static helper method to spawn a damage popup (world space fallback)
    /// </summary>
    public static DamagePopup Create(GameObject prefab, Vector3 position, float damage)
    {
        if (prefab == null)
        {
            Debug.LogError("DamagePopup prefab is null!");
            return null;
        }

        GameObject popupObj = Instantiate(prefab, position, Quaternion.identity);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();

        if (popup != null)
        {
            popup.SetDamage(damage);
        }

        return popup;
    }

    /// <summary>
    /// Static helper method to spawn a damage popup with custom text (world space fallback)
    /// </summary>
    public static DamagePopup Create(GameObject prefab, Vector3 position, string text)
    {
        if (prefab == null)
        {
            Debug.LogError("DamagePopup prefab is null!");
            return null;
        }

        GameObject popupObj = Instantiate(prefab, position, Quaternion.identity);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();

        if (popup != null)
        {
            popup.SetText(text);
        }

        return popup;
    }
}
