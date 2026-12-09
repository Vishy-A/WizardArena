using System.Collections;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    [Header("Health & Respawn")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float respawnDelay = 2.5f;
    [SerializeField] private Vector3 respawnPosition = new Vector3(0f, 1.5f, 0f);
    [SerializeField] private Transform[] spawnPoints;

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

    public NetworkVariable<FixedString64Bytes> LastDeathCause = new NetworkVariable<FixedString64Bytes>(
        "",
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
        colliders = GetComponentsInChildren<Collider>(true);
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CurrentHealth.Value = maxHealth;
            IsDead.Value = false;
            LastDeathCause.Value = "";
        }

        CurrentHealth.OnValueChanged += HandleHealthChanged;
        IsDead.OnValueChanged += HandleDeadChanged;
        ApplyDeadVisuals(IsDead.Value);
    }

    public override void OnNetworkDespawn()
    {
        CurrentHealth.OnValueChanged -= HandleHealthChanged;
        IsDead.OnValueChanged -= HandleDeadChanged;

        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }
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
        ApplyDeadVisuals(isDead);

        if (!previousDead && isDead)
        {
            Debug.Log($"[Player {OwnerClientId}] Defeated ({LastDeathCause.Value}). Respawning in {respawnDelay:F1}s...");
        }
        else if (previousDead && !isDead)
        {
            Debug.Log($"[Player {OwnerClientId}] Respawned with {CurrentHealth.Value} HP.");
        }
    }

    private void ApplyDeadVisuals(bool isDead)
    {
        bool active = !isDead;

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
    }

    public void TakeHit(float damage, Vector3 knockbackImpulse, string sourceName = "Spell")
    {
        if (!IsServer || IsDead.Value)
            return;

        CurrentHealth.Value = Mathf.Max(0f, CurrentHealth.Value - damage);

        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce(knockbackImpulse, ForceMode.Impulse);
        }
        else if (cc != null && cc.enabled)
        {
            cc.Move(knockbackImpulse * 0.05f);
        }
        else
        {
            transform.position += knockbackImpulse * 0.05f;
        }

        if (CurrentHealth.Value <= 0f)
        {
            TriggerDeath(sourceName);
        }
    }

    public void KillPlayer(string cause)
    {
        if (!IsServer || IsDead.Value)
            return;

        CurrentHealth.Value = 0f;
        TriggerDeath(cause);
    }

    private void TriggerDeath(string cause)
    {
        if (respawnRoutine != null)
            return;

        LastDeathCause.Value = new FixedString64Bytes(string.IsNullOrWhiteSpace(cause) ? "Unknown Cause" : cause);
        IsDead.Value = true;
        respawnRoutine = StartCoroutine(RespawnAfterDelay());
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        Vector3 targetPos = GetRespawnPosition();

        if (cc != null)
            cc.enabled = false;

        transform.position = targetPos;

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (cc != null)
            cc.enabled = true;

        CurrentHealth.Value = maxHealth;
        LastDeathCause.Value = "";
        IsDead.Value = false;
        respawnRoutine = null;
    }

    private Vector3 GetRespawnPosition()
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int index = Random.Range(0, spawnPoints.Length);
            if (spawnPoints[index] != null)
            {
                return spawnPoints[index].position;
            }
        }

        return respawnPosition;
    }
}