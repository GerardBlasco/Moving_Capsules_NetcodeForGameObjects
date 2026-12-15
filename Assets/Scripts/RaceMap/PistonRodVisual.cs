using UnityEngine;

/// <summary>
/// Actualiza la posición, orientación y longitud
/// del vástago de un pistón según sus extremos.
/// </summary>
public class PistonRodVisual : MonoBehaviour
{
    #region References

    [Header("References")]

    [Tooltip("Punto fijo situado dentro de la base")]
    [SerializeField] private Transform rodStart;

    [Tooltip("Punto móvil situado dentro del cabezal")]
    [SerializeField] private Transform rodEnd;

    #endregion

    #region Configuration

    [Header("Visual Configuration")]

    [Tooltip("Diámetro del vástago")]
    [SerializeField, Min(0.01f)]
    private float rodDiameter = 0.8f;

    [Tooltip("Altura original de la malla sin escalar")]
    [SerializeField, Min(0.01f)]
    private float meshHeight = 2f;

    #endregion

    #region Initialization

    private void Start()
    {
        UpdateRodVisual();
    }

    #endregion

    #region Visual Update

    private void LateUpdate()
    {
        UpdateRodVisual();
    }

    /// <summary>
    /// Ajusta el vástago para conectar los dos extremos.
    /// </summary>
    private void UpdateRodVisual()
    {
        if (rodStart == null || rodEnd == null)
            return;

        Vector3 startPosition = rodStart.position;
        Vector3 endPosition = rodEnd.position;

        Vector3 direction =
            endPosition - startPosition;

        float distance = direction.magnitude;

        // Colocamos el vástago en el punto medio.
        transform.position =
            (startPosition + endPosition) * 0.5f;

        // Orientamos el eje Y hacia el cabezal.
        if (distance > 0.001f)
        {
            transform.rotation =
                Quaternion.FromToRotation(
                    Vector3.up,
                    direction.normalized
                );
        }

        // Ajustamos únicamente la longitud del cilindro.
        transform.localScale = new Vector3(
            rodDiameter,
            distance / meshHeight,
            rodDiameter
        );
    }

    #endregion
}