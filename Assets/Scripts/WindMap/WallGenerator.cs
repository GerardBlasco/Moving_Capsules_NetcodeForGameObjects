using UnityEngine;

/// <summary>
/// Genera una pared modular formada por bloques independientes.
/// Permite construir y modificar la geometría desde el editor.
/// </summary>
public class WallGenerator : MonoBehaviour
{
    #region Variables

    [Header("References")]

    [SerializeField] private GameObject tilePrefab;

    [Header("Wall Configuration")]

    [SerializeField, Min(1)] private int columns = 10;
    [SerializeField, Min(1)] private int rows = 3;

    [Header("Tile Dimensions")]

    [SerializeField, Min(0.01f)] private float tileWidth = 3f;
    [SerializeField, Min(0.01f)] private float tileHeight = 2f;
    [SerializeField, Min(0.01f)] private float tileDepth = 0.5f;

    #endregion

    #region Wall Generation

    /// <summary>
    /// Genera todos los bloques de la pared.
    /// </summary>
    [ContextMenu("Generate Wall")]
    public void GenerateWall()
    {
        if (Application.isPlaying) return;

        if (tilePrefab == null)
        {
            Debug.LogWarning("No se ha asignado Tile Prefab.");
            return;
        }

        ClearWall();

        float wallWidth = columns * tileWidth;

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int index = row * columns + column;

                float x = -wallWidth / 2f
                          + tileWidth / 2f
                          + column * tileWidth;

                float y = tileHeight / 2f
                          + row * tileHeight;

                GameObject tile;

#if UNITY_EDITOR
                tile = (GameObject)
                    UnityEditor.PrefabUtility.InstantiatePrefab(
                        tilePrefab,
                        transform
                    );

                UnityEditor.Undo.RegisterCreatedObjectUndo(
                    tile,
                    "Generate Wall Tile"
                );
#else
                tile = Instantiate(tilePrefab, transform);
#endif

                tile.name = $"WallTile_{index:D2}";

                tile.transform.localPosition =
                    new Vector3(x, y, 0f);

                tile.transform.localRotation =
                    Quaternion.identity;

                tile.transform.localScale =
                    new Vector3(
                        tileWidth,
                        tileHeight,
                        tileDepth
                    );
            }
        }

        Debug.Log(
            $"{gameObject.name}: " +
            $"Pared generada con {columns * rows} bloques."
        );
    }

    /// <summary>
    /// Elimina los bloques generados anteriormente.
    /// </summary>
    [ContextMenu("Clear Wall")]
    public void ClearWall()
    {
        if (Application.isPlaying) return;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child =
                transform.GetChild(i).gameObject;

            if (!child.name.StartsWith("WallTile_"))
                continue;

#if UNITY_EDITOR
            UnityEditor.Undo.DestroyObjectImmediate(child);
#else
            DestroyImmediate(child);
#endif
        }
    }

    #endregion
}