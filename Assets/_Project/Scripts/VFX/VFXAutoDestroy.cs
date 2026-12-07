using UnityEngine;
using UnityEngine.Rendering;

public class VFXAutoDestroy : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float lifetime = 12f;

    [SerializeField]
    [Tooltip("The Volume on this cloud's DarknessVolume child.")]
    private Volume darknessVolume;

    [SerializeField, Min(0f)]
    [Tooltip("Seconds spent fading the screen effect before this object is destroyed.")]
    private float fadeOutDuration = 3f;

    private float startTime;
    private float scheduledLifetime;
    private float activeFadeDuration;
    private float initialVolumeWeight;

    private void Start()
    {
        scheduledLifetime = Mathf.Max(0f, lifetime);
        activeFadeDuration = Mathf.Clamp(fadeOutDuration, 0f, scheduledLifetime);
        startTime = Time.time;

        if (darknessVolume != null)
        {
            initialVolumeWeight = darknessVolume.weight;
        }

        // Keep the original delayed destruction, including for effects without a Volume.
        Destroy(gameObject, scheduledLifetime);
    }

    private void Update()
    {
        if (darknessVolume == null || activeFadeDuration <= 0f)
        {
            return;
        }

        float remainingTime = scheduledLifetime - (Time.time - startTime);
        float remainingFraction = Mathf.Clamp01(remainingTime / activeFadeDuration);

        // Fade this cloud's contribution; the shared Volume Profile stays unchanged.
        darknessVolume.weight =
            initialVolumeWeight * Mathf.SmoothStep(0f, 1f, remainingFraction);
    }
}