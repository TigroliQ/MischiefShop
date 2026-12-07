using UnityEngine;

[DisallowMultipleComponent]
public sealed class ShadowStoneRespawner : MonoBehaviour
{
    [SerializeField, Tooltip("The intact stone already placed in the scene.")]
    private GameObject currentStone;

    [SerializeField, Tooltip("The intact pickup prefab from the Project window.")]
    private GameObject stonePrefab;

    private Transform spawnParent;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private Vector3 spawnScale;

    private void Awake()
    {
        if (currentStone == null || !currentStone.scene.IsValid() ||
            stonePrefab == null || stonePrefab.scene.IsValid())
        {
            Debug.LogError("Assign Current Stone from the Hierarchy and Stone Prefab from the Project window.", this);
            enabled = false;
            return;
        }

        Transform stone = currentStone.transform;
        if (transform.IsChildOf(stone))
        {
            Debug.LogError("Put ShadowStoneRespawner on a separate scene object outside the stone.", this);
            enabled = false;
            return;
        }

        spawnParent = stone.parent;
        spawnPosition = stone.position;
        spawnRotation = stone.rotation;
        spawnScale = stone.localScale;
    }

    private void LateUpdate()
    {
        // A held, dropped, or temporarily hidden stone still occupies this slot.
        if (currentStone != null)
            return;

        currentStone = Instantiate(stonePrefab, spawnPosition, spawnRotation, spawnParent);
        currentStone.transform.localScale = spawnScale;
        currentStone.SetActive(true);
    }
}
