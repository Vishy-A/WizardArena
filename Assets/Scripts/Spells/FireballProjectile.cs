using Unity.Netcode;
using UnityEngine;

public class FireballProjectile : NetworkBehaviour
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private float lifetime = 3f;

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
            NetworkObject.Despawn(true);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer)
            return;

        NetworkObject hitNetObj = other.GetComponentInParent<NetworkObject>();
        if (hitNetObj != null && hitNetObj.OwnerClientId == casterClientId)
            return;

        if (NetworkObject != null && NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }
}