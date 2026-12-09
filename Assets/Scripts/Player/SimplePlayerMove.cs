using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class SimplePlayerMove : NetworkBehaviour
{
    [Header("Movement & Jump")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float jumpSpeed = 7.5f;
    [SerializeField] private float gravity = -20f;

    [Header("First-Person Camera")]
    [SerializeField] private float eyeHeight = 1.6f;
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float maxPitchAngle = 85f;

    private CharacterController controller;
    private PlayerHealth playerHealth;
    private Transform cameraTransform;

    private float verticalVelocity;
    private float pitch;
    private Vector2 currentMoveInput;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
            return;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            cameraTransform = mainCam.transform;
            cameraTransform.SetParent(transform);
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraTransform.localRotation = Quaternion.identity;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            if (cameraTransform != null && cameraTransform.parent == transform)
            {
                cameraTransform.SetParent(null);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Update()
    {
        bool isDead = playerHealth != null && playerHealth.IsDead.Value;

        if (IsOwner)
        {
            HandleCursorToggle();

            if (!isDead)
            {
                HandleOwnerLook();
                HandleOwnerMovementAndJump();
            }
            else if (IsServer)
            {
                currentMoveInput = Vector2.zero;
            }
        }

        if (IsServer)
        {
            if (isDead)
            {
                currentMoveInput = Vector2.zero;
                verticalVelocity = 0f;
            }
            else
            {
                ApplyServerMovement(currentMoveInput);
            }
        }
    }

    private void HandleCursorToggle()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            bool unlock = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = unlock ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlock;
        }
    }

    private void HandleOwnerLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = 0f;
        float mouseY = 0f;

        if (Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            mouseX = delta.x * mouseSensitivity;
            mouseY = delta.y * mouseSensitivity;
        }

        if (Mathf.Abs(mouseX) > 0.0001f)
        {
            transform.Rotate(Vector3.up * mouseX);
            if (!IsServer)
            {
                SubmitYawServerRpc(mouseX);
            }
        }

        if (cameraTransform != null)
        {
            pitch = Mathf.Clamp(pitch - mouseY, -maxPitchAngle, maxPitchAngle);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void HandleOwnerMovementAndJump()
    {
        var kb = Keyboard.current;
        float x = 0f;
        float z = 0f;

        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
        }

        Vector2 moveInput = new Vector2(x, z);
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        if (IsServer)
        {
            currentMoveInput = moveInput;
        }
        else
        {
            SubmitMoveInputServerRpc(moveInput);
        }

        if (kb != null && kb.spaceKey.wasPressedThisFrame && controller.isGrounded)
        {
            if (IsServer)
            {
                ApplyJumpOnServer();
            }
            else
            {
                RequestJumpServerRpc();
            }
        }
    }

    [ServerRpc]
    private void SubmitYawServerRpc(float yawDelta)
    {
        transform.Rotate(Vector3.up * yawDelta);
    }

    [ServerRpc]
    private void SubmitMoveInputServerRpc(Vector2 input)
    {
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        currentMoveInput = input;
    }

    [ServerRpc]
    private void RequestJumpServerRpc()
    {
        ApplyJumpOnServer();
    }

    private void ApplyJumpOnServer()
    {
        if (controller != null && controller.isGrounded)
        {
            verticalVelocity = jumpSpeed;
        }
    }

    private void ApplyServerMovement(Vector2 input)
    {
        if (controller == null || !controller.enabled)
            return;

        Vector3 horizontalMove = (transform.right * input.x + transform.forward * input.y) * moveSpeed;

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity = horizontalMove;
        finalVelocity.y = verticalVelocity;

        controller.Move(finalVelocity * Time.deltaTime);
    }
}