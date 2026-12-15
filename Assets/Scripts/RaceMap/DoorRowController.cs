using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona una fila de puertas falsas.
/// Selecciona las puertas rompibles y sincroniza
/// su destrucción entre todos los jugadores.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class DoorRowController : NetworkBehaviour
{
    #region Variables

    #region Configuration

    [Header("References")]

    [Tooltip("Puertas pertenecientes a esta fila")]
    [SerializeField]
    private BreakableDoor[] doors;

    [Header("Row Configuration")]

    [Tooltip("Cantidad de puertas que pueden romperse")]
    [SerializeField, Min(1)]
    private int breakableDoorCount = 2;

    [Header("Debug")]

    [SerializeField]
    private bool showDebugLogs = true;

    #endregion

    #region Server State

    // Solo el servidor conoce las puertas correctas.
    private uint breakableDoorsMask;

    #endregion

    #region Network State

    private NetworkVariable<uint> brokenDoorsMask = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    #endregion

    #endregion

    #region Initialization

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!InitializeDoors())
            return;

        if (IsServer)
        {
            brokenDoorsMask.Value = 0;

            SelectBreakableDoors();
        }

        brokenDoorsMask.OnValueChanged +=
            OnBrokenDoorsChanged;

        ApplyDoorStates();
    }

    public override void OnNetworkDespawn()
    {
        brokenDoorsMask.OnValueChanged -=
            OnBrokenDoorsChanged;

        base.OnNetworkDespawn();
    }

    /// <summary>
    /// Inicializa todas las puertas de la fila.
    /// </summary>
    private bool InitializeDoors()
    {
        if (doors == null || doors.Length == 0)
        {
            Debug.LogError(
                $"{name}: No hay puertas asignadas."
            );

            return false;
        }

        if (doors.Length > 32)
        {
            Debug.LogError(
                $"{name}: Máximo de 32 puertas por fila."
            );

            return false;
        }

        HashSet<BreakableDoor> uniqueDoors = new();

        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] == null ||
                !uniqueDoors.Add(doors[i]))
            {
                Debug.LogError(
                    $"{name}: Puerta inválida o duplicada " +
                    $"en el índice {i}."
                );

                return false;
            }
        }

        for (int i = 0; i < doors.Length; i++)
        {
            doors[i].Initialize(this, i);
        }

        return true;
    }

    #endregion

    #region Door Selection

    /// <summary>
    /// Selecciona aleatoriamente las puertas rompibles
    /// sin repetir ninguna.
    /// </summary>
    private void SelectBreakableDoors()
    {
        if (!IsServer) return;

        breakableDoorsMask = 0;

        List<int> availableDoors = new();

        for (int i = 0; i < doors.Length; i++)
        {
            availableDoors.Add(i);
        }

        int amount = Mathf.Clamp(
            breakableDoorCount,
            1,
            doors.Length
        );

        for (int i = 0; i < amount; i++)
        {
            int randomIndex = Random.Range(
                0,
                availableDoors.Count
            );

            int doorIndex =
                availableDoors[randomIndex];

            breakableDoorsMask |= 1u << doorIndex;

            availableDoors.RemoveAt(randomIndex);
        }

        if (showDebugLogs)
        {
            Debug.Log(
                $"{name}: {amount} puertas rompibles " +
                $"de {doors.Length}."
            );
        }
    }

    #endregion

    #region Door Destruction

    /// <summary>
    /// Intenta destruir una puerta tras el impacto
    /// de un jugador participante.
    /// </summary>
    public bool TryBreakDoor(
        int doorIndex,
        PlayerController player)
    {
        if (!IsServer || !IsSpawned)
            return false;

        RaceGameManager gameManager =
            RaceGameManager.Instance;

        if (gameManager == null ||
            !gameManager.IsSpawned ||
            !gameManager.IsRacing)
        {
            return false;
        }

        if (player == null ||
            !player.IsSpawned ||
            player.IsEliminated)
        {
            return false;
        }

        if (!gameManager.IsParticipant(
            player.OwnerClientId))
        {
            return false;
        }

        if (doorIndex < 0 ||
            doorIndex >= doors.Length)
        {
            return false;
        }

        uint doorBit = 1u << doorIndex;

        // Comprobamos si ya está destruida.
        if ((brokenDoorsMask.Value & doorBit) != 0)
            return false;

        // Comprobamos si es una puerta correcta.
        if ((breakableDoorsMask & doorBit) == 0)
            return false;

        // Registramos la destrucción.
        brokenDoorsMask.Value |= doorBit;

        if (showDebugLogs)
        {
            Debug.Log(
                $"{name} | Puerta {doorIndex + 1} " +
                $"destruida por Player {player.OwnerClientId}."
            );
        }

        return true;
    }

    #endregion

    #region Network Synchronization

    private void OnBrokenDoorsChanged(
        uint previousValue,
        uint newValue)
    {
        ApplyDoorStates();
    }

    /// <summary>
    /// Actualiza todas las puertas según el estado
    /// sincronizado por el servidor.
    /// </summary>
    private void ApplyDoorStates()
    {
        for (int i = 0; i < doors.Length; i++)
        {
            uint doorBit = 1u << i;

            bool isBroken =
                (brokenDoorsMask.Value & doorBit) != 0;

            doors[i].SetBroken(isBroken);
        }
    }

    #endregion
}