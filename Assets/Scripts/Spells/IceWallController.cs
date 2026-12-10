using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class IceWallController : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMana playerMana;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private SpellSlotLoadout slotLoadout;

    [Header("Ice Wall Setup")]
    [SerializeField] private NetworkObject iceWallPrefab;
    [SerializeField] private float manaCost = 35f;
    [SerializeField] private float cooldown = 2.0f;
    [SerializeField] private float maxPlaceDistance = 25f;
    [SerializeField] private float maxShatterDistance = 16f;
    [SerializeField] private float floorY = 0f;
    [SerializeField] private float ghostWallWidth = 4.0f;
    [SerializeField] private float ghostWallHeight = 5.0f;
    [SerializeField] private float ghostWallThickness = 1.0f;
    [SerializeField] private LayerMask placementSurfaceMask = ~0;

    [Header("Local Preview & HUD Prompts")]
    [SerializeField] private GameObject placementGhost;
    [SerializeField] private Material ghostMaterialOverride;
    [SerializeField] private TMP_Text shatterPromptText;
    [SerializeField] private string shatterPromptMessage = "Click to shatter";
    [SerializeField] private TMP_Text equippedSpellText;

    private float nextLocalCastTime;
    private float lastServerCastTime = -10f;
    private IceWall targetedWall;
    private bool ghostSuppressedUntilNextAim;
    private Vector3 lastPlacedAimPoint;
    private Transform ghostVisualChild;
    private bool ghostVisualsInitialized;

    public bool IsIceWallSelected => slotLoadout != null && slotLoadout.ActiveSpell == SpellType.IceWall;

    private void Awake()
    {
        if (playerMana == null)
            playerMana = GetComponent<PlayerMana>();

        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();

        if (slotLoadout == null)
            slotLoadout = GetComponent<SpellSlotLoadout>();
    }

    private Camera GetActiveAimCamera()
    {
        Camera playerCam = GetComponentInChildren<Camera>();
        if (playerCam != null && playerCam.isActiveAndEnabled)
            return playerCam;

        if (Camera.main != null && Camera.main.isActiveAndEnabled)
            return Camera.main;

        foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (cam.isActiveAndEnabled)
                return cam;
        }

        return null;
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            if (placementGhost != null)
                placementGhost.SetActive(false);
            return;
        }

        ResolveLocalSceneReferences();
        EnsureGhostPreviewVisuals();
        SetShatterPromptVisible(false);

        if (slotLoadout != null)
        {
            slotLoadout.OnActiveSpellChanged += HandleActiveSpellChanged;
            UpdateEquippedSpellLabel(slotLoadout.ActiveSpell);
        }
        else
        {
            UpdateEquippedSpellLabel(SpellType.Fireball);
        }

        if (placementGhost != null && !IsIceWallSelected)
            placementGhost.SetActive(false);
    }

    public override void OnNetworkDespawn()
    {
        if (slotLoadout != null)
        {
            slotLoadout.OnActiveSpellChanged -= HandleActiveSpellChanged;
        }
    }

    private void HandleActiveSpellChanged(int slotIndex, SpellType activeSpell)
    {
        ghostSuppressedUntilNextAim = false;
        UpdateEquippedSpellLabel(activeSpell);

        if (activeSpell != SpellType.IceWall)
        {
            ClearTargetHighlight();
            if (placementGhost != null)
                placementGhost.SetActive(false);
        }
    }

    private void UpdateEquippedSpellLabel(SpellType spell)
    {
        if (equippedSpellText == null)
            return;

        if (!equippedSpellText.gameObject.activeSelf)
            equippedSpellText.gameObject.SetActive(true);

        switch (spell)
        {
            case SpellType.IceWall:
                equippedSpellText.text = "Spell: Ice Wall [2]";
                break;
            case SpellType.Fireball:
                equippedSpellText.text = "Spell: Fireball [1]";
                break;
            default:
                equippedSpellText.text = "Spell: None";
                break;
        }
    }

    private void ResolveLocalSceneReferences()
    {
        if (!IsOwner)
            return;

        if (placementGhost == null)
        {
            placementGhost = FindSceneObjectByName("IceWallGhost");
        }

        if (shatterPromptText == null)
        {
            shatterPromptText = FindSceneComponentByName<TMP_Text>("ShatterPromptText");
        }

        if (equippedSpellText == null)
        {
            equippedSpellText = FindSceneComponentByName<TMP_Text>("EquippedSpellText");
        }
    }

    private static GameObject FindSceneObjectByName(string objectName)
    {
        GameObject activeMatch = GameObject.Find(objectName);
        if (activeMatch != null)
            return activeMatch;

        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name == objectName && t.gameObject.scene.IsValid())
            {
                return t.gameObject;
            }
        }
        return null;
    }

    private static T FindSceneComponentByName<T>(string objectName) where T : Component
    {
        foreach (T comp in Resources.FindObjectsOfTypeAll<T>())
        {
            if (comp.gameObject.name == objectName && comp.gameObject.scene.IsValid())
            {
                return comp;
            }
        }
        return null;
    }

    private void EnsureGhostPreviewVisuals()
    {
        if (placementGhost == null || ghostVisualsInitialized)
            return;

        foreach (Collider col in placementGhost.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }

        MeshRenderer existingRenderer = placementGhost.GetComponentInChildren<MeshRenderer>(true);
        if (existingRenderer == null)
        {
            GameObject previewCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            previewCube.name = "GhostWallMesh";
            previewCube.transform.SetParent(placementGhost.transform, false);

            Collider cubeCol = previewCube.GetComponent<Collider>();
            if (cubeCol != null)
                Destroy(cubeCol);

            existingRenderer = previewCube.GetComponent<MeshRenderer>();
        }

        existingRenderer.gameObject.SetActive(true);
        existingRenderer.enabled = true;
        ghostVisualChild = existingRenderer.transform;
        ghostVisualChild.localScale = new Vector3(ghostWallWidth, ghostWallHeight, ghostWallThickness);
        ghostVisualChild.localPosition = new Vector3(0f, ghostWallHeight * 0.5f, 0f);

        if (ghostMaterialOverride != null)
        {
            existingRenderer.sharedMaterial = ghostMaterialOverride;
            ghostVisualsInitialized = true;
            return;
        }

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null)
            unlitShader = Shader.Find("Unlit/Color");

        if (unlitShader != null)
        {
            Material ghostMat = new Material(unlitShader);
            Color cyanColor = new Color(0.0f, 0.9f, 1.0f, 1.0f);
            if (ghostMat.HasProperty("_BaseColor"))
                ghostMat.SetColor("_BaseColor", cyanColor);
            else if (ghostMat.HasProperty("_Color"))
                ghostMat.SetColor("_Color", cyanColor);

            existingRenderer.sharedMaterial = ghostMat;
        }

        ghostVisualsInitialized = true;
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (slotLoadout != null)
        {
            slotLoadout.HandleNumberKeySelection(Keyboard.current);
        }

        ResolveLocalSceneReferences();
        EnsureGhostPreviewVisuals();

        if (slotLoadout != null)
        {
            UpdateEquippedSpellLabel(slotLoadout.ActiveSpell);
        }

        if (playerHealth != null && playerHealth.IsDead.Value)
        {
            ClearTargetHighlight();
            if (placementGhost != null)
                placementGhost.SetActive(false);
            return;
        }

        if (!IsIceWallSelected)
        {
            ClearTargetHighlight();
            if (placementGhost != null)
                placementGhost.SetActive(false);
            return;
        }

        if (ghostSuppressedUntilNextAim && Time.time >= nextLocalCastTime)
        {
            Camera cam = GetActiveAimCamera();
            if (cam != null)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                RaycastHit[] hits = Physics.RaycastAll(ray, maxPlaceDistance, placementSurfaceMask, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                foreach (RaycastHit hit in hits)
                {
                    if (IsOwnPlayerCollider(hit.collider) || IsWallOrArenaWall(hit.collider))
                        continue;
                    if (placementGhost != null && hit.collider.transform.IsChildOf(placementGhost.transform))
                        continue;

                    Vector3 currentGroundPoint = SnapToFloor(hit.point);
                    if (Vector3.Distance(currentGroundPoint, lastPlacedAimPoint) > 0.5f)
                    {
                        ghostSuppressedUntilNextAim = false;
                    }
                    break;
                }
            }
            else
            {
                ghostSuppressedUntilNextAim = false;
            }
        }

        UpdateAimTargetAndVisuals();

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (targetedWall != null)
            {
                RequestShatterWallServerRpc(targetedWall.NetworkObjectId);
            }
            else if (Time.time >= nextLocalCastTime)
            {
                TryPlaceIceWall();
            }
        }
    }

    private bool IsOwnPlayerCollider(Collider col)
    {
        return col != null && col.transform.root == transform.root;
    }

    private bool IsWallOrArenaWall(Collider col)
    {
        if (col == null)
            return false;
        if (col.GetComponentInParent<IceWall>() != null)
            return true;
        string n = col.gameObject.name.ToLowerInvariant();
        return n.Contains("wall");
    }

    private Vector3 SnapToFloor(Vector3 candidatePoint)
    {
        Vector3 snapped = candidatePoint;
        snapped.y = floorY;
        return snapped;
    }

    private void UpdateAimTargetAndVisuals()
    {
        Camera cam = GetActiveAimCamera();
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        IceWall foundWall = null;
        RaycastHit[] wallHits = Physics.RaycastAll(ray, maxShatterDistance, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(wallHits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in wallHits)
        {
            if (IsOwnPlayerCollider(hit.collider))
                continue;

            IceWall wall = hit.collider.GetComponentInParent<IceWall>();
            if (wall != null)
            {
                foundWall = wall;
                break;
            }

            if (placementGhost != null && hit.collider.transform.IsChildOf(placementGhost.transform))
                continue;

            break;
        }

        SetTargetedWall(foundWall);

        if (targetedWall != null)
        {
            if (placementGhost != null)
                placementGhost.SetActive(false);
            SetShatterPromptVisible(true);
            return;
        }

        SetShatterPromptVisible(false);

        if (ghostSuppressedUntilNextAim)
        {
            if (placementGhost != null && placementGhost.activeSelf)
                placementGhost.SetActive(false);
            return;
        }

        RaycastHit[] groundHits = Physics.RaycastAll(ray, maxPlaceDistance, placementSurfaceMask, QueryTriggerInteraction.Ignore);
        Array.Sort(groundHits, (a, b) => a.distance.CompareTo(b.distance));

        bool placedGhost = false;
        foreach (RaycastHit groundHit in groundHits)
        {
            if (IsOwnPlayerCollider(groundHit.collider))
                continue;
            if (IsWallOrArenaWall(groundHit.collider))
                continue;
            if (placementGhost != null && groundHit.collider.transform.IsChildOf(placementGhost.transform))
                continue;

            Vector3 snappedPoint = SnapToFloor(groundHit.point);

            Vector3 flatForward = transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
                flatForward = Vector3.forward;
            flatForward.Normalize();

            if (placementGhost != null)
            {
                placementGhost.SetActive(true);
                if (ghostVisualChild != null)
                    ghostVisualChild.gameObject.SetActive(true);
                placementGhost.transform.position = snappedPoint;
                placementGhost.transform.rotation = Quaternion.LookRotation(flatForward);
            }

            placedGhost = true;
            break;
        }

        if (!placedGhost && placementGhost != null)
        {
            placementGhost.SetActive(false);
        }
    }

    private void SetTargetedWall(IceWall newWall)
    {
        if (targetedWall == newWall)
        {
            if (targetedWall != null)
                targetedWall.SetHighlightActive(true);
            return;
        }

        if (targetedWall != null)
        {
            targetedWall.SetHighlightActive(false);
        }

        targetedWall = newWall;

        if (targetedWall != null)
        {
            targetedWall.SetHighlightActive(true);
        }
    }

    private void ClearTargetHighlight()
    {
        if (targetedWall != null)
        {
            targetedWall.SetHighlightActive(false);
            targetedWall = null;
        }
        SetShatterPromptVisible(false);
    }

    private void SetShatterPromptVisible(bool visible)
    {
        if (shatterPromptText == null)
            return;

        if (visible)
        {
            Transform current = shatterPromptText.transform.parent;
            while (current != null && current.GetComponent<Canvas>() == null && current.name != "DeathOverlay")
            {
                if (!current.gameObject.activeSelf)
                    current.gameObject.SetActive(true);
                current = current.parent;
            }

            shatterPromptText.gameObject.SetActive(true);
            shatterPromptText.enabled = true;
            shatterPromptText.text = shatterPromptMessage;
        }
        else
        {
            shatterPromptText.gameObject.SetActive(false);
        }
    }

    private void TryPlaceIceWall()
    {
        if (playerMana != null && !playerMana.HasEnoughMana(manaCost))
            return;

        Camera cam = GetActiveAimCamera();
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, maxPlaceDistance, placementSurfaceMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        Vector3? placePoint = null;
        foreach (RaycastHit hit in hits)
        {
            if (IsOwnPlayerCollider(hit.collider))
                continue;
            if (IsWallOrArenaWall(hit.collider))
                continue;
            if (placementGhost != null && hit.collider.transform.IsChildOf(placementGhost.transform))
                continue;

            placePoint = SnapToFloor(hit.point);
            break;
        }

        if (!placePoint.HasValue)
            return;

        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f)
            flatForward = Vector3.forward;
        flatForward.Normalize();

        nextLocalCastTime = Time.time + cooldown;
        lastPlacedAimPoint = placePoint.Value;
        ghostSuppressedUntilNextAim = true;
        if (placementGhost != null)
        {
            placementGhost.SetActive(false);
        }

        PlaceIceWallServerRpc(placePoint.Value, flatForward);
    }

    [ServerRpc]
    private void PlaceIceWallServerRpc(Vector3 requestedPoint, Vector3 flatForward, ServerRpcParams rpcParams = default)
    {
        if (iceWallPrefab == null)
            return;

        if (playerHealth != null && playerHealth.IsDead.Value)
            return;

        if (Time.time - lastServerCastTime < cooldown)
            return;

        Vector3 toPoint = requestedPoint - transform.position;
        if (toPoint.magnitude > maxPlaceDistance + 4f)
            return;

        if (playerMana != null && !playerMana.TrySpendMana(manaCost))
            return;

        lastServerCastTime = Time.time;

        Vector3 snappedPoint = SnapToFloor(requestedPoint);

        if (flatForward.sqrMagnitude < 0.001f)
            flatForward = transform.forward;
        flatForward.y = 0f;
        flatForward.Normalize();

        NetworkObject wallObj = Instantiate(iceWallPrefab, snappedPoint, Quaternion.LookRotation(flatForward));
        IceWall wall = wallObj.GetComponent<IceWall>();
        if (wall != null)
        {
            wall.Initialize(rpcParams.Receive.SenderClientId, snappedPoint);
        }

        wallObj.Spawn(true);
    }

    [ServerRpc]
    private void RequestShatterWallServerRpc(ulong wallNetworkObjectId)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(wallNetworkObjectId, out NetworkObject netObj))
            return;

        IceWall wall = netObj.GetComponent<IceWall>();
        if (wall != null)
        {
            wall.ShatterServer();
        }
    }
}