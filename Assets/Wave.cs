using UnityEngine;

public class Wave : MonoBehaviour
{
    [SerializeField] private float dx = 10f;
    [SerializeField] private float amplitude = 5f;

    // Method to set amplitude when spawned
    public void SetAmplitude(float newAmplitude)
    {
        amplitude = newAmplitude;
    }

    // Method to set wavelength (dx) when spawned
    public void SetWavelength(float newDx)
    {
        dx = newDx;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        Move();
    }

    private void Move() {
        transform.Translate(Vector3.right * dx * Time.deltaTime, Space.Self);
        float yOffset = Mathf.Sin(Time.time * dx) * amplitude * Time.deltaTime;
        transform.Translate(Vector3.up * yOffset, Space.Self);
    }
}
