using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Estados posibles del ciclo de movimiento
/// de un pistón.
/// </summary>
public enum PistonState
{
    Waiting,
    Extending,
    Extended,
    Retracting
}

/// <summary>
/// Gestiona el movimiento de un pistón y aplica
/// knockback durante su fase de extensión.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(Rigidbody))]
public class PistonController : NetworkBehaviour
{
    #region Variables

    #region References

    private Rigidbody rb;

    #endregion

    #region Movement Configuration

    [Header("Movement Configuration")]

    [Tooltip("Dirección local de extensión")]
    [SerializeField]
    private Vector3 extensionDirection = Vector3.forward;

    [Tooltip("Distancia máxima de extensión")]
    [SerializeField, Min(0.1f)]
    private float extensionDistance = 11f;

    [Tooltip("Tiempo de espera antes de extenderse")]
    [SerializeField, Min(0.01f)]
    private float waitDuration = 2f;

    [Tooltip("Tiempo que tarda en extenderse")]
    [SerializeField, Min(0.01f)]
    private float extensionDuration = 0.4f;

    [Tooltip("Tiempo que permanece extendido")]
    [SerializeField, Min(0.01f)]
    private float extendedDuration = 0.6f;

    [Tooltip("Tiempo que tarda en retraerse")]
    [SerializeField, Min(0.01f)]
    private float retractionDuration = 1.2f;

    [Tooltip("Retraso adicional antes del primer ciclo")]
    [SerializeField, Min(0f)]
    private float initialDelay = 0f;

    #endregion

    #region Knockback Configuration

    [Header("Knockback Configuration")]

    [SerializeField, Min(0f)]
    private float knockbackForce = 12f;

    [SerializeField, Min(0f)]
    private float verticalForce = 2f;

    [SerializeField, Min(0f)]
    private float knockbackDuration = 0.8f;

    // Jugadores golpeados durante la extensión actual.
    private readonly HashSet<ulong> hitPlayers = new();

    #endregion

    #region Match Configuration

    [Header("Match Configuration")]

    [SerializeField]
    private bool waitForRaceStart = true;

    #endregion

    #region Debug

    [Header("Debug")]

    [SerializeField]
    private bool showGizmos = true;

    [SerializeField]
    private bool showDebugLogs = false;

    #endregion

    #region State

    private PistonState currentState = PistonState.Waiting;

    private Vector3 retractedPosition;

    private Vector3 extendedPosition;

    private Vector3 worldExtensionDirection;

    private float stateTimer;

    private float currentWaitDuration;

