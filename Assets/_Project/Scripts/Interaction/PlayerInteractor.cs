using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

[DefaultExecutionOrder(100)]
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Transform holdPoint;
    [SerializeField] private float wallPadding = 0.05f;
    [SerializeField] private float throwSpeed = 7f;
    [SerializeField] private TMP_Text interactionPrompt;

    private Camera playerCamera;
    private Rigidbody heldObject;
    private PickupItem heldItem;
    private Collider[] heldColliders;

    private RigidbodyInterpolation originalInterpolation;
    private float heldObjectRadius = 0.2f;

    private void Awake()
    {
        playerCamera = Camera.main;
    }

    private void Update()
    {
        if (playerCamera == null)
            return;

        UpdateInteractionPrompt();

        Debug.DrawRay(
            playerCamera.transform.position,
            playerCamera.transform.forward * interactionDistance,
            Color.green
        );

        // Бросок удерживаемого предмета левой кнопкой мыши
        if (heldObject != null &&
            Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            ThrowObject();
            return;
        }

        // Подбор или аккуратное отпускание предмета
        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            TryInteract();
        }
    }

    private void LateUpdate()
    {
        if (heldObject != null)
        {
            MoveHeldObject();
        }
    }

    private void TryInteract()
    {
        if (heldObject != null)
        {
            DropObject();
            return;
        }

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                interactionDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            PickupItem item = hit.collider.GetComponentInParent<PickupItem>();

            if (item != null)
            {
                PickUpObject(item);
            }
        }
    }

    private void PickUpObject(PickupItem item)
    {
        if (holdPoint == null)
        {
            Debug.LogError("HoldPoint is not assigned!");
            return;
        }

        heldItem = item;
        heldObject = item.Body;

        heldColliders =
            heldObject.GetComponentsInChildren<Collider>(true);

        heldItem.OnPickedUp();

        CalculateObjectRadius();

        originalInterpolation = heldObject.interpolation;

        heldObject.linearVelocity = Vector3.zero;
        heldObject.angularVelocity = Vector3.zero;
        heldObject.useGravity = false;
        heldObject.isKinematic = true;
        heldObject.interpolation = RigidbodyInterpolation.None;
        heldObject.detectCollisions = false;

        foreach (Collider itemCollider in heldColliders)
        {
            itemCollider.enabled = false;
        }

        heldObject.transform.SetPositionAndRotation(
            holdPoint.position,
            holdPoint.rotation
        );
    }

    private void MoveHeldObject()
    {
        Vector3 cameraPosition = playerCamera.transform.position;
        Vector3 desiredPosition = holdPoint.position;

        Vector3 direction = desiredPosition - cameraPosition;
        float desiredDistance = direction.magnitude;

        if (desiredDistance <= 0.001f)
            return;

        Vector3 targetPosition = desiredPosition;

        if (Physics.Raycast(
                cameraPosition,
                direction.normalized,
                out RaycastHit wallHit,
                desiredDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            float safeDistance = Mathf.Max(
                0.15f,
                wallHit.distance - heldObjectRadius - wallPadding
            );

            targetPosition =
                cameraPosition + direction.normalized * safeDistance;
        }

        heldObject.transform.SetPositionAndRotation(
            targetPosition,
            holdPoint.rotation
        );
    }

    private void CalculateObjectRadius()
    {
        heldObjectRadius = 0.2f;

        if (heldColliders.Length == 0)
            return;

        Bounds combinedBounds = heldColliders[0].bounds;

        for (int i = 1; i < heldColliders.Length; i++)
        {
            combinedBounds.Encapsulate(heldColliders[i].bounds);
        }

        heldObjectRadius = combinedBounds.extents.magnitude;
    }

    private void ThrowObject()
    {
        if (heldObject == null)
            return;

        Rigidbody objectToThrow = heldObject;

        Vector3 throwVelocity =
            playerCamera.transform.forward * throwSpeed;

        // Сначала возвращаем предмет физике
        DropObject();

        // Затем задаём скорость броска
        objectToThrow.linearVelocity = throwVelocity;
        objectToThrow.WakeUp();
    }

    private void DropObject()
    {
        foreach (Collider itemCollider in heldColliders)
        {
            itemCollider.enabled = true;
        }

        heldObject.detectCollisions = true;
        heldObject.isKinematic = false;
        heldObject.useGravity = true;
        heldObject.interpolation = originalInterpolation;

        heldItem.OnDropped();

        heldObject = null;
        heldColliders = null;
        heldItem = null;
    }

    private void UpdateInteractionPrompt()
    {
        if (interactionPrompt == null)
            return;

        if (heldItem != null)
        {
            interactionPrompt.text =
                $"[E] Drop {heldItem.DisplayName}\n" +
                $"[LMB] Throw {heldItem.DisplayName}";

            return;
        }

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                interactionDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            PickupItem item =
                hit.collider.GetComponentInParent<PickupItem>();

            if (item != null)
            {
                interactionPrompt.text =
                    $"[E] Pick up {item.DisplayName}";

                return;
            }
        }

        interactionPrompt.text = string.Empty;
    }
}