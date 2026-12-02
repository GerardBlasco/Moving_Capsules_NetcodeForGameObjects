using UnityEngine;

/// <summary>
/// Tipos de zonas de aparición disponibles.
/// </summary>
public enum SpawnZoneType
{
    Rectangle,
    Frame
}

/// <summary>
/// Define una zona rectangular de aparición,
/// con la posibilidad de excluir su parte central.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class SpawnZone : MonoBehaviour
{
    #region Variables

    [Header("References")]

    [SerializeField] private BoxCollider spawnArea;

    [Header("Spawn Configuration")]

    [SerializeField]
    private SpawnZoneType zoneType =
        SpawnZoneType.Rectangle;

    [Tooltip("Altura adicional de aparición del jugador")]
    [SerializeField, Min(0f)] private float spawnHeight = 1f;

    [Tooltip("Distancia mínima respecto a los bordes exteriores")]
    [SerializeField, Min(0f)] private float edgePadding = 0.5f;

    [Header("Frame Configuration")]

    [Tooltip("Dimensiones de la zona central excluida")]
    [SerializeField]
    private Vector2 innerSize =
        new Vector2(10f, 10f);

    #endregion

    #region Initialization

    private void Reset()
    {
        spawnArea = GetComponent<BoxCollider>();
        spawnArea.isTrigger = true;
    }

    private void Awake()
    {
        if (spawnArea == null)
        {
            spawnArea = GetComponent<BoxCollider>();
        }
    }

    #endregion

    #region Spawn Position

    /// <summary>
    /// Devuelve una posición aleatoria válida
    /// dentro de la zona de aparición.
    /// </summary>
    public Vector3 GetRandomSpawnPosition()
    {
        Vector3 center = spawnArea.center;
        Vector3 halfSize = spawnArea.size * 0.5f;

        float availableX = Mathf.Max(
            0f, halfSize.x - edgePadding
        );

        float availableZ = Mathf.Max(
            0f, halfSize.z - edgePadding
        );

        Vector2 randomPosition;

        if (zoneType == SpawnZoneType.Frame)
        {
            randomPosition = GetRandomFramePosition(
                availableX,
                availableZ
            );
        }
        else
        {
            randomPosition = new Vector2(
                Random.Range(-availableX, availableX),
                Random.Range(-availableZ, availableZ)
            );
        }

        Vector3 localPosition = new Vector3(
            center.x + randomPosition.x,
            center.y,
            center.z + randomPosition.y
        );

        Vector3 worldPosition =
            spawnArea.transform.TransformPoint(localPosition);

        return worldPosition + Vector3.up * spawnHeight;
    }

    /// <summary>
    /// Genera una posición aleatoria fuera
    /// del rectángulo central excluido.
    /// </summary>
    private Vector2 GetRandomFramePosition(
        float outerX, float outerZ)
    {
        float innerX = Mathf.Clamp(
            innerSize.x * 0.5f, 0f, outerX
        );

        float innerZ = Mathf.Clamp(
            innerSize.y * 0.5f, 0f, outerZ
        );

        // Calculamos el área de cada franja.
        float horizontalArea =
            (outerX * 2f) * (outerZ - innerZ);

        float verticalArea =
            (outerX - innerX) * (innerZ * 2f);

        float totalArea =
            horizontalArea * 2f + verticalArea * 2f;

        if (totalArea <= 0f)
        {
            throw new System.InvalidOperationException(
                "SpawnZone: No hay espacio válido para aparecer."
            );
        }

        float selection = Random.Range(0f, totalArea);

        // Franja superior.
        if (selection < horizontalArea)
        {
            return new Vector2(
                Random.Range(-outerX, outerX),
                Random.Range(innerZ, outerZ)
            );
        }

        selection -= horizontalArea;

        // Franja inferior.
        if (selection < horizontalArea)
        {
            return new Vector2(
                Random.Range(-outerX, outerX),
                Random.Range(-outerZ, -innerZ)
            );
        }

        selection -= horizontalArea;

        // Franja izquierda.
        if (selection < verticalArea)
        {
            return new Vector2(
                Random.Range(-outerX, -innerX),
                Random.Range(-innerZ, innerZ)
            );
        }

        // Franja derecha.
        return new Vector2(
            Random.Range(innerX, outerX),
            Random.Range(-innerZ, innerZ)
        );
    }

    #endregion

    #region Gizmos

    private void OnDrawGizmos()
    {
        BoxCollider area = spawnArea != null
            ? spawnArea
            : GetComponent<BoxCollider>();

        if (area == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;

        Gizmos.matrix = area.transform.localToWorldMatrix;

        Vector3 center = area.center;

        float outerX = Mathf.Max(
            0f, area.size.x * 0.5f - edgePadding
        );

        float outerZ = Mathf.Max(
            0f, area.size.z * 0.5f - edgePadding
        );

        float height = area.size.y;

        Gizmos.color = Color.green;

        Gizmos.DrawWireCube(
            center,
            new Vector3(outerX * 2f, height, outerZ * 2f)
        );

        if (zoneType == SpawnZoneType.Rectangle)
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.15f);

            Gizmos.DrawCube(
                center,
                new Vector3(outerX * 2f, height, outerZ * 2f)
            );
        }
        else
        {
            float innerX = Mathf.Clamp(
                innerSize.x * 0.5f, 0f, outerX
            );

            float innerZ = Mathf.Clamp(
                innerSize.y * 0.5f, 0f, outerZ
            );

            float horizontalDepth = outerZ - innerZ;
            float verticalWidth = outerX - innerX;

            Gizmos.color = new Color(0f, 1f, 0f, 0.15f);

            // Franja superior.
            Gizmos.DrawCube(
                center + Vector3.forward *
                ((outerZ + innerZ) * 0.5f),
                new Vector3(
                    outerX * 2f, height, horizontalDepth
                )
            );

            // Franja inferior.
            Gizmos.DrawCube(
                center + Vector3.back *
                ((outerZ + innerZ) * 0.5f),
                new Vector3(
                    outerX * 2f, height, horizontalDepth
                )
            );

            // Franja izquierda.
            Gizmos.DrawCube(
                center + Vector3.left *
                ((outerX + innerX) * 0.5f),
                new Vector3(
                    verticalWidth, height, innerZ * 2f
                )
            );

            // Franja derecha.
            Gizmos.DrawCube(
                center + Vector3.right *
                ((outerX + innerX) * 0.5f),
                new Vector3(
                    verticalWidth, height, innerZ * 2f
                )
            );

            // Zona central excluida.
            Gizmos.color = new Color(1f, 0f, 0f, 0.15f);

            Gizmos.DrawCube(
                center,
                new Vector3(innerX * 2f, height, innerZ * 2f)
            );

            Gizmos.color = Color.red;

            Gizmos.DrawWireCube(
                center,
                new Vector3(innerX * 2f, height, innerZ * 2f)
            );
        }

        Gizmos.matrix = previousMatrix;
    }

    #endregion
}