    public PistonState CurrentState => currentState;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer) return;

        retractedPosition = rb.position;

        worldExtensionDirection =
            rb.rotation * extensionDirection.normalized;

        extendedPosition =
            retractedPosition +
            worldExtensionDirection * extensionDistance;

        currentState = PistonState.Waiting;

        currentWaitDuration =
            waitDuration + initialDelay;

        stateTimer = 0f;

        hitPlayers.Clear();
    }

    public override void OnNetworkDespawn()
    {
        hitPlayers.Clear();

        base.OnNetworkDespawn();
    }

    #endregion

    #region State Machine

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned) return;

        if (!CanOperate()) return;

        if (worldExtensionDirection.sqrMagnitude < 0.001f)
            return;

        stateTimer += Time.fixedDeltaTime;

        switch (currentState)
        {
            case PistonState.Waiting:
                UpdateWaiting();
                break;

            case PistonState.Extending:
                UpdateExtending();
                break;

            case PistonState.Extended:
                UpdateExtended();
                break;

            case PistonState.Retracting:
                UpdateRetracting();
                break;
        }
    }

    /// <summary>
    /// Cambia el estado actual del pistón.
    /// </summary>
    private void ChangeState(PistonState newState)
    {
        currentState = newState;

        stateTimer = 0f;

        if (newState == PistonState.Extending)
        {
            hitPlayers.Clear();
        }

        if (newState == PistonState.Waiting)
        {
            currentWaitDuration = waitDuration;
        }

        if (showDebugLogs)
        {
            Debug.Log($"{name}: {currentState}");
        }
    }

    #endregion

    #region State Updates

    private void UpdateWaiting()
    {
        if (stateTimer >= currentWaitDuration)
        {
            ChangeState(PistonState.Extending);
        }
    }

    private void UpdateExtending()
    {
        float progress = Mathf.Clamp01(
            stateTimer / extensionDuration
        );

        Vector3 nextPosition = Vector3.Lerp(
            retractedPosition,
            extendedPosition,
            progress
        );

        rb.MovePosition(nextPosition);

        // Esperamos a que el Rigidbody alcance el destino
        // antes de abandonar el estado de extensión.
        if (progress >= 1f &&
            Vector3.Distance(
                rb.position,
                extendedPosition
            ) < 0.001f)
        {
            ChangeState(PistonState.Extended);
        }
    }

    private void UpdateExtended()
    {
        if (stateTimer >= extendedDuration)
        {
            ChangeState(PistonState.Retracting);
        }
    }

    private void UpdateRetracting()
    {
        float progress = Mathf.Clamp01(
            stateTimer / retractionDuration
        );

        Vector3 nextPosition = Vector3.Lerp(
            extendedPosition,
            retractedPosition,
            progress
        );

        rb.MovePosition(nextPosition);

        if (progress >= 1f &&
            Vector3.Distance(
                rb.position,
                retractedPosition
            ) < 0.001f)
        {
            ChangeState(PistonState.Waiting);
        }
    }

    #endregion

    #region Collision Detection

    private void OnCollisionEnter(Collision collision)
    {
        TryHitPlayer(collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        TryHitPlayer(collision);
    }

    /// <summary>
    /// Aplica knockback durante la extensión.
    /// Cada jugador puede recibir un único impacto
    /// por ciclo de extensión.
    /// </summary>
    private void TryHitPlayer(Collision collision)
    {
        if (!IsServer || !IsSpawned) return;

        if (!CanOperate()) return;

        if (currentState != PistonState.Extending)
            return;

        PlayerController player =
            collision.collider
                .GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated)
            return;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager != null)
        {
            if (!raceManager.IsParticipant(
                player.OwnerClientId))
            {
                return;
            }
        }

        ulong clientId = player.OwnerClientId;

        if (hitPlayers.Contains(clientId))
            return;

        // Solo golpeamos a los jugadores que están
        // delante del pistón en su dirección de avance.
        Vector3 directionToPlayer =
            player.transform.position - rb.position;

        float alignment = Vector3.Dot(
            directionToPlayer.normalized,
            worldExtensionDirection
        );

        if (alignment <= 0f)
            return;

        Vector3 knockback =
            worldExtensionDirection * knockbackForce +
            Vector3.up * verticalForce;

        hitPlayers.Add(clientId);

        player.AddKnockback(
            knockback,
            knockbackDuration
        );

        if (showDebugLogs)
        {
            Debug.Log(
                $"{name} ha golpeado a Player {clientId}."
            );
        }
    }

    #endregion

    #region Match State

    private bool CanOperate()
    {
        if (!waitForRaceStart)
            return true;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager == null)
            return true;

        return raceManager.IsSpawned &&
               raceManager.IsRacing;
    }

    #endregion

    #region Debug

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;

        bool useRuntimePosition =
            Application.isPlaying &&
            IsSpawned &&
            IsServer;

        Vector3 origin = useRuntimePosition
            ? retractedPosition
            : transform.position;

        Vector3 direction =
            transform.TransformDirection(
                extensionDirection.normalized
            );

        Vector3 destination =
            origin + direction * extensionDistance;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(origin, 0.3f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(destination, 0.3f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origin, destination);
    }

    #endregion
}