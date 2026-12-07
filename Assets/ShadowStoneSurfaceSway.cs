using UnityEngine;
using UnityEngine.VFX;

[DisallowMultipleComponent]
[RequireComponent(typeof(VisualEffect))]
[DefaultExecutionOrder(10000)]
public sealed class ShadowStoneSurfaceSway : MonoBehaviour
{
    [Tooltip("Seconds of motion represented by the tip offset. Higher values make small gestures more visible.")]
    [SerializeField, Min(0f)] private float sensitivity = 0.055f;

    [Tooltip("Response time in seconds when motion starts or reverses.")]
    [SerializeField, Min(0.001f)] private float attack = 0.01f;

    [Tooltip("Seconds for the remaining tip deflection to fall to 10 percent after the stone stops.")]
    [SerializeField, Min(0.001f)] private float release = 0.12f;

    private static readonly int CardId = Shader.PropertyToID("WispCard");
    private static readonly int LinearId = Shader.PropertyToID("WispLinearLag");
    private static readonly int AngularId = Shader.PropertyToID("WispAngularLag");

    private VisualEffect effect;
    private Mesh card;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private Vector3 linearLag;
    private Vector3 angularLag;
    private bool warned;

    private void OnEnable()
    {
        effect = GetComponent<VisualEffect>();
        if (card == null)
            card = BuildCard();

        lastPosition = transform.position;
        lastRotation = transform.rotation;
        linearLag = Vector3.zero;
        angularLag = Vector3.zero;
        warned = false;
        WriteToGraph();
    }

    private void LateUpdate()
    {
        // Read the final pose of the effect, including movement inherited from the hand.
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            Vector3 linearTarget = (lastPosition - position) * (sensitivity / dt);
            Quaternion rotationStep = rotation * Quaternion.Inverse(lastRotation);
            rotationStep.ToAngleAxis(out float angleDegrees, out Vector3 axis);
            float signedDegrees = Mathf.DeltaAngle(0f, angleDegrees);
            Vector3 angularTarget = Vector3.zero;
            if (Mathf.Abs(signedDegrees) > 0.00001f)
                angularTarget = axis.normalized * (-signedDegrees * Mathf.Deg2Rad * sensitivity / dt);

            // A pickup snap may be much larger than a hand gesture. Bound the input
            // before filtering so even a snap has a short release.
            linearTarget = Vector3.ClampMagnitude(linearTarget, 0.10f);
            angularTarget = Vector3.ClampMagnitude(angularTarget, 0.85f);
            linearLag = Follow(linearLag, linearTarget, dt);
            angularLag = Follow(angularLag, angularTarget, dt);
        }
        lastPosition = position;
        lastRotation = rotation;
        WriteToGraph();
    }

    private Vector3 Follow(Vector3 current, Vector3 target, float dt)
    {
        // Read a new or reversing gesture in the first frame. An exponential
        // release returns smoke to rest without pushing it past the resting line.
        bool pickingUpMotion = Vector3.Dot(current, target) < target.sqrMagnitude;
        const float logTen = 2.3025851f;
        float timeConstant = pickingUpMotion ? attack : release / logTen;
        float blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, timeConstant));
        return Vector3.LerpUnclamped(current, target, blend);
    }

    private void WriteToGraph()
    {
        if (effect.visualEffectAsset == null)
            return;

        if (!effect.HasMesh(CardId) || !effect.HasVector3(LinearId) || !effect.HasVector3(AngularId))
        {
            if (!warned)
                Debug.LogWarning("Connect and expose WispCard (Mesh), WispLinearLag (Vector3) and WispAngularLag (Vector3) in the surface smoke graph.", this);
            warned = true;
            return;
        }

        warned = false;
        if (effect.GetMesh(CardId) != card)
            effect.SetMesh(CardId, card);
        effect.SetVector3(LinearId, linearLag);
        effect.SetVector3(AngularId, angularLag);
    }

    private void OnDisable()
    {
        if (effect == null || effect.visualEffectAsset == null)
            return;
        if (effect.HasVector3(LinearId))
            effect.SetVector3(LinearId, Vector3.zero);
        if (effect.HasVector3(AngularId))
            effect.SetVector3(AngularId, Vector3.zero);
    }

    private void OnDestroy()
    {
        if (effect != null && effect.visualEffectAsset != null && effect.HasMesh(CardId)
            && effect.GetMesh(CardId) == card)
            effect.ResetOverride(CardId);
        if (card != null)
            Destroy(card);
    }

    private static Mesh BuildCard()
    {
        const int segments = 16;
        const float anchorHeight = 0.25f;
        const float fixedHeight = 0.5f;
        var positions = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[positions.Length];
        var indices = new int[segments * 6];

        for (int row = 0; row <= segments; row++)
        {
            float height = row / (float)segments;
            // The denser part of the texture overlaps the stone. Only the outer
            // half of the card has a nonzero wind weight, stored in mesh Z.
            float freeHeight = Mathf.Clamp01((height - fixedHeight) / (1f - fixedHeight));
            float bendWeight = freeHeight * freeHeight;
            float halfWidth = 0.5f * (1f - 0.20f * bendWeight);
            int left = row * 2;
            positions[left] = new Vector3(-halfWidth, height - anchorHeight, bendWeight);
            positions[left + 1] = new Vector3(halfWidth, height - anchorHeight, bendWeight);
            uv[left] = new Vector2(0f, height);
            uv[left + 1] = new Vector2(1f, height);
            if (row == segments)
                break;

            int index = row * 6;
            indices[index] = left;
            indices[index + 1] = left + 2;
            indices[index + 2] = left + 1;
            indices[index + 3] = left + 1;
            indices[index + 4] = left + 2;
            indices[index + 5] = left + 3;
        }

        var mesh = new Mesh { name = "Shadow stone wisp", hideFlags = HideFlags.DontSave };
        mesh.vertices = positions;
        mesh.uv = uv;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}
