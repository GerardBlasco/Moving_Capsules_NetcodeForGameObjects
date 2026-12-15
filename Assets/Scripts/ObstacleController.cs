using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona la rotación de un obstáculo y permite
/// aplicar knockback a los jugadores al impactar.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
public class ObstacleController : NetworkBehaviour
{
    #region Variables

    #region References

    private Rigidbody rb;

    #endregion

    #region Rotation Configuration

    [Header("Rotation Configuration")]

    [Tooltip("Velocidad de rotación en grados por segundo")]
    [SerializeField]
    private float speed = 50f;

    [Tooltip("Eje local sobre el que gira el obstáculo")]
    [SerializeField]
    private Vector3 rotationAxis = Vector3.up;

    [Tooltip("Invierte el sentido de rotación")]
    [SerializeField]
    private bool reverseRotation = false;

    #endregion

    #region Knockback Configuration

    [Header("Knockback Configuration")]

    [SerializeField]
    private bool applyKnockback = false;

    [SerializeField, Min(0f)]
    private float knockbackForce = 10f;

    [SerializeField, Min(0f)]
    private float verticalForce = 2f;

    [SerializeField, Min(0f)]
    private float knockbackDuration = 0.8f;

    [SerializeField, Min(0f)]
    private float hitCooldown = 1f;

    private readonly Dictionary<ulong, float>
        nextHitTimes = new();

    #endregion

    #region Match Configuration

    [Header("Match Configuration")]

    [Tooltip("Espera a que comience la carrera")]
    [SerializeField]
    private bool waitForRaceStart = false;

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

        nextHitTimes.Clear();
    }

    public override void OnNetworkDespawn()
    {
        nextHitTimes.Clear();

        base.OnNetworkDespawn();
    }

    #endregion

    #region Rotation

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned) return;

        if (!CanOperate()) return;

        float direction = reverseRotation ? -1f : 1f;

        float rotationAmount =
            speed * direction * Time.fixedDeltaTime;

        Quaternion deltaRotation = Quaternion.AngleAxis(
            rotationAmount,
            rotationAxis.normalized
        );

        rb.MoveRotation(
            rb.rotation * deltaRotation
        );
    }

    #endregion

    #region Collision Detection

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer || !IsSpawned) return;

        if (!applyKnockback) return;

        if (!CanOperate()) return;

        PlayerController player =
            collision.collider
                .GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated)
            return;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager != null &&
            !raceManager.IsParticipant(player.OwnerClientId))
        {
            return;
        }

        ulong clientId = player.OwnerClientId;

        if (nextHitTimes.TryGetValue(
            clientId,
            out float nextHitTime))
        {
            if (Time.time < nextHitTime)
                return;
        }

        ContactPoint contact = collision.GetContact(0);

        Vector3 worldRotationAxis =
            rb.rotation * rotationAxis.normalized;

        float direction = reverseRotation ? -1f : 1f;

        Vector3 angularVelocity =
            worldRotationAxis *
            speed *
            Mathf.Deg2Rad *
            direction;

        Vector3 contactOffset =
            contact.point - rb.worldCenterOfMass;

        // Dirección en la que se desplaza la barra
        // en el punto de impacto.
        Vector3 knockbackDirection = Vector3.Cross(
            angularVelocity,
            contactOffset
        );

        knockbackDirection.y = 0f;

        if (knockbackDirection.sqrMagnitude < 0.001f)
        {
            knockbackDirection =
                player.transform.position -
                transform.position;

            knockbackDirection.y = 0f;
        }

        knockbackDirection.Normalize();

        Vector3 knockback =
            knockbackDirection * knockbackForce +
            Vector3.up * verticalForce;

        player.AddKnockback(
            knockback,
            knockbackDuration
        );

        nextHitTimes[clientId] =
            Time.time + hitCooldown;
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
}