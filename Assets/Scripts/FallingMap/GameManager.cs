using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona el estado general de la partida
/// y la clasificación de los jugadores.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class GameManager : NetworkBehaviour
{
    #region Variables

    public static GameManager Instance { get; private set; }

    /// <summary>
    /// Almacena los identificadores de los jugadores
    /// en orden de llegada.
    /// </summary>
    private NetworkList<ulong> finishOrder;

    /// <summary>
    /// Cantidad de jugadores que han terminado.
    /// </summary>
    public int FinishedPlayerCount => finishOrder.Count;

    #endregion

    #region Initialization

    private void Awake()
    {
        Instance = this;

        finishOrder = new NetworkList<ulong>(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        base.OnDestroy();
    }

    #endregion

    #region Network

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            finishOrder.Clear();
        }

        finishOrder.OnListChanged += OnFinishOrderChanged;
    }

    public override void OnNetworkDespawn()
    {
        finishOrder.OnListChanged -= OnFinishOrderChanged;

        base.OnNetworkDespawn();
    }

    #endregion

    #region Classification

    /// <summary>
    /// Registra la llegada de un jugador a la meta.
    /// Devuelve true si se ha clasificado correctamente.
    /// </summary>
    public bool RegisterFinish(ulong clientId)
    {
        if (!IsServer || !IsSpawned) return false;

        // Impedimos que un jugador se clasifique dos veces.
        if (HasFinished(clientId)) return false;

        finishOrder.Add(clientId);

        return true;
    }

    /// <summary>
    /// Comprueba si un jugador ya ha terminado.
    /// </summary>
    public bool HasFinished(ulong clientId)
    {
        return finishOrder.Contains(clientId);
    }

    /// <summary>
    /// Devuelve la posición de llegada de un jugador.
    /// Devuelve 0 si todavía no se ha clasificado.
    /// </summary>
    public int GetPlayerPosition(ulong clientId)
    {
        int index = finishOrder.IndexOf(clientId);

        return index + 1;
    }

    /// <summary>
    /// Devuelve el identificador del jugador que ocupa
    /// una determinada posición de la clasificación.
    /// </summary>
    public ulong GetPlayerAtPosition(int position)
    {
        if (position < 1 || position > finishOrder.Count)
        {
            return ulong.MaxValue;
        }

        return finishOrder[position - 1];
    }

    #endregion

    #region Classification Events

    /// <summary>
    /// Se ejecuta cuando cambia la clasificación.
    /// </summary>
    private void OnFinishOrderChanged(
        NetworkListEvent<ulong> changeEvent)
    {
        if (changeEvent.Type !=
            NetworkListEvent<ulong>.EventType.Add)
        {
            return;
        }

        ulong clientId = changeEvent.Value;

        int position = GetPlayerPosition(clientId);

        Debug.Log(
            $"Player {clientId} ha llegado en " +
            $"{position}º posición."
        );

        if (IsClient &&
            NetworkManager.LocalClientId == clientId)
        {
            Debug.Log(
                $"¡Has llegado en {position}º posición!"
            );
        }
    }

    #endregion
}