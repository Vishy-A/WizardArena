using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSpellCaster : NetworkBehaviour
{
    [SerializeField] private NetworkObject fireballPrefab;
    [SerializeField] private float castCooldown = 0.45f;
    [SerializeField] private float spawnForwardOffset = 1.1f;
    [SerializeField] private float spawnHeightOffset = 1.0f;

    private float lastServerCastTime = -10f;

    private void Update()
    {
        if (!IsOwner)
            return;

        bool castPressed = false;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            castPressed = true;

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            castPressed = true;

        if (castPressed)
        {
            CastFireballServerRpc();
        }
    }

    [ServerRpc]
    private void CastFireballServerRpc(ServerRpcParams rpcParams = default)
    {
        if (fireballPrefab == null)
            return;

        if (Time.time - lastServerCastTime < castCooldown)
            return;

        lastServerCastTime = Time.time;

        Vector3 spawnPos = transform.position
            + Vector3.up * spawnHeightOffset
            + transform.forward * spawnForwardOffset;

        NetworkObject instance = Instantiate(fireballPrefab, spawnPos, transform.rotation);
        FireballProjectile projectile = instance.GetComponent<FireballProjectile>();
        if (projectile != null)
        {
            projectile.Initialize(rpcParams.Receive.SenderClientId);
        }

        instance.Spawn(true);
    }
}