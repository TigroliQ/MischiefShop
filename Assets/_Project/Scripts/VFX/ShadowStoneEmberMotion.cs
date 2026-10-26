using UnityEngine;
using UnityEngine.VFX;

// Runs after PlayerInteractor (execution order 100).
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(VisualEffect))]
public sealed class ShadowStoneEmberMotion : MonoBehaviour
{
    [Tooltip("Local radius. The current built-in Sphere has a radius of 0.5.")]
    [SerializeField, Min(0.001f)] private float surfaceRadius = 0.51f;

    [Tooltip("Speed of the movement along the stone surface.")]
    [SerializeField, Min(0f)] private float movementSpeed = 1.5f;

    [Tooltip("Different values give multiple embers different starting positions.")]
    [SerializeField] private float phaseOffset = 0f;

    [Tooltip("Outward speed in world-space meters per second.")]
    [SerializeField, Min(0f)] private float sparkSpeed = 0.65f;

    private static readonly int EmberVelocityId =
        Shader.PropertyToID("EmberVelocity");

    private VisualEffect sparksEffect;
    private int emberPositionId;
    private bool hasEmberVelocity;
    private float motionTime;

    private void Awake()
    {
        sparksEffect = GetComponent<VisualEffect>();

        if (sparksEffect.visualEffectAsset == null)
        {
            Debug.LogError(
                "ShadowStoneEmberMotion: assign VFX_ShadowStoneSparks " +
                "to the Visual Effect component on this GameObject.",
                this
            );
            enabled = false;
            return;
        }

        // Position is a compound property: its Vector3 member is 'position'.
        emberPositionId = Shader.PropertyToID("EmberPosition_position");

        if (!sparksEffect.HasVector3(emberPositionId))
        {
            emberPositionId = Shader.PropertyToID("EmberPosition");
        }

        if (!sparksEffect.HasVector3(emberPositionId))
        {
            Debug.LogError(
                "ShadowStoneEmberMotion: the VFX Graph needs an exposed " +
                "Position property named EmberPosition, with Space = Local.",
                this
            );
            enabled = false;
            return;
        }

        hasEmberVelocity = sparksEffect.HasVector3(EmberVelocityId);

        if (!hasEmberVelocity)
        {
            Debug.LogWarning(
                "ShadowStoneEmberMotion: expose a Vector3 property named " +
                "EmberVelocity to enable outward sparks. Ember movement " +
                "will continue working without it.",
                this
            );
        }

        WriteEmberPosition();
    }

    private void LateUpdate()
    {
        if (!sparksEffect.enabled || sparksEffect.pause)
            return;

        motionTime += Time.deltaTime * movementSpeed;
        WriteEmberPosition();
    }

    private void WriteEmberPosition()
    {
        float t = motionTime + phaseOffset;

        // A smooth changing path, rather than one repeating flat circle.
        float polarAngle = t + 0.35f * Mathf.Sin(t * 1.91f);
        float azimuth = t * 1.37f + 0.4f * Mathf.Sin(t * 0.83f);
        float sinPolar = Mathf.Sin(polarAngle);

        // Unit direction: the point stays on the local spherical surface.
        Vector3 direction = new Vector3(
            sinPolar * Mathf.Cos(azimuth),
            Mathf.Cos(polarAngle),
            sinPolar * Mathf.Sin(azimuth)
        );

        // Only changes the emitter input. Does not start/stop any effect,
        // move the stone, or reposition particles already flying away.
        sparksEffect.SetVector3(emberPositionId, direction * surfaceRadius);

        if (hasEmberVelocity)
        {
            // Normals need the inverse-transpose matrix, so this remains
            // correct when the Sphere is flattened or scaled unevenly.
            Vector3 worldNormal = transform.worldToLocalMatrix.transpose
                .MultiplyVector(direction).normalized;

            // EmberVelocity is a plain Vector3 containing WORLD velocity.
            // Connect it to an Add Velocity block with its input set to World.
            sparksEffect.SetVector3(
                EmberVelocityId,
                worldNormal * sparkSpeed
            );
        }
    }
}