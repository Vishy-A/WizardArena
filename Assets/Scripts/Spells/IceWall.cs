using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class IceWall : NetworkBehaviour
{
    [Header("Dimensions & Eruption")]
    [SerializeField] private float referencePlayerHeight = 2.0f;
    [SerializeField] private float heightMultiplier = 2.5f;
    [SerializeField] private float wallWidth = 4.0f;
    [SerializeField] private float wallThickness = 1.0f;
    [SerializeField] private float eruptDuration = 0.22f;
    [SerializeField] private float autoLifetime = 15f;

    [Header("Crowd Control")]
    [SerializeField] private float edgeKnockbackForce = 11f;
    [SerializeField] private float edgeKnockbackUpward = 2.5f;
    [SerializeField] private float detectionPadding = 0.4f;

    [Header("Visuals & Highlight")]
    [SerializeField] private Transform wallVisualRoot;
    [SerializeField] private GameObject shatterHighlightObject;

    private readonly NetworkVariable<Vector3> syncedGroundOrigin = new NetworkVariable<Vector3>(
        Vector3.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private ulong casterClientId;
    private float targetHeight;
    private Vector3 groundOrigin;
    private bool isShattering;

    public ulong CasterClientId => casterClientId;

    public void Initialize(ulong casterId, Vector3 floorPoint)
    {
        casterClientId = casterId;
        floorPoint.y = 0f;
        groundOrigin = floorPoint;
        targetHeight = Mathf.Max(0.5f, referencePlayerHeight * heightMultiplier);

        if (IsServer)
        {
            syncedGroundOrigin.Value = groundOrigin;
            transform.position = groundOrigin;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (wallVisualRoot == null)
        {
            Transform foundMesh = transform.Find("WallMesh");
            wallVisualRoot = foundMesh != null ? foundMesh : transform;
        }

        if (shatterHighlightObject == null)
        {
            Transform foundHighlight = transform.Find("ShatterHighlight");
            if (foundHighlight != null)
            {
                shatterHighlightObject = foundHighlight.gameObject;
            }
        }

        if (targetHeight <= 0f)
        {
            targetHeight = Mathf.Max(0.5f, referencePlayerHeight * heightMultiplier);
        }

        if (IsServer)
        {
            if (groundOrigin == Vector3.zero && transform.position != Vector3.zero)
            {
                Vector3 p = transform.position;
                p.y = 0f;
                groundOrigin = p;
                syncedGroundOrigin.Value = groundOrigin;
            }
            transform.position = syncedGroundOrigin.Value;
        }
        else
        {
            transform.position = syncedGroundOrigin.Value;
        }

        SetHighlightActive(false);
        ApplyWallDimensions(0.25f);

        if (IsServer)
        {
            StartCoroutine(EruptAndRunLifetime());
        }
    }

    private void LateUpdate()
    {
        if (!IsSpawned)
            return;

        Vector3 basePos = IsServer ? groundOrigin : syncedGroundOrigin.Value;
        basePos.y = 0f;
        transform.position = basePos;
    }

    public void SetHighlightActive(bool active)
    {
        if (shatterHighlightObject != null && shatterHighlightObject.activeSelf != active)
        {
            shatterHighlightObject.SetActive(active);
        }
    }

    private IEnumerator EruptAndRunLifetime()
    {
        float elapsed = 0f;

        while (elapsed < eruptDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / eruptDuration);
            float currentHeight = Mathf.Lerp(0.15f, targetHeight, t);

            ApplyWallDimensions(currentHeight);
            ResolvePlayersAroundWallServer(currentHeight, applyEdgeImpulse: true);

            yield return null;
        }

        ApplyWallDimensions(targetHeight);
        ResolvePlayersAroundWallServer(targetHeight, applyEdgeImpulse: true);

        if (autoLifetime > 0f)
        {
            yield return new WaitForSeconds(autoLifetime);
            ShatterServer();
        }
    }

    private void ApplyWallDimensions(float currentHeight)
    {
        if (wallVisualRoot == null)
            return;

        wallVisualRoot.localScale = new Vector3(wallWidth, currentHeight, wallThickness);
        wallVisualRoot.localPosition = new Vector3(0f, currentHeight * 0.5f, 0f);

        if (shatterHighlightObject != null)
        {
            shatterHighlightObject.transform.localScale = new Vector3(
                wallWidth * 1.05f,
                currentHeight * 1.03f,
                wallThickness * 1.12f
            );
            shatterHighlightObject.transform.localPosition = new Vector3(0f, currentHeight * 0.5f, 0f);
        }
    }

    private void ResolvePlayersAroundWallServer(float currentHeight, bool applyEdgeImpulse)
    {
        Vector3 boxCenter = groundOrigin + new Vector3(0f, currentHeight * 0.5f, 0f);
        Vector3 halfExtents = new Vector3(
            wallWidth * 0.5f + detectionPadding,
            currentHeight * 0.5f + detectionPadding,
            wallThickness * 0.5f + detectionPadding
        );

        Collider[] hits = Physics.OverlapBox(
            boxCenter,
            halfExtents,
            transform.rotation,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider col in hits)
        {
            NetworkObject netObj = col.GetComponentInParent<NetworkObject>();
            if (netObj == null)
                continue;

            PlayerHealth health = netObj.GetComponent<PlayerHealth>();
            if (health != null && health.IsDead.Value)
                continue;

            bool isEnemy = netObj.OwnerClientId != casterClientId;

            float liftThresholdY = groundOrigin.y + Mathf.Min(currentHeight * 0.55f, referencePlayerHeight * 0.65f);
            bool shouldLiftOntoTop = (!isEnemy && netObj.transform.position.y >= groundOrigin.y - 0.5f)
                                    || netObj.transform.position.y >= liftThresholdY;

            if (shouldLiftOntoTop)
            {
                LiftPlayerOntoTopServer(netObj.transform, currentHeight);
            }
            else if (isEnemy && applyEdgeImpulse)
            {
                KnockBackEnemyFromEdgeServer(netObj.transform, groundOrigin);
            }
        }
    }

    private void LiftPlayerOntoTopServer(Transform playerTransform, float currentHeight)
    {
        CharacterController cc = playerTransform.GetComponent<CharacterController>();
        Rigidbody rb = playerTransform.GetComponent<Rigidbody>();

        float desiredY = groundOrigin.y + currentHeight + 0.1f;
        if (playerTransform.position.y >= desiredY)
            return;

        if (cc != null)
        {
            cc.enabled = false;
            Vector3 pos = playerTransform.position;
            pos.y = desiredY;
            playerTransform.position = pos;
            cc.enabled = true;
        }
        else
        {
            Vector3 pos = playerTransform.position;
            pos.y = desiredY;
            playerTransform.position = pos;
        }

        if (rb != null && !rb.isKinematic)
        {
            Vector3 vel = rb.linearVelocity;
            if (vel.y < 0f)
            {
                vel.y = 0f;
                rb.linearVelocity = vel;
            }
        }
    }

    private void KnockBackEnemyFromEdgeServer(Transform enemyTransform, Vector3 wallBase)
    {
        Vector3 away = enemyTransform.position - wallBase;
        away.y = 0f;

        if (away.sqrMagnitude < 0.001f)
        {
            away = -transform.forward;
        }
        else
        {
            away.Normalize();
        }

        Vector3 impulse = away * edgeKnockbackForce + Vector3.up * edgeKnockbackUpward;

        Rigidbody rb = enemyTransform.GetComponent<Rigidbody>();
        CharacterController cc = enemyTransform.GetComponent<CharacterController>();

        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce(impulse, ForceMode.Impulse);
        }
        else if (cc != null && cc.enabled)
        {
            cc.Move(impulse * 0.05f);
        }
        else
        {
            enemyTransform.position += impulse * 0.05f;
        }
    }

    public void ShatterServer()
    {
        if (!IsServer || isShattering)
            return;

        isShattering = true;
        SetHighlightActive(false);

        if (NetworkObject != null && NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }
}