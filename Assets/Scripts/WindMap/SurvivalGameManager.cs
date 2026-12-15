using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

/// <summary>
/// Gestiona la competición de supervivencia,
/// las eliminaciones y la clasificación final.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class SurvivalGameManager : NetworkBehaviour
{
    #region Variables

    #region Singleton

    public static SurvivalGameManager Instance
    {
        get;
        private set;
    }

    #endregion

    #region Configuration

    [Header("References")]

    [SerializeField] private SpawnZone spectatorSpawnZone;

    [Header("Match Configuration")]

    [SerializeField, Min(1)]
    private int minimumPlayers = 2;

    [Header("Debug")]

    [SerializeField] private bool showDebugLogs = true;

    #endregion

    #region Network State

    private NetworkVariable<bool> matchStarted = new(false);

    private NetworkVariable<bool> matchFinished = new(false);

    private NetworkVariable<int> totalParticipants = new(0);

    private NetworkList<ulong> eliminationOrder;

    private NetworkVariable<ulong> winnerClientId =
        new(ulong.MaxValue);

    #endregion

    #region Server State

    private readonly HashSet<ulong> activePlayers = new();

    #endregion

    #region Properties

    public bool MatchStarted => matchStarted.Value;

    public bool MatchFinished => matchFinished.Value;

    public int TotalParticipants => totalParticipants.Value;

    public int RemainingPlayers =>
        totalParticipants.Value - eliminationOrder.Count;

    public ulong WinnerClientId => winnerClientId.Value;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        Instance = this;

        eliminationOrder = new NetworkList<ulong>(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        eliminationOrder.OnListChanged +=
            OnEliminationOrderChanged;

        matchFinished.OnValueChanged +=
            OnMatchFinishedChanged;

        if (IsServer)
        {
            NetworkManager.OnClientDisconnectCallback +=
                HandlePlayerDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        eliminationOrder.OnListChanged -=
            OnEliminationOrderChanged;

        matchFinished.OnValueChanged -=
            OnMatchFinishedChanged;

        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -=
                HandlePlayerDisconnected;
        }

        base.OnNetworkDespawn();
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

    #region Debug Controls

    private void Update()
    {
        if (!IsServer || !IsSpawned) return;

        if (Keyboard.current == null) return;

        if (Keyboard.current.f8Key.wasPressedThisFrame)
        {
            StartMatch();
        }
    }

    #endregion

    #region Match Management

    /// <summary>
    /// Registra los participantes actuales
    /// e inicia la competición.
    /// </summary>
    public void StartMatch()
    {
        if (!IsServer || !IsSpawned) return;

        if (MatchStarted) return;

        if (spectatorSpawnZone == null)
        {
            Debug.LogError(
                "No se ha asignado Spectator Spawn Zone."
            );

            return;
        }

        activePlayers.Clear();

        foreach (NetworkClient client
                 in NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            PlayerController player =
                client.PlayerObject
                    .GetComponent<PlayerController>();

            if (player == null || player.IsEliminated)
                continue;

            activePlayers.Add(client.ClientId);
        }

        if (activePlayers.Count < minimumPlayers)
        {
            Debug.LogWarning(
                $"Se necesitan al menos " +
                $"{minimumPlayers} jugadores."
            );

            activePlayers.Clear();

            return;
        }

        eliminationOrder.Clear();

        totalParticipants.Value = activePlayers.Count;

        winnerClientId.Value = ulong.MaxValue;

        matchFinished.Value = false;
        matchStarted.Value = true;

        if (showDebugLogs)
        {
            Debug.Log(
                $"Partida iniciada con " +
                $"{TotalParticipants} jugadores."
            );
        }
    }

    #endregion

    #region Elimination Management

    /// <summary>
    /// Elimina a un jugador activo de la competición.
    /// </summary>
    public void EliminatePlayer(PlayerController player)
    {
        if (!IsServer || !IsSpawned) return;

        if (!MatchStarted || MatchFinished) return;

        if (player == null || player.IsEliminated)
            return;

        ulong clientId = player.OwnerClientId;

        if (!activePlayers.Remove(clientId))
            return;

        eliminationOrder.Add(clientId);

        Vector3 spectatorPosition =
            spectatorSpawnZone.GetRandomSpawnPosition();

        player.EliminatePlayer(spectatorPosition);

        CheckMatchFinished();
    }

    /// <summary>
    /// Comprueba si queda un único superviviente.
    /// </summary>
    private void CheckMatchFinished()
    {
        if (MatchFinished) return;

        if (activePlayers.Count > 1) return;

        foreach (ulong clientId in activePlayers)
        {
            winnerClientId.Value = clientId;

            // Retiramos también al ganador del escenario
            // para que no siga siendo arrastrado.
            if (NetworkManager.ConnectedClients.TryGetValue(
                clientId,
                out NetworkClient client))
            {
                if (client.PlayerObject != null)
                {
                    PlayerController player =
                        client.PlayerObject
                            .GetComponent<PlayerController>();

                    if (player != null)
                    {
                        player.EliminatePlayer(
                            spectatorSpawnZone
                                .GetRandomSpawnPosition()
                        );
                    }
                }
            }

            break;
        }

        matchFinished.Value = true;
    }

    /// <summary>
    /// Una desconexión durante la partida
    /// cuenta como una eliminación.
    /// </summary>
    private void HandlePlayerDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        if (!MatchStarted || MatchFinished) return;

        if (!activePlayers.Remove(clientId))
            return;

        eliminationOrder.Add(clientId);

        CheckMatchFinished();
    }

    #endregion

    #region Classification

    /// <summary>
    /// Devuelve la posición de un jugador.
    /// Devuelve 0 si todavía no está clasificado.
    /// </summary>
    public int GetPlayerPosition(ulong clientId)
    {
        if (MatchFinished &&
            clientId == WinnerClientId)
        {
            return 1;
        }

        int index = eliminationOrder.IndexOf(clientId);

        if (index < 0) return 0;

        return TotalParticipants - index;
    }

    /// <summary>
    /// Devuelve el jugador que ocupa una posición.
    /// </summary>
    public ulong GetPlayerAtPosition(int position)
    {
        if (position < 1 ||
            position > TotalParticipants)
        {
            return ulong.MaxValue;
        }

        if (position == 1 && MatchFinished)
        {
            return WinnerClientId;
        }

        int index = TotalParticipants - position;

        if (index >= eliminationOrder.Count)
        {
            return ulong.MaxValue;
        }

        return eliminationOrder[index];
    }

    #endregion

    #region Network Events

    private void OnEliminationOrderChanged(
        NetworkListEvent<ulong> changeEvent)
    {
        if (changeEvent.Type !=
            NetworkListEvent<ulong>.EventType.Add)
        {
            return;
        }

        ulong clientId = changeEvent.Value;

        int position = GetPlayerPosition(clientId);

        if (showDebugLogs)
        {
            Debug.Log(
                $"Player {clientId} eliminado | " +
                $"Posición: {position}º | " +
                $"Supervivientes: {RemainingPlayers}"
            );
        }

        if (IsClient &&
            NetworkManager.LocalClientId == clientId)
        {
            Debug.Log(
                $"¡Has quedado en {position}º posición!"
            );
        }
    }

    private void OnMatchFinishedChanged(
        bool previousValue,
        bool newValue)
    {
        if (!newValue) return;

        if (WinnerClientId == ulong.MaxValue)
        {
            Debug.Log("Partida finalizada sin ganador.");
            return;
        }

        Debug.Log(
            $"¡Player {WinnerClientId} ha ganado la partida!"
        );

        if (IsClient &&
            NetworkManager.LocalClientId == WinnerClientId)
        {
            Debug.Log("¡Has ganado! 1º posición.");
        }

        PrintClassification();
    }

    private void PrintClassification()
    {
        Debug.Log("===== CLASIFICACIÓN FINAL =====");

        for (int position = 1;
             position <= TotalParticipants;
             position++)
        {
            ulong clientId =
                GetPlayerAtPosition(position);

            if (clientId == ulong.MaxValue)
                continue;

            Debug.Log(
                $"{position}º - Player {clientId}"
            );
        }

        Debug.Log("===============================");
    }

    #endregion
}