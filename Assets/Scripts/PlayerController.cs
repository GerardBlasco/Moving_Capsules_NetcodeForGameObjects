using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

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
    private Coroutine knockbackCoroutine;

    bool isGrounded;

    [Header("Ground Detection")]

    [SerializeField]
    private LayerMask groundLayers = ~0;

    [SerializeField]
    private float groundCheckOffset = 0.6f;

    [SerializeField]
    private float groundCheckDistance = 0.5f;

    private MovingSurface currentMovingSurface;

    private Vector3 surfaceVelocity;

    private Vector3 airborneSurfaceVelocity;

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

    private NetworkVariable<bool> hasFinishedRace =
    new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public bool HasFinishedRace =>
        hasFinishedRace.Value;

    public bool IsSpectating =>
    IsEliminated || HasFinishedRace;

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
            SelectSpawnPoint();

        } else
        {
            rb.isKinematic = true;
        }

        if (playerCamera != null)
        {
            playerCamera.SetActive(IsOwner);
        }

        playerYaw = transform.eulerAngles.y;

        // AÑADIR AL ENTRAR A JUEGO!!!
        //if (IsOwner)
        //{
        //    Cursor.lockState = CursorLockMode.Locked;
        //    Cursor.visible = false;
        //}
    }

    void Update()
    {
        // REGLA DE ORO DE NETCODE: SOlo el cliente due�o (IsOwner) lee sus propias entradas de teclado
        if (!IsOwner) return;

        if (!GameState.InputsAllowed()) return;

        HandleMouseLook();

        if (IsSpectating || IsWaitingForMatch) return;

        // 1. Lectura del input local en el cliente due�o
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
        // REGLA DE ORO DE NETCODE: Solo el server calcula y aplica cambios de f�sicas autoritativas
        if (!IsServer || !IsSpawned) return;

        if (IsSpectating || IsWaitingForMatch) return;

        UpdateGroundDetection();

        Quaternion targetRotation =
            Quaternion.Euler(0f, playerYaw, 0f);

        rb.MoveRotation(targetRotation);

        Vector3 localDirection = new Vector3(
            inputVector.x,
            0f,
            inputVector.y
        );

        Vector3 moveDirection =
            targetRotation * localDirection;

        Vector3 targetVelocity =
            moveDirection * speed;

        // Velocidad adicional del viento.
        Vector3 windVelocity = Vector3.zero;

        if (WindController.Instance != null)
        {
            windVelocity =
                WindController.Instance.WindVelocity;
        }

        // Velocidad adicional de la superficie.
        Vector3 platformVelocity = isGrounded
            ? surfaceVelocity
            : airborneSurfaceVelocity;

        if (!onKnockback)
        {
            Vector3 finalVelocity =
                targetVelocity +
                windVelocity +
                platformVelocity;

            float verticalVelocity = rb.linearVelocity.y;

            if (isGrounded && currentMovingSurface != null && verticalVelocity <= 0f)
            {
                verticalVelocity = surfaceVelocity.y;
            }

            rb.linearVelocity = new Vector3(
                finalVelocity.x,
                verticalVelocity,
                finalVelocity.z
            );
        }
        else
        {
            if (WindController.Instance != null)
            {
                rb.AddForce(
                    WindController.Instance.WindAcceleration,
                    ForceMode.Acceleration
                );
            }
        }

        // Salto.
        if (tryiedToJump && isGrounded)
        {
            airborneSurfaceVelocity = surfaceVelocity;
            airborneSurfaceVelocity.y = 0f;

            rb.AddForce(
                Vector3.up * jumpForce,
                ForceMode.Impulse
            );

            isGrounded = false;
            currentMovingSurface = null;

            InvokeSoundClientRpc();
        }

        tryiedToJump = false;

        if (tryiedToThrowItem)
        {
            tryiedToThrowItem = false;
            StartCoroutine(DynamicThrow());
        }
    }

    /// <summary>
    /// Detecta el suelo y calcula la velocidad
    /// de la superficie sobre la que est� el jugador.
    /// </summary>
    private void UpdateGroundDetection()
    {
        bool wasGrounded = isGrounded;

        Vector3 previousSurfaceVelocity =
            surfaceVelocity;

        currentMovingSurface = null;
        surfaceVelocity = Vector3.zero;

        Vector3 raycastPoint =
            rb.position -
            Vector3.up * groundCheckOffset;

        isGrounded = Physics.Raycast(
            raycastPoint,
            Vector3.down,
            out RaycastHit hit,
            groundCheckDistance,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );

        Debug.DrawRay(
            raycastPoint,
            Vector3.down * groundCheckDistance,
            isGrounded ? Color.green : Color.red
        );

        if (isGrounded)
        {
            currentMovingSurface =
                hit.collider
                    .GetComponentInParent<MovingSurface>();

            if (currentMovingSurface != null &&
                currentMovingSurface.IsSpawned)
            {
                surfaceVelocity =
                    currentMovingSurface.GetVelocityAtPoint(
                        hit.point
                    );
            }

            airborneSurfaceVelocity = Vector3.zero;
        }
        else if (wasGrounded)
        {
            // Conservamos la velocidad horizontal
            // al abandonar una plataforma.
            airborneSurfaceVelocity =
                previousSurfaceVelocity;

            airborneSurfaceVelocity.y = 0f;
        }
    }

    // El server recibe la direcci�n pedida por el cliente
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitInputServerRpc(Vector2 input, float yaw)
    {
        if (IsSpectating || IsWaitingForMatch) return;
            
        inputVector = Vector2.ClampMagnitude(input, 1f);
        playerYaw = yaw;
    }

    // El server recibe la peticion de salto pedida por el cliente
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitJumpServerRpc()
    {
        if (IsSpectating || IsWaitingForMatch) return;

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
        if (IsSpectating || IsWaitingForMatch) return;

        preparingToThrow = value;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void InvokeSoundClientRpc()
    {
        audioSource.Play();
    }

    public void AddKnockback(Vector3 knockback, float knockbackDuration)
    {
        if (!IsServer || !IsSpawned) return;

        if (IsSpectating || IsWaitingForMatch)
            return;

        if (knockbackCoroutine != null)
        {
            StopCoroutine(knockbackCoroutine);
        }

        onKnockback = true;

        rb.linearVelocity = Vector3.zero;

        rb.AddForce(
            knockback,
            ForceMode.Impulse
        );

        knockbackCoroutine = StartCoroutine(
            KnockbackTimer(knockbackDuration)
        );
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
        knockbackCoroutine = null;
    }

    /// <summary>
    /// Cancela el knockback actual y devuelve
    /// el control del movimiento al jugador.
    /// </summary>
    public void ResetKnockback()
    {
        if (!IsServer) return;

        if (knockbackCoroutine != null)
        {
            StopCoroutine(knockbackCoroutine);
            knockbackCoroutine = null;
        }

        onKnockback = false;

        currentMovingSurface = null;

        surfaceVelocity = Vector3.zero;

        airborneSurfaceVelocity = Vector3.zero;

        isGrounded = false;
    }

    public void SelectSpawnPoint()
    {
        List<PlayerSpawn> spawnPoints = FindObjectsByType<PlayerSpawn>(FindObjectsSortMode.InstanceID).ToList();

        foreach (PlayerSpawn spawn in spawnPoints)
        {
            if (!spawn.IsOccupied())
            {
                spawn.SetAsOccupied(transform);
                return;
            }
        }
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
        if (IsSpectating || IsWaitingForMatch) return;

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

        // Rotaci�n horizontal.
        playerYaw += mouseDelta.x * mouseSensitivity;
        playerYaw = Mathf.Repeat(playerYaw, 360f);

        // Rotaci�n vertical.
        cameraPitch -= mouseDelta.y * mouseSensitivity;

        cameraPitch = Mathf.Clamp(
            cameraPitch,
            minPitch,
            maxPitch
        );

        if (IsSpectating || IsWaitingForMatch)
        {
            // La c�mara gira independientemente del cuerpo.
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
            // El cuerpo controla la rotaci�n horizontal.
            cameraPivot.localRotation = Quaternion.Euler(
                cameraPitch,
                0f,
                0f
            );
        }
    }

    /// <summary>
    /// Retira al jugador de la competici�n y lo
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

        // Impedimos que otras fuerzas f�sicas lo desplacen.
        rb.isKinematic = true;

        Debug.Log($"Player {OwnerClientId} eliminado.");
    }

    /// <summary>
    /// Finaliza la participaci�n del jugador
    /// y lo traslada a la zona de espectadores.
    /// </summary>
    public void CompleteRace(Vector3 spectatorPosition)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (IsSpectating)
            return;

        hasFinishedRace.Value = true;

        inputVector = Vector2.zero;

        tryiedToJump = false;
        tryiedToGrabItem = false;
        tryiedToThrowItem = false;
        preparingToThrow = false;

        StopAllCoroutines();

        ResetKnockback();

        if (grabbable != null)
        {
            grabbable.StopShakeClientRpc();

            grabbable.DropObject();

            grabbable = null;
        }

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        rb.position = spectatorPosition;

        Unity.Netcode.Components.NetworkTransform
            networkTransform =
                GetComponent<
                    Unity.Netcode.Components.NetworkTransform
                >();

        if (networkTransform != null)
        {
            networkTransform.Teleport(
                spectatorPosition,
                rb.rotation,
                transform.localScale
            );
        }

        rb.isKinematic = true;

        Debug.Log(
            $"Player {OwnerClientId} ha terminado la carrera."
        );
    }

    /// <summary>
    /// Comprueba si el minijuego actual permite
    /// el movimiento del jugador.
    /// </summary>
    private bool IsWaitingForMatch
    {
        get
        {
            SurvivalGameManager survivalManager =
                SurvivalGameManager.Instance;

            if (survivalManager != null)
            {
                return !survivalManager.IsSpawned ||
                       !survivalManager.MatchStarted;
            }

            RaceGameManager raceManager =
                RaceGameManager.Instance;

            if (raceManager != null)
            {
                if (!raceManager.IsSpawned)
                    return true;

                if (!raceManager.IsMovementAllowed)
                    return true;

                // El servidor impide que jugadores
                // conectados tarde participen.
                if (IsServer &&
                    !raceManager.IsParticipant(OwnerClientId))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
