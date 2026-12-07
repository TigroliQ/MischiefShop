// Local simulation, unlit Mesh output. Place this block after Orient: Face Camera Position.
// WispCard stores (width, height relative to the anchor, tip bend weight).
void BendSurfaceWisp(inout VFXAttributes attributes, in float3 linearLag, in float3 angularLag, in float4x4 effectToWorld, in float4x4 worldToEffect)
{
    float3 root = attributes.position;
    float3x3 toWorld = (float3x3)effectToWorld;
    float3x3 toLocal = (float3x3)worldToEffect;

    // The source sphere is centered at the effect origin. Use its physical normal
    // for the motion and physical size, including non-uniform object scaling.
    float3 normalWS = mul(root, toLocal);
    float normalSquared = dot(normalWS, normalWS);
    normalWS = normalSquared > 1e-10 ? normalWS * rsqrt(max(normalSquared, 1e-10)) : float3(0, 1, 0);

    // Use the rendering view in world space. In perspective each root has its
    // own ray. In orthographic projection all rays are parallel.
    float3 forwardWS = -UNITY_MATRIX_V[2].xyz;
    float3 viewWS = forwardWS;
    if (UNITY_MATRIX_P[3][3] == 0.0)
    {
        float3 cameraToRootWS = mul(toWorld, root - GetViewVFXPosition());
        float raySquared = dot(cameraToRootWS, cameraToRootWS);
        if (raySquared > 1e-12)
            viewWS = cameraToRootWS * rsqrt(raySquared);
    }

    float3 cameraRightWS = cross(UNITY_MATRIX_V[1].xyz, viewWS);
    if (dot(cameraRightWS, cameraRightWS) < 1e-8)
    {
        float3 viewRightWS = UNITY_MATRIX_V[0].xyz;
        cameraRightWS = viewRightWS - viewWS * dot(viewRightWS, viewWS);
    }
    cameraRightWS = normalize(cameraRightWS);
    float3 cameraUpWS = cross(viewWS, cameraRightWS);

    // A root pointing directly at the lens has no projected outward direction.
    // Give each root a fixed reference roll in the billboard plane. Steer it
    // toward the surface normal using a half-angle, continuous even at both poles.
    float2 reference = root.xy;
    float referenceSquared = dot(reference, reference);
    reference = referenceSquared > 1e-10 ? reference * rsqrt(max(referenceSquared, 1e-10)) : float2(0, 1);
    float3 referenceUpWS = cameraRightWS * reference.x + cameraUpWS * reference.y;
    float3 referenceRightWS = cross(referenceUpWS, viewWS);
    float halfSide = dot(normalWS, referenceRightWS);
    float halfUp = 1.16 + dot(normalWS, referenceUpWS);
    float invHalfSquared = rcp(halfUp * halfUp + halfSide * halfSide);
    float rollCos = (halfUp * halfUp - halfSide * halfSide) * invHalfSquared;
    float rollSin = 2.0 * halfUp * halfSide * invHalfSquared;
    float3 drawUpWS = referenceUpWS * rollCos + referenceRightWS * rollSin;
    float3 drawRightWS = cross(drawUpWS, viewWS);

    // The world height and width of a given wisp stay constant as the camera orbits.
    float worldUnitsPerLocalUnit = rcp(max(length(mul(toLocal, normalWS)), 1e-6));
    float particleSize = abs(attributes.size);
    float heightWS = particleSize * abs(attributes.scaleY) * worldUnitsPerLocalUnit;

    // Keep nearby roots coherent and give different regions different strength.
    // Root is in stone space, so this variation stays put when the camera moves.
    float response = 0.5 + 0.5 * sin(dot(root, float3(19.0, 31.0, 23.0)));
    float3 pointLagWS = linearLag + 0.60 * cross(angularLag, mul(toWorld, root));
    float3 tipWS = pointLagWS - normalWS * dot(pointLagWS, normalWS);
    tipWS *= lerp(0.76, 1.04, response);
    float maxTip = lerp(0.24, 0.40, response) * heightWS;
    float maxTipSquared = maxTip * maxTip;
    float shortening = 0.25 * min(dot(tipWS, tipWS), maxTipSquared) / max(heightWS, 1e-6);
    float3 curveWS = tipWS - viewWS * dot(tipWS, viewWS) - drawUpWS * shortening;
    curveWS *= maxTip * rsqrt(max(dot(curveWS, curveWS) + maxTipSquared, 1e-12));

    // The new tip weight reaches a slope of four. This limit keeps the top
    // row facing forward even at maximum bend back toward the root.
    float alongUp = dot(curveWS, drawUpWS);
    curveWS += drawUpWS * max(0.0, -0.18 * heightWS - alongUp);
    // The native mesh path needs an invertible basis even when the ribbon is flat.
    curveWS += viewWS * (heightWS * 0.0003);

    attributes.axisX = mul(toLocal, drawRightWS) * worldUnitsPerLocalUnit;
    attributes.axisY = mul(toLocal, drawUpWS) * worldUnitsPerLocalUnit;
    attributes.axisZ = mul(toLocal, curveWS) / max(particleSize, 1e-6);
    attributes.size = particleSize;
    attributes.scaleY = abs(attributes.scaleY);
    attributes.scaleZ = 1.0;
    attributes.angleX = 0.0;
    attributes.angleY = 0.0;
    attributes.angleZ = 0.0;
    attributes.pivotX = 0.0;
    attributes.pivotY = 0.0;
    attributes.pivotZ = 0.0;
}
