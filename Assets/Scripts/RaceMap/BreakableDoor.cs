using UnityEngine;

/// <summary>
/// Gestiona la detección de impactos y el estado
/// físico y visual de una puerta de la carrera.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class BreakableDoor : MonoBehaviour
{
    #region Variables

    #region References

    private DoorRowController rowController;

    private Collider[] doorColliders;
    private Renderer[] doorRenderers;

    #endregion

    #region Configuration

    [Header("Impact Configuration")]

    [Tooltip("Velocidad mínima necesaria para romper la puerta")]
    [SerializeField, Min(0f)]
    private float minImpactSpeed = 2f;

    #endregion

    #region State

    private int doorIndex;

    private bool isBroken;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        doorColliders =
            GetComponentsInChildren<Collider>(true);

        doorRenderers =
            GetComponentsInChildren<Renderer>(true);
    }

    /// <summary>
    /// Asigna el controlador y el índice de la puerta.
    /// </summary>
    public void Initialize(
        DoorRowController controller,
        int index)
    {
        rowController = controller;
        doorIndex = index;
    }

    #endregion

    #region Collision Detection

    private void OnCollisionEnter(Collision collision)
    {
        if (rowController == null) return;

        if (!rowController.IsSpawned) return;

        if (!rowController.IsServer) return;

        if (isBroken) return;

        PlayerController player =
            collision.collider
                .GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated)
            return;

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

        if (impactSpeed < minImpactSpeed)
            return;

        rowController.TryBreakDoor(
            doorIndex,
            player
        );
    }

    #endregion

    #region Door State

    /// <summary>
    /// Actualiza el estado físico y visual de la puerta.
    /// Se ejecuta tanto en el servidor como en los clientes.
    /// </summary>
    public void SetBroken(bool value)
    {
        isBroken = value;

        foreach (Collider doorCollider in doorColliders)
        {
            doorCollider.enabled = !isBroken;
        }

        foreach (Renderer doorRenderer in doorRenderers)
        {
            doorRenderer.enabled = !isBroken;
        }
    }

    #endregion
}