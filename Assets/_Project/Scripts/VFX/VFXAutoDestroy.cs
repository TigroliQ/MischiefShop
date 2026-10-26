using UnityEngine;

public class VFXAutoDestroy : MonoBehaviour
{
    [SerializeField] private float lifetime = 12f;

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }
}