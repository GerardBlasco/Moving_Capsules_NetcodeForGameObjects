using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Detecta la llegada de los jugadores a la meta
/// y los devuelve al primer piso.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class FinishZone : MonoBehaviour
{
    #region Variables

    [Header("References")]

    [Tooltip("Zona de aparición del primer piso")]
    [SerializeField] private SpawnZone initialSpawnZone;

    [Header("Finish Configuration")]

    [SerializeField, Min(1)]
    private int requiredFloor = 10;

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
        if (NetworkManager.Singleton == null) return;

        if (!NetworkManager.Singleton.IsServer) return;

        if (GameManager.Instance == null) return;

        if (!GameManager.Instance.IsSpawned) return;

        PlayerRespawn player =
            other.GetComponentInParent<PlayerRespawn>();

        if (player == null) return;

        if (!player.IsSpawned) return;

        // Comprobamos que ha alcanzado el último piso.
        if (player.CurrentFloor != requiredFloor) return;

        if (initialSpawnZone == null)
        {
            Debug.LogError(
                "FinishZone: Falta asignar InitialSpawnZone."
            );

            return;
        }

        // Registramos al jugador en la clasificación.
        // Si ya estaba clasificado, no se añade otra vez.
        GameManager.Instance.RegisterFinish(
            player.OwnerClientId
        );

        // Devolvemos al jugador al primer piso.
        player.ReturnToStart(initialSpawnZone);
    }

    #endregion

    #region Gizmos

    private void OnDrawGizmos()
    {
        BoxCollider area = GetComponent<BoxCollider>();

        if (area == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
        Gizmos.DrawCube(area.center, area.size);

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(area.center, area.size);

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}