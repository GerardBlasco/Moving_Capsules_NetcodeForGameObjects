using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona la aparición inicial de los jugadores
/// y la asignación de posiciones libres.
/// </summary>
public class SpawnManager : MonoBehaviour
{
    #region Variables

    [Header("References")]

    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private SpawnZone initialSpawnZone;

    [Header("Spawn Configuration")]

    [SerializeField, Range(1, 12)]
    private int maxPlayers = 12;

    [Tooltip("Distancia mínima entre posiciones iniciales")]
    [SerializeField, Min(0f)]
    private float minPlayerDistance = 2f;

    [Tooltip("Número máximo de intentos para encontrar una posición libre")]
    [SerializeField, Min(1)]
    private int maxSpawnAttempts = 100;

    /// <summary>
    /// Posiciones reservadas para los jugadores conectados.
    /// </summary>
    private readonly Dictionary<ulong, Vector3> reservedPositions =
        new Dictionary<ulong, Vector3>();

    #endregion

    #region Initialization

    private void Awake()
    {
        if (networkManager == null)
        {
            networkManager = NetworkManager.Singleton;
        }
    }

    private void Start()
    {
        if (networkManager == null || initialSpawnZone == null)
        {
            Debug.LogError("SpawnManager: Faltan referencias.");
            return;
        }

        networkManager.NetworkConfig.ConnectionApproval = true;

        networkManager.ConnectionApprovalCallback +=
            ApproveConnection;

        networkManager.OnClientDisconnectCallback +=
            OnClientDisconnected;

        networkManager.OnServerStopped +=
            OnServerStopped;
    }

    private void OnDestroy()
    {
        if (networkManager == null) return;

        networkManager.ConnectionApprovalCallback -=
            ApproveConnection;

        networkManager.OnClientDisconnectCallback -=
            OnClientDisconnected;

        networkManager.OnServerStopped -=
            OnServerStopped;
    }

    #endregion

    #region Connection Approval

    /// <summary>
    /// Comprueba si un jugador puede entrar en la partida
    /// y establece su posición inicial.
    /// </summary>
    private void ApproveConnection(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        response.Pending = false;

        // Comprobamos el límite de jugadores.
        if (reservedPositions.Count >= maxPlayers)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Reason = "La partida está llena.";

            return;
        }

        // Buscamos una posición de aparición válida.
        if (!TryGetSpawnPosition(out Vector3 spawnPosition))
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Reason = "No hay posiciones de aparición libres.";

            return;
        }

        // Reservamos la posición para este jugador.
        reservedPositions[request.ClientNetworkId] =
            spawnPosition;

        response.Approved = true;
        response.CreatePlayerObject = true;

        response.Position = spawnPosition;
        response.Rotation = Quaternion.identity;
    }

    #endregion

    #region Spawn Position

    /// <summary>
    /// Busca una posición aleatoria que respete
    /// la distancia mínima entre jugadores.
    /// </summary>
    private bool TryGetSpawnPosition(out Vector3 position)
    {
        for (int i = 0; i < maxSpawnAttempts; i++)
        {
            Vector3 candidate =
                initialSpawnZone.GetRandomSpawnPosition();

            if (!IsPositionAvailable(candidate))
                continue;

            position = candidate;
            return true;
        }

        position = Vector3.zero;
        return false;
    }

    /// <summary>
    /// Comprueba si una posición está suficientemente
    /// alejada de las posiciones ya reservadas.
    /// </summary>
    private bool IsPositionAvailable(Vector3 position)
    {
        foreach (Vector3 reservedPosition in reservedPositions.Values)
        {
            Vector3 difference = position - reservedPosition;

            difference.y = 0f;

            if (difference.sqrMagnitude <
                minPlayerDistance * minPlayerDistance)
            {
                return false;
            }
        }

        // Comprobamos también las posiciones actuales
        // de los jugadores que ya existen.
        foreach (NetworkClient client in
                 networkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            Vector3 difference =
                position - client.PlayerObject.transform.position;

            difference.y = 0f;

            if (difference.sqrMagnitude <
                minPlayerDistance * minPlayerDistance)
            {
                return false;
            }
        }

        return true;
    }

    #endregion

    #region Connection Management

    /// <summary>
    /// Libera la posición reservada al desconectarse un jugador.
    /// </summary>
    private void OnClientDisconnected(ulong clientId)
    {
        reservedPositions.Remove(clientId);
    }

    /// <summary>
    /// Limpia las posiciones al cerrar el servidor.
    /// </summary>
    private void OnServerStopped(bool wasHost)
    {
        reservedPositions.Clear();
    }

    #endregion
}