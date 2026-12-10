using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSpellCaster : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMana playerMana;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private SpellSlotLoadout slotLoadout;

    [Header("Fireball")]
    [SerializeField] private NetworkObject fireballPrefab;
    [SerializeField] private float fireballManaCost = 25f;
    [SerializeField] private float fireballCooldown = 0.75f;
    [SerializeField] private float spawnForwardOffset = 1.1f;
    [SerializeField] private float spawnHeightOffset = 1.0f;
    [SerializeField] private float maxAimDistance = 150f;
    [SerializeField] private LayerMask aimRaycastMask = ~0;

    private readonly Dictionary<int, float> localNextReadyTime = new Dictionary<int, float>();
    private readonly Dictionary<int, float> serverNextReadyTime = new Dictionary<int, float>();

    private const int SpellIdFireball = 0;

    private void Awake()
    {
        if (playerMana == null)
            playerMana = GetComponent<PlayerMana>();

        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();

        if (slotLoadout == null)
            slotLoadout = GetComponent<SpellSlotLoadout>();
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (playerHealth != null && playerHealth.IsDead.Value)
            return;

        if (slotLoadout != null)
        {
            slotLoadout.HandleNumberKeySelection(Keyboard.current);
            if (slotLoadout.ActiveSpell != SpellType.Fireball)
                return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryCastFireball();
        }
    }

    private bool IsSpellReadyLocally(int spellId)
    {
        return !localNextReadyTime.TryGetValue(spellId, out float readyAt) || Time.time >= readyAt;
    }

    private void TryCastFireball()
    {
        if (!IsSpellReadyLocally(SpellIdFireball))
            return;

        if (playerMana != null && !playerMana.HasEnoughMana(fireballManaCost))
            return;

        Vector3 spawnPos = transform.position
            + Vector3.up * spawnHeightOffset
            + transform.forward * spawnForwardOffset;

        Vector3 aimDirection = GetAimDirectionFromScreenCenter(spawnPos);

        localNextReadyTime[SpellIdFireball] = Time.time + fireballCooldown;
        CastFireballServerRpc(spawnPos, aimDirection);
    }

    private Vector3 GetAimDirectionFromScreenCenter(Vector3 spawnPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return transform.forward;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hit, maxAimDistance, aimRaycastMask, QueryTriggerInteraction.Ignore)
            ? hit.point
            : ray.GetPoint(maxAimDistance);

        Vector3 dir = targetPoint - spawnPos;
        return dir.sqrMagnitude < 0.0001f ? transform.forward : dir.normalized;
    }

    [ServerRpc]
    private void CastFireballServerRpc(Vector3 requestedSpawnPos, Vector3 aimDirection, ServerRpcParams rpcParams = default)
    {
        if (fireballPrefab == null)
            return;

        if (playerHealth != null && playerHealth.IsDead.Value)
            return;

        if (serverNextReadyTime.TryGetValue(SpellIdFireball, out float readyAt) && Time.time < readyAt)
            return;

        if (playerMana != null && !playerMana.TrySpendMana(fireballManaCost))
            return;

        serverNextReadyTime[SpellIdFireball] = Time.time + fireballCooldown;

        Vector3 normalizedDir = aimDirection.sqrMagnitude < 0.0001f
            ? transform.forward
            : aimDirection.normalized;

        Vector3 fallbackSpawnPos = transform.position
            + Vector3.up * spawnHeightOffset
            + transform.forward * spawnForwardOffset;

        Vector3 spawnPos = Vector3.Distance(requestedSpawnPos, fallbackSpawnPos) > 2.5f
            ? fallbackSpawnPos
            : requestedSpawnPos;

        Quaternion spawnRotation = Quaternion.LookRotation(normalizedDir);
        NetworkObject instance = Instantiate(fireballPrefab, spawnPos, spawnRotation);

        FireballProjectile projectile = instance.GetComponent<FireballProjectile>();
        if (projectile != null)
        {
            projectile.Initialize(rpcParams.Receive.SenderClientId);
        }

        instance.Spawn(true);
    }
}