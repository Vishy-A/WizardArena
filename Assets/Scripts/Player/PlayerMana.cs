using Unity.Netcode;
using UnityEngine;

public class PlayerMana : NetworkBehaviour
{
    [Header("Base Mana")]
    [SerializeField] private float baseMaxMana = 100f;
    [SerializeField] private float baseRegenPerSecond = 8f;

    [Header("Optional Time Scaling (1+ Minute Checkpoints)")]
    [SerializeField] private bool enableTimeScaling = true;
    [SerializeField] private float checkpointIntervalSeconds = 60f;
    [SerializeField] private float maxManaBonusPerCheckpoint = 25f;
    [SerializeField] private float regenBonusPerCheckpoint = 2f;

    public NetworkVariable<float> CurrentMana = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<float> MaxMana = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private float currentRegenRate;
    private float elapsedMatchTime;
    private int checkpointsApplied;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            currentRegenRate = baseRegenPerSecond;
            MaxMana.Value = baseMaxMana;
            CurrentMana.Value = baseMaxMana;
            elapsedMatchTime = 0f;
            checkpointsApplied = 0;
        }
    }

    private void Update()
    {
        if (!IsServer)
            return;

        if (enableTimeScaling && checkpointIntervalSeconds > 0f)
        {
            elapsedMatchTime += Time.deltaTime;
            int targetCheckpoints = Mathf.FloorToInt(elapsedMatchTime / checkpointIntervalSeconds);
            while (checkpointsApplied < targetCheckpoints)
            {
                checkpointsApplied++;
                IncreaseMaxMana(maxManaBonusPerCheckpoint, healToNewMax: false);
                IncreaseRegenRate(regenBonusPerCheckpoint);
            }
        }

        if (CurrentMana.Value < MaxMana.Value && currentRegenRate > 0f)
        {
            CurrentMana.Value = Mathf.Min(
                MaxMana.Value,
                CurrentMana.Value + currentRegenRate * Time.deltaTime
            );
        }
    }

    public bool HasEnoughMana(float cost)
    {
        return CurrentMana.Value >= cost;
    }

    public bool TrySpendMana(float cost)
    {
        if (!IsServer)
            return false;

        if (CurrentMana.Value < cost)
            return false;

        CurrentMana.Value -= cost;
        return true;
    }

    public void RestoreMana(float amount)
    {
        if (!IsServer || amount <= 0f)
            return;

        CurrentMana.Value = Mathf.Min(MaxMana.Value, CurrentMana.Value + amount);
    }

    public void IncreaseMaxMana(float bonusAmount, bool healToNewMax = false)
    {
        if (!IsServer || bonusAmount <= 0f)
            return;

        MaxMana.Value += bonusAmount;
        if (healToNewMax)
        {
            CurrentMana.Value = MaxMana.Value;
        }
    }

    public void IncreaseRegenRate(float bonusPerSecond)
    {
        if (!IsServer)
            return;

        currentRegenRate = Mathf.Max(0f, currentRegenRate + bonusPerSecond);
    }
}