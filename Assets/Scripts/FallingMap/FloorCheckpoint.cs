using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Detecta la llegada de los jugadores a un piso
/// y actualiza su checkpoint.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class FloorCheckpoint : MonoBehaviour
{
    #region Variables

    [Header("Floor Configuration")]

    [Tooltip("Número identificador del piso")]
    [SerializeField, Min(1)] private int floorIndex = 1;

    [Tooltip("Zona de reaparición correspondiente al piso")]
    [SerializeField] private SpawnZone respawnZone;

    #endregion

    #region Initialization

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    #endregion

    #region Detection

    private void OnTriggerEnter(Collider other)
    {
        RegisterPlayer(other);
    }

    private void OnTriggerStay(Collider other)
    {
        RegisterPlayer(other);
    }

    /// <summary>
    /// Registra el checkpoint del jugador en el servidor.
    /// </summary>
    private void RegisterPlayer(Collider other)
    {
        if (NetworkManager.Singleton == null) return;

        if (!NetworkManager.Singleton.IsServer) return;

        PlayerRespawn playerRespawn =
            other.GetComponentInParent<PlayerRespawn>();

        if (playerRespawn == null) return;

        if (!playerRespawn.IsSpawned) return;

        playerRespawn.SetCheckpoint(
            floorIndex,
            respawnZone
        );
    }

    #endregion

    #region Gizmos

    private void OnDrawGizmos()
    {
        BoxCollider area = GetComponent<BoxCollider>();

        if (area == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(0f, 0.5f, 1f, 0.12f);
        Gizmos.DrawCube(area.center, area.size);

        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(area.center, area.size);

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}