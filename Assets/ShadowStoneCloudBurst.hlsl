// VFX Graph Custom HLSL block for the cloud's local Particle Quad Output.
// Initialize samples the filled sphere of resting positions around local zero.
/// expandSeconds: Time until the last puff has reached its resting position, in seconds.
/// driftDistance: Maximum displacement of a settled puff, in local units.
void ShadowStoneCloudBurst(inout VFXAttributes attributes, in float expandSeconds, in float driftDistance)
{
    float3 spherePoint = attributes.position;
    float initialSize = attributes.size;
    float age = max(attributes.age, 0.0);

    // Neighboring directions share lobes so the silhouette varies across the cloud.
    float3 direction = spherePoint * rsqrt(max(dot(spherePoint, spherePoint), 1.0e-8));
    float lobe = sin(dot(direction, float3(2.8, -1.5, 1.9)) + 0.6)
               * sin(dot(direction, float3(1.2, 2.4, -2.2)) - 0.8);
    float3 restingPosition = spherePoint * (1.0 + 0.075 * lobe);

    // The front decelerates. Neighboring puffs reach the edge at slightly different times.
    float duration = max(expandSeconds, 0.001);
    float timing = 0.5 + 0.5 * sin(dot(spherePoint, float3(2.2, -1.6, 2.5)) + 0.55);
    float progress = saturate(age / (duration * lerp(0.80, 1.0, timing)));
    float expansion = progress * (2.0 - progress);

    // Bounded motion around each resting position keeps the overall volume in place.
    float settledAge = max(age - duration, 0.0);
    float3 phase = float3(0.93 * restingPosition.y + 1.32 * restingPosition.z,
                          1.11 * restingPosition.z - 1.44 * restingPosition.x + 2.1,
                          1.19 * restingPosition.x - 0.96 * restingPosition.y + 4.1);
    float3 wave = sin(phase + settledAge * float3(0.88, -0.74, 0.96));
    float drift = max(driftDistance, 0.0) * smoothstep(0.0, 0.65, settledAge);
    float3 offset = wave * (drift * 0.57735027); // 1/sqrt(3) bounds the 3D offset.

    attributes.position = lerp(0.08, 1.0, expansion) * restingPosition + offset;
    attributes.size = initialSize * lerp(0.22, 1.0, expansion);
}
