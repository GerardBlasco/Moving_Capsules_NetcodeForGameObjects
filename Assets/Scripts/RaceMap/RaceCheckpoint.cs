using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Registra el progreso individual de los jugadores
/// al atravesar un checkpoint de la carrera.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RaceCheckpoint : MonoBehaviour
{
    #region Configuration

    [Header("Checkpoint Configuration")]

    [Tooltip("Número del checkpoint dentro del recorrido")]
    [SerializeField, Min(1)]
    private int checkpointIndex = 1;

    [Tooltip("Zona donde reaparecerá el jugador")]
    [SerializeField]
    private SpawnZone respawnZone;

    [Header("Debug")]

    [SerializeField]
    private bool showGizmos = true;

    #endregion

    #region Initialization

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    #endregion

    #region Checkpoint Detection

    private void OnTriggerEnter(Collider other)
    {
        RegisterCheckpoint(other);
    }

    private void OnTriggerStay(Collider other)
    {
        RegisterCheckpoint(other);
    }

    private void RegisterCheckpoint(Collider other)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        RaceGameManager gameManager =
            RaceGameManager.Instance;

        if (gameManager == null ||
            !gameManager.IsSpawned ||
            !gameManager.IsRacing)
        {
            return;
        }

        PlayerRespawn playerRespawn =
            other.GetComponentInParent<PlayerRespawn>();

        if (playerRespawn == null ||
            !playerRespawn.IsSpawned)
        {
            return;
        }

        if (!gameManager.IsParticipant(
            playerRespawn.OwnerClientId))
        {
            return;
        }

        PlayerController player =
            playerRespawn.GetComponent<PlayerController>();

        if (player == null || player.IsEliminated)
            return;

        if (respawnZone == null)
            return;

        // Solo permitimos desbloquear el siguiente
        // checkpoint del recorrido.
        if (checkpointIndex != playerRespawn.CurrentFloor)
            return;

        // El índice interno 1 representa la salida.
        playerRespawn.SetCheckpoint(
            checkpointIndex + 1,
            respawnZone
        );

        Debug.Log(
            $"Player {playerRespawn.OwnerClientId} " +
            $"ha alcanzado el checkpoint {checkpointIndex}."
        );
    }

    #endregion

    #region Debug

    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        BoxCollider area = GetComponent<BoxCollider>();

        if (area == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(0f, 0f, 1f, 0.15f);

        Gizmos.DrawCube(area.center, area.size);

        Gizmos.color = Color.blue;

        Gizmos.DrawWireCube(area.center, area.size);

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}