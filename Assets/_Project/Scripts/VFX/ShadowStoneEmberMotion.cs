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

    [Tooltip("Angular movement speed along the local sphere, in radians per second.")]
    [SerializeField, Min(0f)] private float movementSpeed = 1.5f;

    [Tooltip("Different values give embers different starting positions and turn sequences. Set before Play.")]
    [SerializeField] private float phaseOffset = 0f;

    [Tooltip("Legacy outward velocity magnitude. The current hemisphere graph uses only its direction; spark speed is set in the graph.")]
    [SerializeField, Min(0f)] private float sparkSpeed = 0.65f;

    [Header("Surface path")]
    [Tooltip("Average time spent on each straight surface segment, in seconds. Each segment varies slightly.")]
    [SerializeField, Min(0.03f)] private float turnInterval = 0.22f;

    [Tooltip("Maximum heading change in degrees. Individual turns use 70-100% of this angle, left or right.")]
    [SerializeField, Range(0f, 80f)] private float turnAngle = 50f;

    [Tooltip("Time used to round off each corner, in seconds. Larger values make broader, softer bends.")]
    [SerializeField, Min(0.01f)] private float turnDuration = 0.06f;

    private static readonly int EmberVelocityId =
        Shader.PropertyToID("EmberVelocity");

    private VisualEffect sparksEffect;
    private int emberPositionId;
    private bool hasEmberVelocity;
    private Vector3 surfaceDirection;
    private Vector3 travelDirection;
    private System.Random motionRandom;
    private float straightTimeRemaining;
    private bool isTurning;
    private float activeTurnAngle;
    private float activeTurnDuration;
    private float turnTime;

    private const float MaxStep = 1f / 120f;
    private const float TimeEpsilon = 0.000001f;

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

        InitializePath();
        WriteEmberPosition();
    }

    private void LateUpdate()
    {
        if (!sparksEffect.enabled || sparksEffect.pause)
            return;

        if (movementSpeed > 0f)
        {
            // Limit long hitch frames so a strip cannot cut far through the
            // stone while the renderer has no intermediate trail samples.
            AdvancePath(Mathf.Min(Time.deltaTime, 0.1f));
        }

        // Write even at zero movement speed: the world normal still needs to
        // follow the stone when the player rotates or scales it.
        WriteEmberPosition();
    }

    private void InitializePath()
    {
        // Preserve the previous script's starting positions for each phase.
        float t = phaseOffset;

        float polarAngle = t + 0.35f * Mathf.Sin(t * 1.91f);
        float azimuth = t * 1.37f + 0.4f * Mathf.Sin(t * 0.83f);
        float sinPolar = Mathf.Sin(polarAngle);

        surfaceDirection = new Vector3(
            sinPolar * Mathf.Cos(azimuth),
            Mathf.Cos(polarAngle),
            sinPolar * Mathf.Sin(azimuth)
        ).normalized;

        // A separate generator avoids changing Unity's global random state.
        int seed = unchecked(phaseOffset.GetHashCode() * 486187739 + 17);
        motionRandom = new System.Random(seed);

        Vector3 referenceAxis = Mathf.Abs(surfaceDirection.y) < 0.9f
            ? Vector3.up
            : Vector3.right;
        travelDirection = Vector3.Cross(referenceAxis, surfaceDirection).normalized;
        travelDirection = Quaternion.AngleAxis(phaseOffset * 137.5f, surfaceDirection)
            * travelDirection;

        isTurning = false;
        turnTime = 0f;
        straightTimeRemaining = NextStraightDuration();
    }

    private float NextStraightDuration()
    {
        return Mathf.Max(0.03f, turnInterval)
            * Mathf.Lerp(0.75f, 1.25f, (float)motionRandom.NextDouble());
    }

    private void BeginTurn()
    {
        float magnitude = Mathf.Clamp(turnAngle, 0f, 80f)
            * Mathf.Lerp(0.7f, 1f, (float)motionRandom.NextDouble());
        activeTurnAngle = motionRandom.Next(2) == 0 ? -magnitude : magnitude;
        activeTurnDuration = Mathf.Max(0.01f, turnDuration);
        turnTime = 0f;
        isTurning = true;
    }

    private void AdvancePath(float deltaTime)
    {
        float remaining = Mathf.Max(0f, deltaTime);

        // Split at both simulation steps and corner boundaries. This keeps
        // the result close across frame rates and avoids abrupt heading jumps.
        while (remaining > TimeEpsilon)
        {
            if (isTurning)
            {
                float available = activeTurnDuration - turnTime;
                if (available <= TimeEpsilon)
                {
                    isTurning = false;
                    straightTimeRemaining = NextStraightDuration();
                    continue;
                }

                float step = Mathf.Min(remaining, Mathf.Min(MaxStep, available));
                float before = Mathf.Clamp01(turnTime / activeTurnDuration);
                float after = Mathf.Clamp01((turnTime + step) / activeTurnDuration);
                float headingChange = activeTurnAngle
                    * (SmoothCorner(after) - SmoothCorner(before));

                MoveOnSurface(step, headingChange);
                turnTime += step;
                remaining -= step;
            }
            else
            {
                if (straightTimeRemaining <= TimeEpsilon)
                {
                    BeginTurn();
                    continue;
                }

                float step = Mathf.Min(remaining, Mathf.Min(MaxStep, straightTimeRemaining));
                MoveOnSurface(step, 0f);
                straightTimeRemaining -= step;
                remaining -= step;
            }
        }
    }

    private static float SmoothCorner(float t)
    {
        // Zero turning rate at both ends of a corner.
        return t * t * (3f - 2f * t);
    }

    private void MoveOnSurface(float deltaTime, float headingChange)
    {
        // Apply half of the heading change on either side of the movement.
        float halfTurn = headingChange * 0.5f;
        travelDirection = Quaternion.AngleAxis(halfTurn, surfaceDirection)
            * travelDirection;

        // Great-circle travel keeps both the position and heading on the
        // sphere, instead of cutting through it with linear interpolation.
        Vector3 axis = Vector3.Cross(surfaceDirection, travelDirection).normalized;
        Quaternion movement = Quaternion.AngleAxis(
            movementSpeed * deltaTime * Mathf.Rad2Deg, axis);
        surfaceDirection = (movement * surfaceDirection).normalized;
        travelDirection = movement * travelDirection;
        travelDirection = Quaternion.AngleAxis(halfTurn, surfaceDirection)
            * travelDirection;
        travelDirection = Vector3.ProjectOnPlane(travelDirection, surfaceDirection).normalized;
    }

    private void WriteEmberPosition()
    {
        // Only changes the emitter input. Does not start/stop any effect,
        // move the stone, or reposition particles already flying away.
        sparksEffect.SetVector3(emberPositionId, surfaceDirection * surfaceRadius);

        if (hasEmberVelocity)
        {
            // Normals need the inverse-transpose matrix, so this remains
            // correct when the Sphere is flattened or scaled unevenly.
            Vector3 worldNormal = transform.worldToLocalMatrix.transpose
                .MultiplyVector(surfaceDirection).normalized;

            // Keep the existing graph contract: WORLD outward velocity.
            // The hemisphere graph uses this vector to identify the outward
            // side with Dot Product, so its length does not set spark speed.
            sparksEffect.SetVector3(
                EmberVelocityId,
                worldNormal * sparkSpeed
            );
        }
    }
}