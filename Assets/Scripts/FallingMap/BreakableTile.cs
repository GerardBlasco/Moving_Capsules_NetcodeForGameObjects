using UnityEngine;

/// <summary>
/// Gestiona el comportamiento individual de un círculo.
/// </summary>
public class BreakableTile : MonoBehaviour
{
    #region Variables

    [Header("State")]

    [SerializeField] private bool isBreakable;
    [SerializeField] private bool isBroken;

    private FloorController floorController;
    private int tileIndex;

    public bool IsBreakable => isBreakable;
    public bool IsBroken => isBroken;

    [Header("Break Configuration")]

    [Tooltip("Velocidad vertical mínima de impacto necesaria para romper el círculo")]
    private float minImpactSpeed = 4f;

    #endregion

    #region Initialization

    /// <summary>
    /// Inicializa las referencias del círculo.
    /// </summary>
    public void Initialize(FloorController floor, int index)
    {
        floorController = floor;
        tileIndex = index;
    }

    /// <summary>
    /// Establece si el círculo puede romperse.
    /// </summary>
    public void SetBreakable(bool value)
    {
        isBreakable = value;
    }

    #endregion

    #region Collision

    private void OnCollisionEnter(Collision collision)
    {
        if (floorController == null) return;

        // Solo el servidor gestiona la rotura.
        if (!floorController.IsServer) return;

        if (!isBreakable || isBroken) return;

        // Comprobamos que la colisión pertenece a un jugador.
        PlayerController player =
            collision.collider.GetComponentInParent<PlayerController>();

        if (player == null) return;

        // Comprobamos la velocidad vertical del impacto.
        float impactSpeed = Mathf.Abs(collision.relativeVelocity.y);

        if (impactSpeed < minImpactSpeed) return;

        // Comprobamos que el impacto se produce desde arriba.
        foreach (ContactPoint contact in collision.contacts)
        {
            if (Vector3.Dot(contact.normal, Vector3.down) > 0.5f)
            {
                floorController.BreakTile(tileIndex);
                return;
            }
        }
    }

    #endregion

    #region Break

    /// <summary>
    /// Aplica el estado de rotura del círculo.
    /// </summary>
    public void SetBroken(bool value)
    {
        isBroken = value;

        gameObject.SetActive(!value);
    }

    #endregion
}