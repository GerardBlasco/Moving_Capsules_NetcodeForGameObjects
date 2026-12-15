using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Detecta la llegada de los participantes
/// a la meta de la carrera.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RaceFinishZone : MonoBehaviour
{
    #region Configuration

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

    #region Finish Detection

    private void OnTriggerEnter(Collider other)
    {
        TryRegisterFinish(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryRegisterFinish(other);
    }

    private void TryRegisterFinish(Collider other)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager == null ||
            !raceManager.IsSpawned)
        {
            return;
        }

        if (!raceManager.IsRacing)
            return;

        PlayerController player =
            other.GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsSpectating)
            return;

        raceManager.RegisterFinish(player);
    }

    #endregion

    #region Debug

    private void OnDrawGizmos()
    {
        if (!showGizmos)
            return;

        BoxCollider boxCollider =
            GetComponent<BoxCollider>();

        if (boxCollider == null)
            return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(
            0f,
            1f,
            0f,
            0.2f
        );

        Gizmos.DrawCube(
            boxCollider.center,
            boxCollider.size
        );

        Gizmos.color = Color.green;

        Gizmos.DrawWireCube(
            boxCollider.center,
            boxCollider.size
        );

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}