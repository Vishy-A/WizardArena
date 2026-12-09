using Unity.Netcode;
using UnityEngine;

public class ManaBarUI : MonoBehaviour
{
    [SerializeField] private RectTransform fillRect;

    private PlayerMana localPlayerMana;

    private void Update()
    {
        if (localPlayerMana == null)
        {
            localPlayerMana = FindLocalPlayerMana();
        }

        if (localPlayerMana == null || fillRect == null)
            return;

        float max = localPlayerMana.MaxMana.Value;
        float ratio = max > 0f
            ? Mathf.Clamp01(localPlayerMana.CurrentMana.Value / max)
            : 0f;

        Vector3 scale = fillRect.localScale;
        scale.x = ratio;
        fillRect.localScale = scale;
    }

    private PlayerMana FindLocalPlayerMana()
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            return null;

        NetworkObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject;
        if (playerObj == null)
            return null;

        return playerObj.GetComponent<PlayerMana>();
    }
}