using UnityEngine;

/// <summary>
/// Gestiona el viento global del mapa.
/// Proporciona una velocidad externa constante
/// que afecta al movimiento de los jugadores.
/// </summary>
public class WindController : MonoBehaviour
{
    #region Variables

    #region Singleton

    public static WindController Instance { get; private set; }

    #endregion

    #region Configuration

    [Header("Wind Configuration")]

    [Tooltip("Determina si el viento está activo")]
    [SerializeField] private bool windEnabled = true;

    [Tooltip("Dirección global del viento")]
    [SerializeField]
    private Vector3 windDirection =
        Vector3.forward;

    [Tooltip("Velocidad del viento en metros por segundo")]
    [SerializeField, Min(0f)]
    private float windSpeed = 7f;

    [Header("Knockback Configuration")]

    [Tooltip("Aceleración del viento durante un knockback")]
    [SerializeField, Min(0f)]
    private float knockbackWindAcceleration = 5f;

    [Header("Debug")]

    [SerializeField] private bool showGizmos = true;

    [SerializeField, Min(0f)]
    private float gizmoLength = 10f;

    #endregion

    #region Properties

    /// <summary>
    /// Devuelve la dirección horizontal normalizada
    /// del viento.
    /// </summary>
    public Vector3 WindDirection
    {
        get
        {
            Vector3 direction = windDirection;
            direction.y = 0f;

            return direction.normalized;
        }
    }

    /// <summary>
    /// Velocidad externa producida por el viento.
    /// </summary>
    public Vector3 WindVelocity =>
        IsWindActive
            ? WindDirection * windSpeed
            : Vector3.zero;

    /// <summary>
    /// Aceleración aplicada durante un knockback.
    /// </summary>
    public Vector3 WindAcceleration =>
        IsWindActive
            ? WindDirection * knockbackWindAcceleration
            : Vector3.zero;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    #endregion

    #region Wind Management

    /// <summary>
    /// Activa o desactiva el viento.
    /// </summary>
    public void SetWindEnabled(bool value)
    {
        windEnabled = value;
    }

    /// <summary>
    /// Modifica la velocidad del viento.
    /// </summary>
    public void SetWindSpeed(float value)
    {
        windSpeed = Mathf.Max(0f, value);
    }

    /// <summary>
    /// Modifica la dirección global del viento.
    /// </summary>
    public void SetWindDirection(Vector3 direction)
    {
        windDirection = direction;
    }

    #endregion

    #region Debug

    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        Vector3 direction = WindDirection;

        if (direction == Vector3.zero) return;

        Vector3 origin = transform.position;

        Vector3 end =
            origin + direction * gizmoLength;

        Gizmos.color = windEnabled
            ? Color.cyan
            : Color.gray;

        Gizmos.DrawLine(origin, end);

        Vector3 right =
            Quaternion.Euler(0f, 150f, 0f)
            * direction;

        Vector3 left =
            Quaternion.Euler(0f, -150f, 0f)
            * direction;

        Gizmos.DrawLine(end, end + right * 2f);
        Gizmos.DrawLine(end, end + left * 2f);
    }

    #endregion

    private bool IsWindActive
    {
        get
        {
            if (!windEnabled) return false;

            SurvivalGameManager gameManager =
                SurvivalGameManager.Instance;

            if (gameManager == null) return false;

            return gameManager.MatchStarted &&
                   !gameManager.MatchFinished;
        }
    }
}