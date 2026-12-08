using Unity.Netcode;
using UnityEngine;

public class FireballProjectile : NetworkBehaviour
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private float lifetime = 3f;
    [SerializeField] private float damage = 25f;
    [SerializeField] private float knockbackForce = 10f;
    [SerializeField] private float armingDelay = 0.08f;

    private ulong casterClientId;
    private float spawnTime;

    public void Initialize(ulong ownerClientId)
    {
        casterClientId = ownerClientId;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            spawnTime = Time.time;
        }
    }

    private void Update()
    {
        if (!IsServer)
            return;

        transform.position += transform.forward * (speed * Time.deltaTime);

        if (Time.time - spawnTime >= lifetime)
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer)
            return;

        if (Time.time - spawnTime < armingDelay)
            return;

        NetworkObject hitNetObj = other.GetComponentInParent<NetworkObject>();
        if (hitNetObj != null && hitNetObj.OwnerClientId == casterClientId)
            return;

        PlayerHealth targetHealth = other.GetComponentInParent<PlayerHealth>();
        //Debug.Log($"[Fireball] Hit '{other.name}' | Root: '{other.transform.root.name}' | HasHealth: {targetHealth != null} | HealthAfter: {(targetHealth != null ? targetHealth.CurrentHealth.Value : -1f)}");

        if (targetHealth != null)
        {
            Vector3 pushDir = transform.forward;
            pushDir.y = 0.25f;
            pushDir.Normalize();

            targetHealth.TakeHit(damage, pushDir * knockbackForce);
        }

        if (NetworkObject != null && NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }
}