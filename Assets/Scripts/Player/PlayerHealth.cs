using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float respawnDelay = 2.5f;
    [SerializeField] private Vector3 respawnPosition = new Vector3(0f, 1.5f, 0f);

    public NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<bool> IsDead = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Rigidbody rb;
    private CharacterController cc;
    private Collider[] colliders;
    private Renderer[] renderers;
    private Coroutine respawnRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cc = GetComponent<CharacterController>();
        colliders = GetComponentsInChildren<Collider>();
        renderers = GetComponentsInChildren<Renderer>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CurrentHealth.Value = maxHealth;
            IsDead.Value = false;
        }

        CurrentHealth.OnValueChanged += HandleHealthChanged;
        IsDead.OnValueChanged += HandleDeadChanged;
    }

    public override void OnNetworkDespawn()
    {
        CurrentHealth.OnValueChanged -= HandleHealthChanged;
        IsDead.OnValueChanged -= HandleDeadChanged;
    }

    private void HandleHealthChanged(float previousValue, float newValue)
    {
        if (newValue < previousValue)
        {
            Debug.Log($"[Player {OwnerClientId}] Took damage! HP: {previousValue} -> {newValue}");
        }
    }

    private void HandleDeadChanged(bool previousDead, bool isDead)
    {
        SetPlayerVisibleAndCollidable(!isDead);

        if (!previousDead && isDead)
        {
            Debug.Log($"[Player {OwnerClientId}] Eliminated! Respawning in {respawnDelay}s...");
        }
        else if (previousDead && !isDead)
        {
            Debug.Log($"[Player {OwnerClientId}] Respawned with {CurrentHealth.Value} HP.");
        }
    }

    private void SetPlayerVisibleAndCollidable(bool active)
    {
        foreach (Renderer r in renderers)
        {
            if (r != null)
                r.enabled = active;
        }

        foreach (Collider c in colliders)
        {
            if (c != null)
                c.enabled = active;
        }

        if (cc != null)
        {
            cc.enabled = active;
        }
    }

    public void TakeHit(float damage, Vector3 knockbackImpulse)
    {
        if (!IsServer || IsDead.Value)
            return;

        CurrentHealth.Value = Mathf.Max(0f, CurrentHealth.Value - damage);

        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce(knockbackImpulse, ForceMode.Impulse);
        }
        else if (cc != null)
        {
            cc.Move(knockbackImpulse * 0.05f);
        }
        else
        {
            transform.position += knockbackImpulse * 0.05f;
        }

        if (CurrentHealth.Value <= 0f && respawnRoutine == null)
        {
            IsDead.Value = true;
            respawnRoutine = StartCoroutine(RespawnAfterDelay());
        }
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        transform.position = respawnPosition;
        CurrentHealth.Value = maxHealth;
        IsDead.Value = false;
        respawnRoutine = null;
    }
}