using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Detecta los jugadores que caen al vacío
/// y solicita su eliminación al servidor.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class EliminationZone : MonoBehaviour
{
    #region Initialization

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    #endregion

    #region Elimination Detection

    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        SurvivalGameManager gameManager =
            SurvivalGameManager.Instance;

        if (gameManager == null ||
            !gameManager.IsSpawned)
        {
            return;
        }

        PlayerController player =
            other.GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated)
            return;

        gameManager.EliminatePlayer(player);
    }

    #endregion

    #region Debug

    private void OnDrawGizmos()
    {
        BoxCollider area = GetComponent<BoxCollider>();

        if (area == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(1f, 0f, 0f, 0.15f);

        Gizmos.DrawCube(area.center, area.size);

        Gizmos.color = Color.red;

        Gizmos.DrawWireCube(area.center, area.size);

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}