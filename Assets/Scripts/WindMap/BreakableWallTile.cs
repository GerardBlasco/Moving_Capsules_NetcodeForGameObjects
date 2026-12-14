using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestiona la detección de impactos y presión continua
/// de los jugadores contra una pieza destructible.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class BreakableWallTile : MonoBehaviour
{
    #region Variables

    #region References

    private WallController wallController;

    private Renderer tileRenderer;
    private BoxCollider tileCollider;

    private MaterialPropertyBlock propertyBlock;

    #endregion

    #region Configuration

    [Header("Impact Configuration")]

    [Tooltip("Velocidad mínima necesaria para dañar el bloque")]
    [SerializeField, Min(0f)]
    private float minImpactSpeed = 3f;

    [Tooltip("Daño producido por un impacto fuerte")]
    [SerializeField, Min(1)]
    private int impactDamage = 1;

    [Header("Pressure Configuration")]

    [Tooltip("Tiempo de contacto necesario para producir daño")]
    [SerializeField, Min(0.1f)]
    private float pressureDamageInterval = 2f;

    [Tooltip("Daño producido por la presión continua")]
    [SerializeField, Min(1)]
    private int pressureDamage = 1;

    [Header("Visual Configuration")]

    [SerializeField]
    private Color intactColor =
        new Color(0.3f, 0.6f, 0.9f);

    [SerializeField]
    private Color damagedColor =
        new Color(1f, 0.75f, 0.2f);

    [SerializeField]
    private Color criticalColor =
        new Color(0.9f, 0.25f, 0.2f);

    #endregion

    #region State

    private int tileIndex;

    private bool isDestroyed;

    private readonly Dictionary<ulong, float>
        nextPressureDamageTime = new();

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        tileRenderer = GetComponent<Renderer>();
        tileCollider = GetComponent<BoxCollider>();

        propertyBlock = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Asigna el controlador y el identificador del bloque.
    /// </summary>
    public void Initialize(
        WallController controller,
        int index)
    {
        wallController = controller;
        tileIndex = index;
    }

    #endregion

    #region Collision Detection

    private void OnCollisionEnter(Collision collision)
    {
        if (!CanReceiveDamage()) return;

        PlayerController player =
            GetPlayer(collision);

        if (player == null) return;

        ulong clientId = player.OwnerClientId;

        // Iniciamos el temporizador de presión.
        if (!nextPressureDamageTime.ContainsKey(clientId))
        {
            nextPressureDamageTime[clientId] =
                Time.time + pressureDamageInterval;
        }

        // Calculamos la velocidad del impacto
        // perpendicular a la superficie del bloque.
        float impactSpeed = 0f;

        foreach (ContactPoint contact in collision.contacts)
        {
            float normalSpeed = Mathf.Abs(
                Vector3.Dot(
                    collision.relativeVelocity,
                    contact.normal
                )
            );

            impactSpeed = Mathf.Max(
                impactSpeed,
                normalSpeed
            );
        }

        if (impactSpeed < minImpactSpeed) return;

        wallController.DamageTile(
            tileIndex,
            impactDamage
        );
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!CanReceiveDamage()) return;

        PlayerController player =
            GetPlayer(collision);

        if (player == null) return;

        ulong clientId = player.OwnerClientId;

        if (!nextPressureDamageTime.TryGetValue(
            clientId,
            out float nextDamageTime))
        {
            nextPressureDamageTime[clientId] =
                Time.time + pressureDamageInterval;

            return;
        }

        if (Time.time < nextDamageTime) return;

        nextPressureDamageTime[clientId] =
            Time.time + pressureDamageInterval;

        wallController.DamageTile(
            tileIndex,
            pressureDamage
        );
    }

    private void OnCollisionExit(Collision collision)
    {
        if (wallController == null) return;

        if (!wallController.IsServer) return;

        PlayerController player =
            GetPlayer(collision);

        if (player == null) return;

        nextPressureDamageTime.Remove(
            player.OwnerClientId
        );
    }

    #endregion

    #region Damage Validation

    private bool CanReceiveDamage()
    {
        return wallController != null
            && wallController.IsSpawned
            && wallController.IsServer
            && !isDestroyed;
    }

    private PlayerController GetPlayer(
        Collision collision)
    {
        PlayerController player =
            collision.collider
                .GetComponentInParent<PlayerController>();

        if (player == null) return null;

        if (!player.IsSpawned) return null;

        return player;
    }

    #endregion

    #region Visual State

    /// <summary>
    /// Actualiza el estado físico y visual del bloque
    /// según su vida sincronizada.
    /// </summary>
    public void UpdateTileState(
        int currentHealth,
        int maxHealth)
    {
        isDestroyed = currentHealth <= 0;

        tileCollider.enabled = !isDestroyed;
        tileRenderer.enabled = !isDestroyed;

        if (isDestroyed)
        {
            nextPressureDamageTime.Clear();
            return;
        }

        float healthPercentage =
            (float)currentHealth / maxHealth;

        Color targetColor;

        if (healthPercentage > 0.66f)
        {
            // Distinguimos la vida completa de 2/3 HP.
            targetColor = currentHealth == maxHealth
                ? intactColor
                : damagedColor;
        }
        else if (healthPercentage > 0.33f &&
                 currentHealth > 1)
        {
            targetColor = damagedColor;
        }
        else
        {
            targetColor = criticalColor;
        }

        tileRenderer.GetPropertyBlock(propertyBlock);

        // Compatibilidad con materiales URP y Standard.
        propertyBlock.SetColor("_BaseColor", targetColor);
        propertyBlock.SetColor("_Color", targetColor);

        tileRenderer.SetPropertyBlock(propertyBlock);
    }

    #endregion
}