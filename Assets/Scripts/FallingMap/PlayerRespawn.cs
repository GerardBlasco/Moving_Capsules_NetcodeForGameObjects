using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

/// <summary>
/// Gestiona el progreso individual del jugador
/// y su reaparición en el último checkpoint.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
[RequireComponent(typeof(Rigidbody))]
public class PlayerRespawn : NetworkBehaviour
{
    #region Variables

    [Header("References")]

    private Rigidbody rb;
    private NetworkTransform networkTransform;

    [Header("State")]

    [SerializeField] private int currentFloor = 0;

    [SerializeField] private SpawnZone currentRespawnZone;

    public int CurrentFloor => currentFloor;

    public SpawnZone CurrentRespawnZone => currentRespawnZone;

    [Header("Respawn Configuration")]

    [Tooltip("Distancia mínima respecto a otros jugadores")]
    [SerializeField, Min(0f)]
    private float minPlayerDistance = 2f;

    [Tooltip("Intentos para encontrar una posición libre")]
    [SerializeField, Min(1)]
    private int maxRespawnAttempts = 100;

    [Tooltip("Tiempo mínimo entre reapariciones")]
    [SerializeField, Min(0f)]
    private float respawnCooldown = 0.5f;

    private float nextRespawnTime;

    #endregion

    #region Initialization

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        networkTransform =
            GetComponent<NetworkTransform>();
    }

    #endregion

    #region Checkpoint Management

    /// <summary>
    /// Actualiza el checkpoint del jugador cuando
    /// alcanza un nuevo piso.
    /// </summary>
    public void SetCheckpoint(
        int floorIndex,
        SpawnZone respawnZone)
    {
        if (!IsServer) return;

        PlayerController player = GetComponent<PlayerController>();

        if (player != null && player.IsSpectating)
        {
            return;
        }

        if (respawnZone == null) return;

        if (floorIndex < currentFloor) return;

        if (floorIndex == currentFloor &&
            currentRespawnZone == respawnZone)
        {
            return;
        }

        currentFloor = floorIndex;
        currentRespawnZone = respawnZone;

        Debug.Log(
            $"Player {OwnerClientId}: " +
            $"Checkpoint actualizado al piso {currentFloor}"
        );
    }

    #endregion

    #region Respawn

    /// <summary>
    /// Reaparece al jugador en su último checkpoint.
    /// </summary>
    /// <summary>
    /// Reaparece al jugador en su último checkpoint.
    /// </summary>
    public void Respawn()
    {
        if (!IsServer || !IsSpawned) return;

        PlayerController player = GetComponent<PlayerController>();

        if (player != null && player.IsSpectating)
        {
            return;
        }

        if (Time.time < nextRespawnTime) return;

        if (currentRespawnZone == null)
        {
            Debug.LogWarning(
                $"Player {OwnerClientId}: " +
                "No tiene una zona de respawn asignada."
            );

            return;
        }

        nextRespawnTime = Time.time + respawnCooldown;

        Vector3 respawnPosition = GetRespawnPosition();

        TeleportPlayer(respawnPosition);

        Debug.Log(
            $"Player {OwnerClientId}: " +
            $"Respawn en el piso {currentFloor}"
        );
    }

    /// <summary>
    /// Devuelve al jugador al primer piso
    /// y reinicia su checkpoint.
    /// </summary>
    public void ReturnToStart(SpawnZone initialSpawnZone)
    {
        if (!IsServer || !IsSpawned) return;

        if (initialSpawnZone == null)
        {
            Debug.LogWarning(
                "No se ha asignado la zona de retorno."
            );

            return;
        }

        // Reiniciamos directamente el checkpoint,
        // permitiendo retroceder al primer piso.
        currentFloor = 1;
        currentRespawnZone = initialSpawnZone;

        Vector3 spawnPosition = GetRespawnPosition();

        TeleportPlayer(spawnPosition);

        nextRespawnTime = Time.time + respawnCooldown;

        Debug.Log(
            $"Player {OwnerClientId} ha regresado al primer piso."
        );
    }

    #endregion

    #region Respawn Position

    /// <summary>
    /// Busca una posición aleatoria suficientemente
    /// alejada de los demás jugadores.
    /// </summary>
    private Vector3 GetRespawnPosition()
    {
        Vector3 bestPosition = Vector3.zero;

        float bestDistance = -1f;

        for (int i = 0; i < maxRespawnAttempts; i++)
        {
            Vector3 candidate =
                currentRespawnZone.GetRandomSpawnPosition();

            float distance =
                GetClosestPlayerDistance(candidate);

            if (distance >= minPlayerDistance)
            {
                return candidate;
            }

            // Guardamos la mejor alternativa disponible.
            if (distance > bestDistance)
            {
                bestDistance = distance;
                bestPosition = candidate;
            }
        }

        // Si no encontramos una posición completamente
        // libre, utilizamos la más alejada.
        return bestPosition;
    }

    /// <summary>
    /// Calcula la distancia al jugador más cercano.
    /// </summary>
    private float GetClosestPlayerDistance(Vector3 position)
    {
        float closestDistance = float.PositiveInfinity;

        foreach (NetworkClient client in
                 NetworkManager.ConnectedClientsList)
        {
            NetworkObject playerObject = client.PlayerObject;

            if (playerObject == null) continue;

            // No comprobamos la distancia con nosotros mismos.
            if (playerObject == NetworkObject) continue;

            float distance = Vector3.Distance(
                position,
                playerObject.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
            }
        }

        return closestDistance;
    }

    /// <summary>
    /// Teletransporta al jugador y sincroniza
    /// su nueva posición con todos los clientes.
    /// </summary>
    private void TeleportPlayer(Vector3 position)
    {
        PlayerController playerController =
            GetComponent<PlayerController>();

        if (playerController != null)
        {
            playerController.ResetKnockback();
        }

        Quaternion rotation = rb.rotation;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        rb.position = position;
        rb.rotation = rotation;

        networkTransform.Teleport(
            position,
            rotation,
            transform.localScale
        );
    }

    #endregion
}