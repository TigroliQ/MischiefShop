// Local Quad output only. The stone mesh and VFX share a centered local origin.
/// sizeMultiplier: Diameter multiplier for each soft patch of surface smoke.
/// opacityMultiplier: Fraction of the alpha from Set Alpha Over Life.
/// liftFraction: Outward offset as a fraction of the local surface radius.
void SurfaceHaze(inout VFXAttributes attributes, in float sizeMultiplier, in float opacityMultiplier, in float liftFraction)
{
    // Expand the sampled ellipsoid slightly. At the exact opaque surface a
    // soft particle would fade out where the camera ray meets the stone.
    attributes.position *= 1.0 + max(0.0, liftFraction);
    attributes.size *= max(0.0, sizeMultiplier);
    attributes.alpha *= saturate(opacityMultiplier);
}
