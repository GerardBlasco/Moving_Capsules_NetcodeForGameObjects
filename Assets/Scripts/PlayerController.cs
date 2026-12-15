using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : NetworkBehaviour
{
    private float speed = 5f;

    private float jumpForce = 5f;

    private Vector2 inputVector;

    private bool tryiedToJump;

    private bool tryiedToGrabItem;
    private bool tryiedToThrowItem;
    private bool preparingToThrow;

    [SerializeField] private float minThrowPower = 1f;
    [SerializeField] private float maxThrowPower = 20f;
    private float throwPowerChargeSpeed = 10f;

    private Rigidbody rb;

    private AudioSource audioSource;

    private bool onKnockback;

    bool isGrounded;

    NetworkGrabbable grabbable;

    [SerializeField] Transform grabbablePivot;

    [Header("Camera Settings")]

    [SerializeField] private GameObject playerCamera;

    [SerializeField] private Transform cameraPivot;

    [SerializeField] private float mouseSensitivity = 0.15f;

    [SerializeField] private float minPitch = -60f;
    [SerializeField] private float maxPitch = 60f;

    private float cameraPitch;
    private float playerYaw;

    private NetworkVariable<bool> isEliminated = new(
    false,
    NetworkVariableReadPermission.Everyone,
    NetworkVariableWritePermission.Server
);

    public bool IsEliminated => isEliminated.Value;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        audioSource = GetComponent<AudioSource>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            rb.isKinematic = false;
        } else
        {
            rb.isKinematic = true;
        }

        if (playerCamera != null)
        {
            playerCamera.SetActive(IsOwner);
        }

        playerYaw = transform.eulerAngles.y;

        if (IsOwner)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        // REGLA DE ORO DE NETCODE: SOlo el cliente dueño (IsOwner) lee sus propias entradas de teclado
        if (!IsOwner) return;

        HandleMouseLook();

        if (IsEliminated || IsWaitingForMatch) return;

        // 1. Lectura del input local en el cliente dueño
        float horizontal = 0f;
        float vertical = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vertical -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vertical += 1f;

            if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                InteractServerRpc();
            }

            SubmitThrowPreparationServerRpc(Keyboard.current.eKey.isPressed);

            if (Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                // 2. Enviar la entrada de control de salto al servidor mediante un ServerRpc
                SubmitJumpServerRpc();
            }
        }

        Vector2 input = new Vector2(horizontal, vertical).normalized;

        // 3. Enviar la entrada de control de movimiento al servidor mediante un ServerRpc
        SubmitInputServerRpc(input, playerYaw);
    }

    private void FixedUpdate()
    {
        // REGLA DE ORO DE NETCODE: Solo el server calcula y aplica cambios de físicas autoritativas
        if (!IsServer || !IsSpawned) return;

        if (IsEliminated || IsWaitingForMatch) return;

        // Control de la rotación.
        Quaternion targetRotation = Quaternion.Euler(
            0f,
            playerYaw,
            0f
        );

        rb.MoveRotation(targetRotation);

        // Control del movimiento relativo al jugador.
        Vector3 localDirection = new Vector3(
            inputVector.x,
            0f,
            inputVector.y
        );

        Vector3 moveDirection = targetRotation * localDirection;

        Vector3 targetVelocity = moveDirection * speed;

        // Obtenemos la velocidad externa producida por el viento.
        Vector3 windVelocity = Vector3.zero;

        if (WindController.Instance != null)
        {
            windVelocity = WindController.Instance.WindVelocity;
        }

        // Aplicamos movimiento si no está recibiendo knockback.
        if (!onKnockback)
        {
            Vector3 finalVelocity =
                targetVelocity + windVelocity;

            rb.linearVelocity = new Vector3(
                finalVelocity.x,
                rb.linearVelocity.y,
                finalVelocity.z
            );
        }
        else
        {
            // Durante un knockback no sobrescribimos la velocidad.
            // Aplicamos el viento como una aceleración externa.
            if (WindController.Instance != null)
            {
                rb.AddForce(
                    WindController.Instance.WindAcceleration,
                    ForceMode.Acceleration
                );
            }
        }

        // Control del estado de si el jugador esta en contacto con el suelo
        Vector3 raycastPoint = new Vector3(transform.position.x, transform.position.y - 0.6f, transform.position.z);
        
        if (Physics.Raycast(raycastPoint, transform.TransformDirection(Vector3.down), 0.5f))
        {
            Debug.DrawRay(raycastPoint, transform.TransformDirection(Vector3.down) * 0.5f, Color.yellow);
            //Debug.Log("Hit something");
            isGrounded = true;
        }
        else
        {
            Debug.DrawRay(raycastPoint, transform.TransformDirection(Vector3.down) * 0.5f, Color.yellow);
            isGrounded = false;
        }

        // Control del salto
        if (tryiedToJump && isGrounded)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            InvokeSoundClientRpc();
        }

        tryiedToJump = false;

        if (tryiedToThrowItem)
        {
            tryiedToThrowItem = false;
            StartCoroutine(DynamicThrow());
        }
    }

    // El server recibe la dirección pedida por el cliente
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitInputServerRpc(Vector2 input, float yaw)
    {
        if (IsEliminated || IsWaitingForMatch) return;
            
        inputVector = Vector2.ClampMagnitude(input, 1f);
        playerYaw = yaw;
    }

    // El server recibe la peticion de salto pedida por el cliente
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitJumpServerRpc()
    {
        if (IsEliminated || IsWaitingForMatch) return;

        tryiedToJump = true;
    }

    /*[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitGrabServerRpc()
    {
        tryiedToGrabItem = true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitThrowServerRpc()
    {
        Debug.Log("THROW RPC");
        tryiedToThrowItem = true;
    }*/

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitThrowPreparationServerRpc(bool value)
    {
        if (IsEliminated || IsWaitingForMatch) return;

        preparingToThrow = value;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void InvokeSoundClientRpc()
    {
        audioSource.Play();
    }

    public void AddKnockback(Vector3 knockback, float knockbackDuration)
    {
        if (!IsServer || IsEliminated) return;

        onKnockback = true;
        rb.linearVelocity = Vector3.zero;
        rb.AddForce(knockback, ForceMode.Impulse);
        StartCoroutine(KnockbackTimer(knockbackDuration));
    }

    public IEnumerator KnockbackTimer(float duration)
    {
        if (!isGrounded)
        {
            yield return new WaitUntil(() => isGrounded);
            yield return new WaitForSeconds(duration * 0.2f);
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }
        
        onKnockback = false;
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsServer) return;

        if (other.transform.CompareTag("Grabbable") && other.GetComponent<NetworkObject>() && tryiedToGrabItem)
        {
            tryiedToGrabItem = false;

            grabbable = other.GetComponent<NetworkGrabbable>();

            grabbable.GrabObject(GetComponent<NetworkObject>().OwnerClientId, transform, new Vector3(0, 0, 1.5f));
        }
    }

    private void ThrowGrabbable(float throwPower)
    {
        grabbable.DropObject();
        grabbable.GetRigidBody().AddForce((grabbable.transform.position - transform.position).normalized * throwPower, ForceMode.Impulse);
        grabbable = null;
    }

    public IEnumerator DynamicThrow()
    {
        //yield return new WaitUntil(() => !preparingToThrow);

        float throwPower = minThrowPower;

        grabbable.StartShakeClientRpc();

        while (preparingToThrow)
        {
            throwPower += throwPowerChargeSpeed * Time.deltaTime;
            throwPower = Mathf.Clamp(throwPower, minThrowPower, maxThrowPower);

            Debug.Log("Current throw power: " + throwPower);

            yield return null;
        }

        grabbable.StopShakeClientRpc();
        ThrowGrabbable(throwPower);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void InteractServerRpc()
    {
        if (IsEliminated || IsWaitingForMatch) return;

        if (grabbable != null)
        {
            tryiedToThrowItem = true;
        }
        else
        {
            tryiedToGrabItem = true;
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (grabbable)
        {
            grabbable.DropObject();
            grabbable.transform.position = transform.position;
        }
    }

    private void HandleMouseLook()
    {
        if (Mouse.current == null) return;
        if (cameraPivot == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        // Rotación horizontal.
        playerYaw += mouseDelta.x * mouseSensitivity;
        playerYaw = Mathf.Repeat(playerYaw, 360f);

        // Rotación vertical.
        cameraPitch -= mouseDelta.y * mouseSensitivity;

        cameraPitch = Mathf.Clamp(
            cameraPitch,
            minPitch,
            maxPitch
        );

        if (IsEliminated || IsWaitingForMatch)
        {
            // La cámara gira independientemente del cuerpo.
            float relativeYaw = Mathf.DeltaAngle(
                transform.eulerAngles.y,
                playerYaw
            );

            cameraPivot.localRotation = Quaternion.Euler(
                cameraPitch,
                relativeYaw,
                0f
            );
        }
        else
        {
            // El cuerpo controla la rotación horizontal.
            cameraPivot.localRotation = Quaternion.Euler(
                cameraPitch,
                0f,
                0f
            );
        }
    }

    /// <summary>
    /// Retira al jugador de la competición y lo
    /// teletransporta a la zona de espectadores.
    /// Solo puede ejecutarse desde el servidor.
    /// </summary>
    public void EliminatePlayer(Vector3 spectatorPosition)
    {
        if (!IsServer || !IsSpawned) return;

        if (IsEliminated) return;

        isEliminated.Value = true;

        // Limpiamos las entradas pendientes.
        inputVector = Vector2.zero;

        tryiedToJump = false;
        tryiedToGrabItem = false;
        tryiedToThrowItem = false;
        preparingToThrow = false;

        onKnockback = false;

        StopAllCoroutines();

        // Soltamos cualquier objeto que tenga agarrado.
        if (grabbable != null)
        {
            grabbable.StopShakeClientRpc();
            grabbable.DropObject();
            grabbable = null;
        }

        // Detenemos completamente al jugador.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // Teletransportamos al jugador.
        rb.position = spectatorPosition;

        Unity.Netcode.Components.NetworkTransform
            networkTransform =
                GetComponent<
                    Unity.Netcode.Components.NetworkTransform>();

        if (networkTransform != null)
        {
            networkTransform.Teleport(
                spectatorPosition,
                transform.rotation,
                transform.localScale
            );
        }

        // Impedimos que otras fuerzas físicas lo desplacen.
        rb.isKinematic = true;

        Debug.Log($"Player {OwnerClientId} eliminado.");
    }

    private bool IsWaitingForMatch
    {
        get
        {
            SurvivalGameManager gameManager =
                SurvivalGameManager.Instance;

            return gameManager != null &&
                   (!gameManager.IsSpawned ||
                    !gameManager.MatchStarted);
        }
    }
}
