using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PickupItem : MonoBehaviour
{
    [SerializeField] private string displayName = "Item";

    public string DisplayName => displayName;
    public Rigidbody Body { get; private set; }
    public bool IsHeld { get; private set; }

    protected virtual void Awake()
    {
        Body = GetComponent<Rigidbody>();
    }

    public virtual void OnPickedUp()
    {
        IsHeld = true;
    }

    public virtual void OnDropped()
    {
        IsHeld = false;
    }
}