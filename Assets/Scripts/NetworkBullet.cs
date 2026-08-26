using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class NetworkBullet : NetworkBehaviour
{
    private ulong shooterClientId;
    private float lifeRemaining = 3f;
    private const float Speed = 12f;

    public void Initialize(ulong shooterId)
    {
        shooterClientId = shooterId;
    }

    private void FixedUpdate()
    {
        if (!IsServer)
            return;

        float distance = Speed * Time.fixedDeltaTime;
        Vector3 start = transform.position;
        Vector3 direction = transform.forward;
        RaycastHit[] hits = Physics.SphereCastAll(start, 0.18f, direction, distance, ~0, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            NetworkPlayer target = hit.collider.GetComponentInParent<NetworkPlayer>();
            if (target != null && target.OwnerClientId != shooterClientId && target.Health.Value > 0)
            {
                target.TakeDamage(25, shooterClientId);
                NetworkObject.Despawn();
                return;
            }
        }

        transform.position += direction * distance;
        lifeRemaining -= Time.fixedDeltaTime;
        if (lifeRemaining <= 0f)
            NetworkObject.Despawn();
    }
}
