using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    [SerializeField] private float maxHealth = 100f;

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
            // CharacterController doesn't use Rigidbody forces; apply a brief move impulse
            cc.Move(knockbackImpulse * 0.05f);
        }
        else
        {
            transform.position += knockbackImpulse * 0.05f;
        }

        if (CurrentHealth.Value <= 0f)
        {
            // Basic respawn back to arena center for testing
            transform.position = new Vector3(0f, 1.5f, 0f);
            CurrentHealth.Value = maxHealth;
        }
    }
}