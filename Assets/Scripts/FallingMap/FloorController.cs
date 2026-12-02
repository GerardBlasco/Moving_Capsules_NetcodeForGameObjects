using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Gestiona la selección aleatoria y la rotura
/// sincronizada de los círculos de un piso.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class FloorController : NetworkBehaviour
{
    #region Variables

    [Header("Floor Configuration")]

    [Tooltip("Círculos que pertenecen a este piso")]
    [SerializeField] private BreakableTile[] tiles;

    [Tooltip("Cantidad de círculos que pueden romperse")]
    [SerializeField, Range(0, 7)]
    private int breakableTileCount = 3;

    /// <summary>
    /// Cada bit representa el estado de rotura de un círculo.
    /// </summary>
    private NetworkVariable<byte> brokenTilesMask =
        new NetworkVariable<byte>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    #endregion

    #region Network

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Inicializamos los círculos en todos los clientes.
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != null)
            {
                tiles[i].Initialize(this, i);
            }
        }

        brokenTilesMask.OnValueChanged += OnBrokenTilesChanged;

        if (IsServer)
        {
            RandomizeBreakableTiles();
            brokenTilesMask.Value = 0;
        }

        // Aplicamos el estado actual del piso.
        ApplyBrokenTiles(brokenTilesMask.Value);
    }

    public override void OnNetworkDespawn()
    {
        brokenTilesMask.OnValueChanged -= OnBrokenTilesChanged;

        base.OnNetworkDespawn();
    }

    #endregion

    #region Tile Randomization

    /// <summary>
    /// Selecciona aleatoriamente los círculos rompibles.
    /// </summary>
    private void RandomizeBreakableTiles()
    {
        if (!IsServer) return;

        List<BreakableTile> availableTiles =
            new List<BreakableTile>();

        foreach (BreakableTile tile in tiles)
        {
            if (tile == null || availableTiles.Contains(tile))
                continue;

            tile.SetBreakable(false);
            availableTiles.Add(tile);
        }

        int amount = Mathf.Clamp(
            breakableTileCount,
            0,
            availableTiles.Count
        );

        for (int i = 0; i < amount; i++)
        {
            int randomIndex = Random.Range(
                0,
                availableTiles.Count
            );

            BreakableTile selectedTile =
                availableTiles[randomIndex];

            selectedTile.SetBreakable(true);

            availableTiles.RemoveAt(randomIndex);
        }
    }

    #endregion

    #region Tile Breaking

    /// <summary>
    /// Rompe un círculo y sincroniza su estado.
    /// </summary>
    public void BreakTile(int index)
    {
        if (!IsServer) return;

        if (index < 0 || index >= tiles.Length || index >= 7)
            return;

        BreakableTile tile = tiles[index];

        if (tile == null) return;

        if (!tile.IsBreakable || tile.IsBroken)
            return;

        // Marcamos el círculo como roto.
        brokenTilesMask.Value = (byte)(
            brokenTilesMask.Value | (1 << index)
        );
    }

    /// <summary>
    /// Se ejecuta cuando cambia el estado del piso.
    /// </summary>
    private void OnBrokenTilesChanged(
        byte previousValue,
        byte newValue)
    {
        ApplyBrokenTiles(newValue);
    }

    /// <summary>
    /// Actualiza el estado de todos los círculos.
    /// </summary>
    private void ApplyBrokenTiles(byte mask)
    {
        for (int i = 0; i < tiles.Length && i < 7; i++)
        {
            if (tiles[i] == null) continue;

            bool isBroken = (mask & (1 << i)) != 0;

            tiles[i].SetBroken(isBroken);
        }
    }

    #endregion
}