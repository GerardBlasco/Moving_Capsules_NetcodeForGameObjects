using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona la vida y sincronización multijugador
/// de todos los bloques de una pared destructible.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class WallController : NetworkBehaviour
{
    #region Variables

    #region References

    private BreakableWallTile[] tiles;

    #endregion

    #region Configuration

    [Header("Wall Configuration")]

    [Tooltip("Vida máxima de cada bloque")]
    [SerializeField, Range(1, 255)]
    private int maxTileHealth = 3;

    [Tooltip("Tiempo mínimo entre daños de un mismo bloque")]
    [SerializeField, Min(0f)]
    private float damageCooldown = 0.25f;

    [Header("Debug")]

    [SerializeField] private bool showDebugLogs = true;

    #endregion

    #region Network State

    private NetworkList<byte> tileHealth;

    private float[] nextDamageTimes;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        tileHealth = new NetworkList<byte>(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        InitializeTiles();

        if (IsServer)
        {
            InitializeTileHealth();
        }

        tileHealth.OnListChanged += OnTileHealthChanged;

        ApplyAllTileStates();
    }

    public override void OnNetworkDespawn()
    {
        tileHealth.OnListChanged -= OnTileHealthChanged;

        base.OnNetworkDespawn();
    }

    /// <summary>
    /// Obtiene todos los bloques de la pared
    /// y les asigna un identificador.
    /// </summary>
    private void InitializeTiles()
    {
        tiles = GetComponentsInChildren
            <BreakableWallTile>(true);

        nextDamageTimes = new float[tiles.Length];

        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i].Initialize(this, i);
        }

        if (showDebugLogs)
        {
            Debug.Log(
                $"{gameObject.name}: " +
                $"{tiles.Length} bloques inicializados."
            );
        }
    }

    /// <summary>
    /// Inicializa la vida de todos los bloques.
    /// Solo se ejecuta en el servidor.
    /// </summary>
    private void InitializeTileHealth()
    {
        tileHealth.Clear();

        for (int i = 0; i < tiles.Length; i++)
        {
            tileHealth.Add((byte)maxTileHealth);
        }
    }

    #endregion

    #region Damage Management

    /// <summary>
    /// Aplica daño a un bloque de la pared.
    /// </summary>
    public void DamageTile(int index, int damage)
    {
        if (!IsServer || !IsSpawned) return;

        if (index < 0 || index >= tileHealth.Count)
            return;

        if (damage <= 0) return;

        if (tileHealth[index] == 0) return;

        if (Time.time < nextDamageTimes[index])
            return;

        nextDamageTimes[index] =
            Time.time + damageCooldown;

        int previousHealth = tileHealth[index];

        int newHealth = Mathf.Max(
            0,
            previousHealth - damage
        );

        tileHealth[index] = (byte)newHealth;

        if (showDebugLogs)
        {
            Debug.Log(
                $"{gameObject.name} | " +
                $"Bloque {index} | " +
                $"HP: {previousHealth} -> {newHealth}"
            );
        }

        if (newHealth == 0 && showDebugLogs)
        {
            Debug.Log(
                $"{gameObject.name} | " +
                $"Bloque {index} destruido."
            );
        }
    }

    #endregion

    #region Network Synchronization

    /// <summary>
    /// Detecta cambios en la vida sincronizada
    /// de los bloques.
    /// </summary>
    private void OnTileHealthChanged(
        NetworkListEvent<byte> changeEvent)
    {
        if (changeEvent.Type ==
            NetworkListEvent<byte>.EventType.Value)
        {
            ApplyTileState(changeEvent.Index);
        }
        else
        {
            ApplyAllTileStates();
        }
    }

    /// <summary>
    /// Actualiza un bloque concreto.
    /// </summary>
    private void ApplyTileState(int index)
    {
        if (index < 0 || index >= tiles.Length)
            return;

        if (index >= tileHealth.Count)
            return;

        tiles[index].UpdateTileState(
            tileHealth[index],
            maxTileHealth
        );
    }

    /// <summary>
    /// Actualiza todos los bloques de la pared.
    /// También permite aplicar el estado inicial
    /// a clientes que se conectan posteriormente.
    /// </summary>
    private void ApplyAllTileStates()
    {
        for (int i = 0; i < tiles.Length; i++)
        {
            ApplyTileState(i);
        }
    }

    #endregion
}