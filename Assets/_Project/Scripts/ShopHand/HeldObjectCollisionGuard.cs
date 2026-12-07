using UnityEngine;

// Collision queries only. The disabled sphere never participates in simulation.
internal sealed class HeldObjectCollisionGuard
{
    private const float Skin = 0.003f;
    private readonly GameObject probeObject;
    private readonly SphereCollider probe;
    private readonly Transform playerRoot;
    private readonly Collider[] overlaps = new Collider[64];
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private Transform heldRoot;
    private bool hasPrevious;
    private Vector3 previous;

    public HeldObjectCollisionGuard(Transform owner)
    {
        CharacterController controller = owner.GetComponentInParent<CharacterController>();
        Rigidbody playerBody = owner.GetComponentInParent<Rigidbody>();
        playerRoot = controller != null ? controller.transform :
                     playerBody != null ? playerBody.transform : owner;
        probeObject = new GameObject("Held object query shape");
        probeObject.hideFlags = HideFlags.HideAndDontSave;
        probeObject.layer = 2; // Ignore Raycast; the collider is also disabled.
        probe = probeObject.AddComponent<SphereCollider>();
        probe.isTrigger = true;
        probe.enabled = false;
    }

    public void Begin(Transform item)
    {
        heldRoot = item;
        hasPrevious = false;
    }

    public void End()
    {
        heldRoot = null;
        hasPrevious = false;
    }

    public void Dispose()
    {
        if (probeObject != null) Object.Destroy(probeObject);
    }

    private bool IsObstacle(Collider c)
    {
        if (c == null || c == probe || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy)
            return false;
        Transform t = c.transform;
        if (playerRoot != null && t.IsChildOf(playerRoot)) return false;
        if (heldRoot != null && t.IsChildOf(heldRoot)) return false;
        return true;
    }

    // Resolve overlaps explicitly: a sphere sweep alone misses overlaps at its origin.
    private bool ResolveOverlaps(ref Vector3 position)
    {
        for (int pass = 0; pass < 12; pass++)
        {
            int count = Physics.OverlapSphereNonAlloc(position, probe.radius, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider[] found = overlaps;
            if (count == overlaps.Length)
            {
                found = Physics.OverlapSphere(position, probe.radius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = found.Length;
            }

            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                Collider other = found[i];
                if (!IsObstacle(other)) continue;
                if (Physics.ComputePenetration(probe, position, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 direction, out float distance) && distance > 0.00001f)
                {
                    position += direction * (distance + Skin);
                    moved = true;
                }
            }
            if (!moved) return true;
        }
        return false;
    }

    private Vector3 Sweep(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.00001f) return from;
        Vector3 direction = delta / distance;
        int count = Physics.SphereCastNonAlloc(from, probe.radius, direction, hits,
            distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit[] found = hits;
        if (count == hits.Length)
        {
            found = Physics.SphereCastAll(from, probe.radius, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            count = found.Length;
        }
        float allowed = distance;
        for (int i = 0; i < count; i++)
            if (IsObstacle(found[i].collider))
                allowed = Mathf.Min(allowed, Mathf.Max(0f, found[i].distance - Skin));
        return from + direction * allowed;
    }

    public bool TryPlace(Vector3 cameraPosition, Vector3 desired, float radius, out Vector3 position)
    {
        probe.radius = Mathf.Max(0.005f, radius);
        Vector3 anchor = cameraPosition;
        bool anchorClear = ResolveOverlaps(ref anchor);
        if (anchorClear)
        {
            position = Sweep(anchor, desired);
            if (ResolveOverlaps(ref position))
            {
                // A second sweep prevents a fast camera turn from moving the held
                // object through a wall between two individually valid endpoints.
                if (hasPrevious)
                {
                    Vector3 start = previous;
                    if (ResolveOverlaps(ref start)) position = Sweep(start, position);
                }
                if (ResolveOverlaps(ref position))
                {
                    previous = position;
                    hasPrevious = true;
                    return true;
                }
            }
        }
        if (hasPrevious)
        {
            position = previous;
            if (ResolveOverlaps(ref position))
            {
                previous = position;
                return true;
            }
        }
        position = desired;
        return false;
    }
}
