using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(CircleCollider2D))]
public class SpectralBrazier : MonoBehaviour
{
    [Header("Flame")]
    [SerializeField] private GameObject spectralFlame;
    [SerializeField, Min(0.01f)] private float ignitionDuration = 0.8f;

    private CircleCollider2D activationTrigger;
    private Light2D flameLight;
    private SpectralLightFlicker flicker;

    private bool isLit;
    private float targetIntensity;

    public bool IsLit => isLit;

    private void Awake()
    {
        activationTrigger = GetComponent<CircleCollider2D>();
        activationTrigger.isTrigger = true;

        if (!spectralFlame)
        {
            Debug.LogError("Spectral flame is missing.", this);
            enabled = false;
            return;
        }

        flameLight = spectralFlame.GetComponentInChildren<Light2D>(true);
        flicker = spectralFlame.GetComponentInChildren
            <SpectralLightFlicker>(true);

        spectralFlame.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!enabled || isLit)
            return;

        if (!other.GetComponentInParent<PlayerController>())
            return;

        Ignite();
    }

    private void Ignite()
    {
        isLit = true;
        activationTrigger.enabled = false;

        spectralFlame.SetActive(true);

        if (!flameLight)
            return;

        if (flicker)
            flicker.enabled = false;

        targetIntensity = flameLight.intensity;
        flameLight.intensity = 0f;

        StartCoroutine(FadeInLight());
    }

    private IEnumerator FadeInLight()
    {
        float elapsed = 0f;

        while (elapsed < ignitionDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / ignitionDuration);

            flameLight.intensity = Mathf.SmoothStep(
                0f, targetIntensity, progress);

            yield return null;
        }

        FinishIgnition();
    }

    private void FinishIgnition()
    {
        if (flameLight)
            flameLight.intensity = targetIntensity;

        if (flicker)
            flicker.enabled = true;
    }

    private void OnDisable()
    {
        if (isLit)
        {
            StopAllCoroutines();
            FinishIgnition();
        }
    }
}