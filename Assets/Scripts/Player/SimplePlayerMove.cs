using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class SimplePlayerMove : NetworkBehaviour
{
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float cameraHeight = 1.6f;
    [SerializeField] private float cameraDistance = 4.5f;

    private CharacterController controller;
    private float verticalVelocity;
    private Vector2 currentInput;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
            return;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.SetParent(transform);
            mainCam.transform.localPosition = new Vector3(0f, cameraHeight, -cameraDistance);
            mainCam.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
        }
    }

    private void Update()
    {
        if (IsOwner)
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

            Vector2 input = new Vector2(x, z);
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            if (IsServer)
            {
                currentInput = input;
            }
            else
            {
                SubmitMoveInputServerRpc(input);
            }
        }

        if (IsServer)
        {
            ApplyServerMovement(currentInput);
        }
    }

    [ServerRpc]
    private void SubmitMoveInputServerRpc(Vector2 input)
    {
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        currentInput = input;
    }

    private void ApplyServerMovement(Vector2 input)
    {
        Vector3 move = new Vector3(input.x, 0f, input.y);

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move * moveSpeed;
        velocity.y = verticalVelocity;

        controller.Move(velocity * Time.deltaTime);
    }
}