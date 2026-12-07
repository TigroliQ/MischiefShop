using UnityEngine;

public enum HandGripMode { Auto, Palm, Pinch }

// Optional: automatic selection uses pinch for objects with a radius below 3.5 cm.
[DisallowMultipleComponent]
[RequireComponent(typeof(PickupItem))]
public sealed class HandGripSettings : MonoBehaviour
{
    [SerializeField] private HandGripMode mode = HandGripMode.Auto;
    public HandGripMode Mode => mode;
}
