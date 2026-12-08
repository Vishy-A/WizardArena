using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private Vector3 respawnPosition = new Vector3(0f, 1.5f, 0f);

    public NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Rigidbody rb;
    private CharacterController cc;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cc = GetComponent<CharacterController>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CurrentHealth.Value = maxHealth;
        }

        CurrentHealth.OnValueChanged += HandleHealthChanged;
    }

    public override void OnNetworkDespawn()
    {
        CurrentHealth.OnValueChanged -= HandleHealthChanged;
    }

    private void HandleHealthChanged(float previousValue, float newValue)
    {
        if (newValue < previousValue)
        {
            Debug.Log($"[Player {OwnerClientId}] Took damage! HP: {previousValue} -> {newValue}");
        }
        else if (newValue > previousValue && previousValue <= 0f)
        {
            Debug.Log($"[Player {OwnerClientId}] Respawned with {newValue} HP.");
        }
    }

    public void TakeHit(float damage, Vector3 knockbackImpulse)
    {
        if (!IsServer)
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

        if (CurrentHealth.Value <= 0f)
        {
            transform.position = respawnPosition;
            CurrentHealth.Value = maxHealth;
        }
    }
}