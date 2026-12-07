using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;

// Keeps the original serialized field names so existing scene references survive replacement.
[DefaultExecutionOrder(100)]
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Transform holdPoint;
    [SerializeField] private float wallPadding = 0.05f;
    [SerializeField] private float throwSpeed = 7f;
    [SerializeField] private TMP_Text interactionPrompt;

    [Header("Visible hand")]
    [SerializeField, Tooltip("Drag ShopRightHand.fbx here from Project.")]
    private GameObject rightHandModel;
    [SerializeField, Min(1f)] private float inspectDegreesPerSecond = 105f;

    private Camera playerCamera;
    private FirstPersonGrip grip;
    private HeldObjectCollisionGuard collisionGuard;
    private Quaternion inspection = Quaternion.identity;
    private Rigidbody heldObject;
    private PickupItem heldItem;
    private Collider[] heldColliders;
    private bool[] originalColliderEnabled;
    private RigidbodyInterpolation originalInterpolation;
    private CollisionDetectionMode releasedCollisionMode;
    private float heldObjectRadius = 0.2f;

    private void Awake()
    {
        playerCamera = Camera.main;
        grip = FirstPersonGrip.Create(rightHandModel);
        collisionGuard = new HeldObjectCollisionGuard(transform);
        grip?.SetVisible(false);
    }

    private void OnDisable()
    {
        DropObject();
        grip?.SetVisible(false);
        if (interactionPrompt != null) interactionPrompt.text = string.Empty;
    }

    private void OnDestroy()
    {
        grip?.Dispose();
        collisionGuard?.Dispose();
    }

    private void Update()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return;
        ForgetDestroyedItem();
        UpdateInteractionPrompt();

        if (heldObject != null && Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            ThrowObject();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.eKey.wasPressedThisFrame)
        {
            TryInteract();
            return;
        }
        if (heldObject == null || holdPoint == null) return;

        if (keyboard.rKey.wasPressedThisFrame) inspection = Quaternion.identity;
        float yaw = (keyboard.lKey.isPressed ? 1f : 0f) - (keyboard.jKey.isPressed ? 1f : 0f);
        float pitch = (keyboard.kKey.isPressed ? 1f : 0f) - (keyboard.iKey.isPressed ? 1f : 0f);
        if (yaw == 0f && pitch == 0f) return;
        float step = inspectDegreesPerSecond * Time.deltaTime;
        Quaternion viewInHold = Quaternion.Inverse(holdPoint.rotation) * playerCamera.transform.rotation;
        inspection = (Quaternion.AngleAxis(yaw * step, viewInHold * Vector3.up)
                    * Quaternion.AngleAxis(pitch * step, viewInHold * Vector3.right)
                    * inspection).normalized;
    }

    private void LateUpdate()
    {
        ForgetDestroyedItem();
        bool visible = false;
        if (heldObject != null && playerCamera != null)
        {
            if (holdPoint == null) DropObject();
            else visible = MoveHeldObject();
        }
        grip?.SetVisible(visible && heldObject != null);
    }

    private void ForgetDestroyedItem()
    {
        // Unity objects can compare equal to null after Destroy; an inactive broken item
        // must also stop driving the hand while its destruction is pending.
        if (heldObject == null || !heldObject.gameObject.activeInHierarchy)
            ClearHeldState();
        else if (heldItem == null)
            DropObject();
    }

    private void ClearHeldState()
    {
        // When release animations are added, their completion event should own
        // this hide operation. Until then a completed release hides immediately.
        grip?.SetVisible(false);
        collisionGuard?.End();
        heldObject = null;
        heldItem = null;
        heldColliders = null;
        originalColliderEnabled = null;
        inspection = Quaternion.identity;
    }

    private void TryInteract()
    {
        if (heldObject != null)
        {
            MoveHeldObject();
            DropObject();
            return;
        }
        PickupItem item = FindLookedAtItem();
        if (item != null) PickUpObject(item);
    }

    private PickupItem FindLookedAtItem()
    {
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<PickupItem>();
        return null;
    }

    private void PickUpObject(PickupItem item)
    {
        if (holdPoint == null)
        {
            Debug.LogError("HoldPoint is not assigned!", this);
            return;
        }
        Rigidbody body = item.Body;
        if (body == null)
        {
            Debug.LogError("PickupItem has no Rigidbody. Check that its Awake calls base.Awake().", item);
            return;
        }

        heldObject = body;
        heldItem = item;
        inspection = Quaternion.identity;
        // Cache ownership while the item is still in its original state.
        // Restoration does not depend on live physics ownership after disabling.
        var owned = new List<Collider>();
        foreach (Collider c in body.GetComponentsInChildren<Collider>(true))
            if (c.GetComponentInParent<Rigidbody>(true) == body) owned.Add(c);
        heldColliders = owned.ToArray();
        originalColliderEnabled = new bool[heldColliders.Length];
        for (int i = 0; i < heldColliders.Length; i++)
            originalColliderEnabled[i] = heldColliders[i].enabled;

        originalInterpolation = body.interpolation;
        bool sweepSupported = true;
        foreach (Collider c in heldColliders)
            if (c.enabled && !c.isTrigger && !(c is SphereCollider) &&
                !(c is CapsuleCollider) && !(c is BoxCollider)) sweepSupported = false;
        releasedCollisionMode = sweepSupported ? CollisionDetectionMode.ContinuousDynamic
                                              : CollisionDetectionMode.ContinuousSpeculative;

        // Capture the current collider surface BEFORE callbacks or disabling physics.
        Physics.SyncTransforms();
        CalculateObjectRadius();
        HandGripSettings settings = item.GetComponent<HandGripSettings>();
        grip?.BeginHold(body, heldColliders,
            settings != null ? settings.Mode : HandGripMode.Auto);
        collisionGuard.Begin(body.transform);
        item.OnPickedUp();
        if (body == null || !body.gameObject.activeInHierarchy)
        {
            ClearHeldState();
            return;
        }

        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.detectCollisions = false;
        foreach (Collider c in heldColliders)
            if (c != null) c.enabled = false;

        if (!MoveHeldObject()) DropObject();
    }

    private bool MoveHeldObject()
    {
        if (heldObject == null || playerCamera == null || holdPoint == null) return false;
        Vector3 oldPosition = heldObject.transform.position;
        Quaternion oldRotation = heldObject.transform.rotation;
        Vector3 desired = holdPoint.position;
        Quaternion rotation = holdPoint.rotation * inspection;

        heldObject.transform.SetPositionAndRotation(desired, rotation);
        grip?.Pose(playerCamera);
        float radius = heldObjectRadius;
        if (grip != null) radius = Mathf.Max(radius, grip.CollisionRadius(desired));
        radius += Mathf.Max(0.003f, wallPadding);
        Physics.SyncTransforms();
        if (!collisionGuard.TryPlace(playerCamera.transform.position, desired, radius,
            out Vector3 position))
        {
            heldObject.transform.SetPositionAndRotation(oldPosition, oldRotation);
            return false;
        }
        heldObject.transform.SetPositionAndRotation(position, rotation);
        grip?.Translate(position - desired);
        return true;
    }

    private void CalculateObjectRadius()
    {
        heldObjectRadius = 0.005f;
        foreach (Collider c in heldColliders)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy ||
                c.isTrigger) continue;
            Vector3 center = c.bounds.center;
            float radius = c.bounds.extents.magnitude;
            if (c is SphereCollider sphere)
            {
                center = sphere.transform.TransformPoint(sphere.center);
                Vector3 scale = sphere.transform.lossyScale;
                radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            }
            heldObjectRadius = Mathf.Max(heldObjectRadius,
                Vector3.Distance(heldObject.position, center) + radius);
        }
    }

    private void ThrowObject()
    {
        Rigidbody objectToThrow = heldObject;
        if (objectToThrow == null) return;
        MoveHeldObject();
        Vector3 velocity = playerCamera.transform.forward * throwSpeed;
        DropObject();
        if (objectToThrow == null || !objectToThrow.gameObject.activeInHierarchy) return;
        objectToThrow.isKinematic = false;
        objectToThrow.useGravity = true;
        objectToThrow.linearVelocity = velocity;
        objectToThrow.WakeUp();
    }

    private void DropObject()
    {
        Rigidbody body = heldObject;
        PickupItem item = heldItem;
        if (body == null)
        {
            ClearHeldState();
            return;
        }
        if (heldColliders != null && originalColliderEnabled != null)
        {
            for (int i = 0; i < heldColliders.Length; i++)
            {
                Collider c = heldColliders[i];
                if (c != null) c.enabled = originalColliderEnabled[i];
            }
        }
        // Match the working pre-hand pickup system: a released item is physical.
        body.isKinematic = false;
        body.useGravity = true;
        body.detectCollisions = true;
        body.collisionDetectionMode = releasedCollisionMode;
        body.interpolation = originalInterpolation;
        Physics.SyncTransforms();
        body.WakeUp();
        bool hasSolidCollider = false;
        if (heldColliders != null)
            foreach (Collider c in heldColliders)
                if (c != null && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy)
                    hasSolidCollider = true;
        if (!hasSolidCollider)
            Debug.LogWarning("Released pickup has no enabled non-trigger collider. Check the item's prefab.", body);
        ClearHeldState();
        if (item != null) item.OnDropped();
    }

    private void UpdateInteractionPrompt()
    {
        if (interactionPrompt == null) return;
        if (heldItem != null)
        {
            interactionPrompt.text = $"[E] Drop {heldItem.DisplayName}\n"
                + $"[LMB] Throw {heldItem.DisplayName}\n"
                + "[I/K, J/L] Inspect  [R] Reset";
            return;
        }
        PickupItem item = FindLookedAtItem();
        interactionPrompt.text = item != null ? $"[E] Pick up {item.DisplayName}" : string.Empty;
    }
}
