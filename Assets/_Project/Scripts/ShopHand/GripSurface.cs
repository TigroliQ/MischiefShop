using UnityEngine;

// Cached in the orientation of the pickup's root. The pickup system disables its colliders in hand.
internal sealed class GripSurface
{
    private const int Slices = 20;
    private const int Bands = 10;
    private readonly float[,] radial = new float[Bands + 1, Slices];
    private Transform root;
    private Vector3 centerLocal;
    private float sphereRadius;
    public float SizeRadius { get; private set; }
    public Vector3 Center => root.TransformPoint(centerLocal);

    public void Capture(Rigidbody body, Collider[] colliders)
    {
        root = body.transform;
        Bounds bounds = default;
        Collider single = null;
        int count = 0;
        foreach (Collider c in colliders)
        {
            if (!IsSurface(c, body)) continue;
            if (count == 0) bounds = c.bounds;
            else bounds.Encapsulate(c.bounds);
            single = c;
            count++;
        }

        if (count == 0)
        {
            centerLocal = Vector3.zero;
            SizeRadius = sphereRadius = 0.04f;
            return;
        }

        if (count == 1 && single is SphereCollider sphere)
        {
            Vector3 scale = sphere.transform.lossyScale;
            centerLocal = root.InverseTransformPoint(sphere.transform.TransformPoint(sphere.center));
            SizeRadius = sphereRadius = Mathf.Max(0.001f, sphere.radius *
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            return;
        }

        sphereRadius = 0f;
        Vector3 center = bounds.center;
        centerLocal = root.InverseTransformPoint(center);
        SizeRadius = 0.001f;
        float far = bounds.extents.magnitude + 0.05f;
        for (int row = 0; row <= Bands; row++)
        {
            float latitude = Mathf.PI * (row / (float)Bands - 0.5f);
            float cosLat = Mathf.Cos(latitude);
            for (int col = 0; col < Slices; col++)
            {
                float longitude = 2f * Mathf.PI * col / Slices;
                Vector3 local = new Vector3(cosLat * Mathf.Cos(longitude), Mathf.Sin(latitude), cosLat * Mathf.Sin(longitude));
                Vector3 direction = root.rotation * local;
                Ray ray = new Ray(center + direction * far, -direction);
                float distance = 0f;
                foreach (Collider c in colliders)
                {
                    if (IsSurface(c, body) && c.Raycast(ray, out RaycastHit hit, far))
                        distance = Mathf.Max(distance, far - hit.distance);
                }
                // A line can miss a concave shape or the gap between two child colliders.
                radial[row, col] = Mathf.Max(0.001f, distance);
                SizeRadius = Mathf.Max(SizeRadius, radial[row, col]);
            }
        }
    }

    private static bool IsSurface(Collider c, Rigidbody body)
    {
        return c != null && c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger && c.attachedRigidbody == body;
    }

    public float Radius(Vector3 worldDirection)
    {
        if (sphereRadius > 0f) return sphereRadius;
        Vector3 n = Quaternion.Inverse(root.rotation) * worldDirection.normalized;
        float column = Mathf.Repeat(Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI), 1f) * Slices;
        float row = (Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) / Mathf.PI + 0.5f) * Bands;
        int a = Mathf.Min(Slices - 1, Mathf.FloorToInt(column));
        int b = (a + 1) % Slices;
        int lower = Mathf.Clamp(Mathf.FloorToInt(row), 0, Bands - 1);
        float first = Mathf.Lerp(radial[lower, a], radial[lower, b], column - a);
        float next = Mathf.Lerp(radial[lower + 1, a], radial[lower + 1, b], column - a);
        return Mathf.Lerp(first, next, row - lower);
    }
}
