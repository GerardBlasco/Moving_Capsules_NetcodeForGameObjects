using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public enum RaceState
{
    Waiting,
    Countdown,
    Racing,
    Finished
}

/// <summary>
/// Gestiona el ciclo completo de la carrera,
/// los participantes y la clasificación final.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class RaceGameManager : NetworkBehaviour
{
    #region Singleton

    public static RaceGameManager Instance
    {
        get;
        private set;
    }

    #endregion

    #region Configuration

    [Header("Match Configuration")]

    [SerializeField, Min(1)]
    private int minimumPlayers = 2;

    [SerializeField, Min(1)]
    private int countdownDuration = 3;

    [Header("Spawn Configuration")]

    [SerializeField]
    private SpawnZone initialSpawnZone;

    [SerializeField]
    private SpawnZone spectatorSpawnZone;

    [SerializeField, Min(1)]
    private int spectatorColumns = 3;

    [SerializeField, Min(1)]
    private int spectatorRows = 4;

    [SerializeField]
    private float spectatorSpawnHeight = 1f;

    [Header("Race Configuration")]

    [Tooltip("Valor de CurrentFloor necesario para terminar")]
    [SerializeField, Min(1)]
    private int requiredCheckpoint = 5;

    [Header("Debug")]

    [SerializeField]
    private bool showDebugLogs = true;

    #endregion

    #region Network Variables

    private NetworkVariable<RaceState> raceState =
        new(RaceState.Waiting);

    private NetworkVariable<double> countdownEndTime =
        new(0);

    private NetworkVariable<double> raceStartTime =
        new(0);

    private NetworkVariable<int> totalParticipants =
        new(0);

    private NetworkList<RaceResult> raceResults;

    #endregion

    #region Local Variables

    private readonly HashSet<ulong> participants = new();

    private int lastCountdownSecond = -1;

    private int finishedPlayers;

    private int abandonedPlayers;

    private bool classificationPrinted;

    #endregion

    #region Properties

    public RaceState CurrentState => raceState.Value;

    public bool IsRacing =>
        CurrentState == RaceState.Racing;

    public bool IsFinished =>
        CurrentState == RaceState.Finished;

    public bool IsMovementAllowed => IsRacing;

    public int TotalParticipants =>
        totalParticipants.Value;

    public int ResolvedParticipants =>
        raceResults.Count;

    public int RemainingPlayers =>
        Mathf.Max(
            0,
            TotalParticipants - ResolvedParticipants
        );

    public ulong WinnerClientId
    {
        get
        {
            foreach (RaceResult result in raceResults)
            {
                if (result.Position == 1 &&
                    !result.Abandoned)
                {
                    return result.ClientId;
                }
            }

            return ulong.MaxValue;
        }
    }

    public float CountdownRemaining
    {
        get
        {
            if (!IsSpawned)
                return 0f;

            if (CurrentState != RaceState.Countdown)
                return 0f;

            return Mathf.Max(
                0f,
                (float)(
                    countdownEndTime.Value -
                    NetworkManager.ServerTime.Time
                )
            );
        }
    }

    public float RaceElapsedTime
    {
        get
        {
            if (!IsSpawned || !IsRacing)
                return 0f;

            return Mathf.Max(
                0f,
                (float)(
                    NetworkManager.ServerTime.Time -
                    raceStartTime.Value
                )
            );
        }
    }

    #endregion

    #region Initialization

    private void Awake()
    {
        Instance = this;

        raceResults = new NetworkList<RaceResult>(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        classificationPrinted = false;

        raceState.OnValueChanged += OnRaceStateChanged;

        raceResults.OnListChanged += OnRaceResultsChanged;

        if (IsServer)
        {
            participants.Clear();

            raceResults.Clear();

            finishedPlayers = 0;
            abandonedPlayers = 0;

            raceState.Value = RaceState.Waiting;

            countdownEndTime.Value = 0;
            raceStartTime.Value = 0;
            totalParticipants.Value = 0;

            NetworkManager.OnClientDisconnectCallback +=
                HandlePlayerDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        raceState.OnValueChanged -= OnRaceStateChanged;

        raceResults.OnListChanged -= OnRaceResultsChanged;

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
            Instance = null;

        base.OnDestroy();
    }

    #endregion

    #region Update

    private void Update()
    {
        if (!IsSpawned) return;

        if (IsServer)
        {
            HandleDebugInput();

            UpdateRaceState();
        }

        if (IsClient)
        {
            UpdateCountdownDisplay();
        }

        TryPrintFinalClassification();
    }

    private void HandleDebugInput()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.f8Key.wasPressedThisFrame)
        {
            StartCountdown();
        }
    }

    private void UpdateRaceState()
    {
        if (CurrentState != RaceState.Countdown)
            return;

        if (NetworkManager.ServerTime.Time >=
            countdownEndTime.Value)
        {
            StartRace();
        }
    }

    #endregion

    #region Countdown

    public void StartCountdown()
    {
        if (!IsServer || !IsSpawned) return;

        if (CurrentState != RaceState.Waiting)
            return;

        if (initialSpawnZone == null ||
            spectatorSpawnZone == null)
        {
            Debug.LogError(
                "Faltan referencias de SpawnZone."
            );

            return;
        }

        participants.Clear();

        foreach (NetworkClient client in
                 NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            PlayerController player =
                client.PlayerObject
                    .GetComponent<PlayerController>();

            PlayerRespawn respawn =
                client.PlayerObject
                    .GetComponent<PlayerRespawn>();

            if (player == null || respawn == null)
                continue;

            if (player.IsEliminated ||
                player.HasFinishedRace)
            {
                continue;
            }

            participants.Add(client.ClientId);
        }

        if (participants.Count < minimumPlayers)
        {
            Debug.LogWarning(
                $"Se necesitan al menos " +
                $"{minimumPlayers} jugadores."
            );

            participants.Clear();

            return;
        }

        if (participants.Count >
            spectatorColumns * spectatorRows)
        {
            Debug.LogError(
                "No hay suficientes posiciones " +
                "en la zona de espectadores."
            );

            participants.Clear();

            return;
        }

        raceResults.Clear();

        finishedPlayers = 0;
        abandonedPlayers = 0;

        classificationPrinted = false;

        totalParticipants.Value = participants.Count;

        InitializePlayerCheckpoints();

        countdownEndTime.Value =
            NetworkManager.ServerTime.Time +
            countdownDuration;

        raceState.Value = RaceState.Countdown;

        if (showDebugLogs)
        {
            Debug.Log(
                $"Cuenta atrás iniciada con " +
                $"{TotalParticipants} jugadores."
            );
        }
    }

    private void InitializePlayerCheckpoints()
    {
        foreach (ulong clientId in participants)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(
                clientId,
                out NetworkClient client))
            {
                continue;
            }

            if (client.PlayerObject == null)
                continue;

            PlayerRespawn respawn =
                client.PlayerObject
                    .GetComponent<PlayerRespawn>();

            if (respawn == null)
                continue;

            respawn.SetCheckpoint(
                1,
                initialSpawnZone
            );
        }
    }

    private void UpdateCountdownDisplay()
    {
        if (CurrentState != RaceState.Countdown)
            return;

        int seconds =
            Mathf.CeilToInt(CountdownRemaining);

        if (seconds <= 0)
            return;

        if (seconds == lastCountdownSecond)
            return;

        lastCountdownSecond = seconds;

        if (showDebugLogs)
        {
            Debug.Log(seconds);
        }
    }

    #endregion

    #region Race State

    private void StartRace()
    {
        if (!IsServer || !IsSpawned) return;

        if (CurrentState != RaceState.Countdown)
            return;

        raceStartTime.Value =
            NetworkManager.ServerTime.Time;

        raceState.Value = RaceState.Racing;
    }

    public void FinishRace()
    {
        if (!IsServer || !IsSpawned) return;

        if (!IsRacing)
            return;

        if (RemainingPlayers > 0)
            return;

        foreach (RaceResult result in raceResults)
        {
            ScoreboardManager.UpdatePlayerScore(result.ClientId, result.Position, result.FinishTime);
        }

        raceState.Value = RaceState.Finished;
    }

    public bool IsParticipant(ulong clientId)
    {
        return IsServer &&
               participants.Contains(clientId);
    }

    #endregion

    #region Finish Registration

    /// <summary>
    /// Registra la llegada de un jugador a meta.
    /// </summary>
    public void RegisterFinish(PlayerController player)
    {
        if (!IsServer || !IsSpawned) return;

        if (!IsRacing)
            return;

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated ||
            player.HasFinishedRace)
        {
            return;
        }

        ulong clientId = player.OwnerClientId;

        if (!IsParticipant(clientId))
            return;

        if (HasResult(clientId))
            return;

        PlayerRespawn respawn =
            player.GetComponent<PlayerRespawn>();

        if (respawn == null)
            return;

        // Es obligatorio haber pasado por
        // todos los checkpoints.
        if (respawn.CurrentFloor < requiredCheckpoint)
        {
            if (showDebugLogs)
            {
                Debug.LogWarning(
                    $"Player {clientId} ha llegado " +
                    "sin completar los checkpoints."
                );
            }

            return;
        }

        finishedPlayers++;

        int position = finishedPlayers;

        float finishTime = RaceElapsedTime;

        RaceResult result = new RaceResult(
            clientId,
            position,
            finishTime,
            false
        );

        Vector3 spectatorPosition =
            GetSpectatorPosition(position - 1);

        player.CompleteRace(spectatorPosition);

        raceResults.Add(result);

        CheckRaceFinished();
    }

    private void CheckRaceFinished()
    {
        if (RemainingPlayers <= 0)
        {
            FinishRace();
        }
    }

    #endregion

    #region Spectator Positions

    /// <summary>
    /// Distribuye a los jugadores en una cuadrícula
    /// para evitar que aparezcan superpuestos.
    /// </summary>
    private Vector3 GetSpectatorPosition(int index)
    {
        BoxCollider spawnArea =
            spectatorSpawnZone
                .GetComponent<BoxCollider>();

        int column = index % spectatorColumns;

        int row = index / spectatorColumns;

        float cellWidth =
            spawnArea.size.x / spectatorColumns;

        float cellDepth =
            spawnArea.size.z / spectatorRows;

        float x =
            spawnArea.center.x -
            spawnArea.size.x * 0.5f +
            cellWidth * 0.5f +
            column * cellWidth;

        float z =
            spawnArea.center.z -
            spawnArea.size.z * 0.5f +
            cellDepth * 0.5f +
            row * cellDepth;

        Vector3 localPosition = new Vector3(
            x,
            spawnArea.center.y,
            z
        );

        return spawnArea.transform.TransformPoint(
            localPosition
        ) + Vector3.up * spectatorSpawnHeight;
    }

    #endregion

    #region Disconnect Handling

    private void HandlePlayerDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        if (!participants.Contains(clientId))
            return;

        // Si todavía no ha empezado la carrera,
        // eliminamos al jugador de los participantes.
        if (CurrentState == RaceState.Countdown)
        {
            participants.Remove(clientId);

            totalParticipants.Value =
                participants.Count;

            if (participants.Count < minimumPlayers)
            {
                participants.Clear();

                totalParticipants.Value = 0;

                countdownEndTime.Value = 0;

                raceState.Value = RaceState.Waiting;

                Debug.Log(
                    "Cuenta atrás cancelada: " +
                    "no hay suficientes jugadores."
                );
            }

            return;
        }

        if (!IsRacing)
            return;

        // Si ya había terminado, conserva su resultado.
        if (HasResult(clientId))
            return;

        // Los abandonos ocupan las últimas posiciones.
        int position =
            TotalParticipants - abandonedPlayers;

        abandonedPlayers++;

        RaceResult result = new RaceResult(
            clientId,
            position,
            -1f,
            true
        );

        raceResults.Add(result);

        CheckRaceFinished();
    }

    #endregion

    #region Classification Queries

    public bool HasResult(ulong clientId)
    {
        foreach (RaceResult result in raceResults)
        {
            if (result.ClientId == clientId)
                return true;
        }

        return false;
    }

    public bool TryGetPlayerResult(
        ulong clientId,
        out RaceResult result)
    {
        foreach (RaceResult entry in raceResults)
        {
            if (entry.ClientId == clientId)
            {
                result = entry;

                return true;
            }
        }

        result = default;

        return false;
    }

    public int GetPlayerPosition(ulong clientId)
    {
        if (TryGetPlayerResult(
            clientId,
            out RaceResult result))
        {
            return result.Position;
        }

        return 0;
    }

    public ulong GetPlayerAtPosition(int position)
    {
        foreach (RaceResult result in raceResults)
        {
            if (result.Position == position)
                return result.ClientId;
        }

        return ulong.MaxValue;
    }

    public List<RaceResult> GetClassification()
    {
        List<RaceResult> classification = new();

        foreach (RaceResult result in raceResults)
        {
            classification.Add(result);
        }

        classification.Sort(
            (a, b) => a.Position.CompareTo(b.Position)
        );

        return classification;
    }

    #endregion

    #region Network Callbacks

    private void OnRaceStateChanged(
        RaceState previousState,
        RaceState newState)
    {
        lastCountdownSecond = -1;

        if (!showDebugLogs)
            return;

        switch (newState)
        {
            case RaceState.Waiting:
                Debug.Log("Esperando jugadores...");
                break;

            case RaceState.Countdown:
                Debug.Log("Preparados...");
                break;

            case RaceState.Racing:
                Debug.Log("¡YA!");
                break;

            case RaceState.Finished:
                Debug.Log("Carrera finalizada.");
                break;
        }
    }

    private void OnRaceResultsChanged(
        NetworkListEvent<RaceResult> changeEvent)
    {
        if (changeEvent.Type !=
            NetworkListEvent<RaceResult>.EventType.Add)
        {
            return;
        }

        RaceResult result = changeEvent.Value;

        if (!showDebugLogs)
            return;

        if (result.Abandoned)
        {
            Debug.Log(
                $"Player {result.ClientId} ha abandonado. " +
                $"Posición: {result.Position}º."
            );

            return;
        }

        Debug.Log(
            $"Player {result.ClientId} ha terminado. " +
            $"Posición: {result.Position}º | " +
            $"Tiempo: {FormatRaceTime(result.FinishTime)}"
        );

        if (result.Position == 1)
        {
            Debug.Log(
                $"¡Player {result.ClientId} " +
                "ha ganado la carrera!"
            );
        }

        if (IsClient &&
            NetworkManager.LocalClientId ==
            result.ClientId)
        {
            Debug.Log(
                $"¡Has quedado en " +
                $"{result.Position}º posición!"
            );
        }
    }

    #endregion

    #region Results Display

    private void TryPrintFinalClassification()
    {
        if (!IsFinished)
            return;

        if (classificationPrinted)
            return;

        // Esperamos a que todos los resultados
        // estén sincronizados localmente.
        if (raceResults.Count != TotalParticipants)
            return;

        classificationPrinted = true;

        if (showDebugLogs)
        {
            PrintClassification();
        }
    }

    private void PrintClassification()
    {
        Debug.Log("===== CLASIFICACIÓN FINAL =====");

        List<RaceResult> classification =
            GetClassification();

        foreach (RaceResult result in classification)
        {
            string time = result.Abandoned
                ? "ABANDONO"
                : FormatRaceTime(result.FinishTime);

            Debug.Log(
                $"{result.Position}º - " +
                $"Player {result.ClientId} | {time}"
            );
        }

        if (WinnerClientId == ulong.MaxValue)
        {
            Debug.Log("Carrera sin ganador.");
        }
        else
        {
            Debug.Log(
                $"Ganador: Player {WinnerClientId}"
            );
        }

        Debug.Log("===============================");
    }

    public static string FormatRaceTime(float seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(
            Mathf.Max(0f, seconds)
        );

        return time.ToString(@"mm\:ss\.ff");
    }

    #endregion
}