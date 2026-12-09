using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class DeathScreenUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject deathOverlayRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text causeSubtext;

    [Header("URP Grayscale Volume")]
    [SerializeField] private Volume grayscaleVolume;
    [SerializeField] private float grayscaleSaturation = -100f;

    private ColorAdjustments colorAdjustments;
    private float defaultSaturation;
    private bool hasCachedSaturation;
    private PlayerHealth localPlayerHealth;

    private void Awake()
    {
        if (grayscaleVolume != null && grayscaleVolume.profile != null)
        {
            if (grayscaleVolume.profile.TryGet(out colorAdjustments))
            {
                defaultSaturation = colorAdjustments.saturation.value;
                hasCachedSaturation = true;
            }
        }

        SetDeathState(false, "");
    }

    private void Update()
    {
        if (localPlayerHealth == null)
        {
            localPlayerHealth = FindLocalPlayerHealth();
        }

        if (localPlayerHealth == null)
        {
            SetDeathState(false, "");
            return;
        }

        bool isDead = localPlayerHealth.IsDead.Value;
        string cause = localPlayerHealth.LastDeathCause.Value.ToString();
        SetDeathState(isDead, cause);
    }

    private void OnDestroy()
    {
        ResetGrayscale();
    }

    private void SetDeathState(bool isDead, string cause)
    {
        if (deathOverlayRoot != null && deathOverlayRoot.activeSelf != isDead)
        {
            deathOverlayRoot.SetActive(isDead);
        }

        if (isDead)
        {
            if (titleText != null)
            {
                titleText.text = "YOU DIED";
            }

            if (causeSubtext != null)
            {
                causeSubtext.text = string.IsNullOrWhiteSpace(cause)
                    ? "Eliminated"
                    : $"Eliminated by {cause}";
            }

            ApplyGrayscale();
        }
        else
        {
            ResetGrayscale();
        }
    }

    private void ApplyGrayscale()
    {
        if (grayscaleVolume != null)
        {
            grayscaleVolume.weight = 1f;
        }

        if (colorAdjustments != null)
        {
            colorAdjustments.saturation.Override(grayscaleSaturation);
        }
    }

    private void ResetGrayscale()
    {
        if (colorAdjustments != null)
        {
            colorAdjustments.saturation.Override(hasCachedSaturation ? defaultSaturation : 0f);
        }

        if (grayscaleVolume != null)
        {
            grayscaleVolume.weight = 0f;
        }
    }

    private PlayerHealth FindLocalPlayerHealth()
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            return null;

        NetworkObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject;
        if (playerObj == null)
            return null;

        return playerObj.GetComponent<PlayerHealth>();
    }
}