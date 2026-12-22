using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Light2D))]
public class SpectralLightFlicker : MonoBehaviour
{
    [SerializeField] private float speed = 2f;
    [SerializeField] private float amplitude = 0.2f;

    private Light2D flameLight;
    private float baseIntensity;
    private float seed;

    private void Awake()
    {
        flameLight = GetComponent<Light2D>();
        baseIntensity = flameLight.intensity;
        seed = Random.Range(0f, 1000f);
    }

    private void Update()
    {
        float noise = Mathf.PerlinNoise(Time.time * speed, seed);
        float variation = (noise * 2f - 1f) * amplitude;

        flameLight.intensity = Mathf.Max(0f, baseIntensity + variation);
    }

    private void OnDisable()
    {
        if (flameLight != null)
            flameLight.intensity = baseIntensity;
    }
}