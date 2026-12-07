using UnityEngine;
using UnityEngine.VFX;
public class ShadowStoneItem : PickupItem
{
    [SerializeField] private GameObject vfxSmoke;
    [SerializeField] private GameObject darknessCloudPrefab;
    [SerializeField] private float breakImpactSpeed = 3.5f;

    private bool hasBeenPickedUp;
    private bool hasBroken;

    protected override void Awake()
    {
        base.Awake();

        if (vfxSmoke != null)
            vfxSmoke.SetActive(false);
    }

    public override void OnPickedUp()
    {
        base.OnPickedUp();

        hasBeenPickedUp = true;

        if (vfxSmoke != null)
            vfxSmoke.SetActive(true);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!hasBeenPickedUp || hasBroken)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;

        if (impactSpeed >= breakImpactSpeed)
        {
            BreakStone();
        }
    }

    private void ReleaseSmokeTrail()
    {
        if (vfxSmoke == null)
            return;

        GameObject smokeTrail = vfxSmoke;
        vfxSmoke = null;

        // Отделяем дым от камня, сохраняя положение и масштаб.
        smokeTrail.transform.SetParent(null, true);

        VisualEffect smokeEffect =
            smokeTrail.GetComponent<VisualEffect>();

        // Останавливаем создание новых частиц.
        // Уже выпущенные продолжают жить.
        if (smokeEffect != null)
            smokeEffect.Stop();

        // Удаляем объект после затухания оставшихся частиц.
        Destroy(smokeTrail, 5f);
    }

    private void BreakStone()
    {
        hasBroken = true;

        if (darknessCloudPrefab != null)
        {
            Quaternion randomRotation = Quaternion.Euler(
                0f,
                Random.Range(0f, 360f),
                0f
            );

            Instantiate(
                darknessCloudPrefab,
                transform.position,
                randomRotation
            );
        }
        else
        {
            Debug.LogWarning(
                "Darkness Cloud Prefab is not assigned!",
                this
            );
        }

        ReleaseSmokeTrail();

        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}