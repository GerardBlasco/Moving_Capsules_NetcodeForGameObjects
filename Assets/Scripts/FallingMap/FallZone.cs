using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Detecta jugadores que caen fuera de los límites
/// del mapa y solicita su reaparición.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class FallZone : MonoBehaviour
{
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

        PlayerRespawn playerRespawn =
            other.GetComponentInParent<PlayerRespawn>();

        if (playerRespawn == null) return;

        if (!playerRespawn.IsSpawned) return;

        playerRespawn.Respawn();
    }

    #endregion

    #region Gizmos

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