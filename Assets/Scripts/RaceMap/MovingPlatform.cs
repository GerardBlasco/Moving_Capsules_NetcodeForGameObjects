using UnityEngine;

/// <summary>
/// Desplaza una plataforma entre dos posiciones
/// y proporciona su velocidad a los jugadores.
/// </summary>
[DefaultExecutionOrder(-100)]
public class MovingPlatform : MovingSurface
{
    #region Variables

    #region Movement Configuration

    [Header("Movement Configuration")]

    [Tooltip("Primer extremo respecto a la posición inicial")]
    [SerializeField]
    private Vector3 pointA = new(-1.5f, 0f, 0f);

    [Tooltip("Segundo extremo respecto a la posición inicial")]
    [SerializeField]
    private Vector3 pointB = new(1.5f, 0f, 0f);

    [Tooltip("Velocidad de desplazamiento en metros por segundo")]
    [SerializeField, Min(0.01f)]
    private float moveSpeed = 2f;

    [Tooltip("Tiempo de espera al alcanzar cada extremo")]
    [SerializeField, Min(0f)]
    private float waitDuration = 0f;

    [Tooltip("Desfase inicial dentro del ciclo completo")]
    [SerializeField, Range(0f, 1f)]
    private float startOffset = 0f;

    #endregion

    #region Match Configuration

    [Header("Match Configuration")]

    [SerializeField]
    private bool waitForRaceStart = true;

    #endregion

    #region Debug

    [Header("Debug")]

    [SerializeField]
    private bool showGizmos = true;

    #endregion

    #region Movement State

    private Vector3 initialPosition;

    private Vector3 worldPointA;
    private Vector3 worldPointB;

    private float travelDuration;
    private float cycleDuration;
    private float elapsedTime;

    #endregion

    #endregion

    #region Initialization

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer) return;

        initialPosition = rb.position;

        worldPointA =
            initialPosition + rb.rotation * pointA;

        worldPointB =
            initialPosition + rb.rotation * pointB;

        float distance = Vector3.Distance(
            worldPointA,
            worldPointB
        );

        travelDuration =
            distance / Mathf.Max(moveSpeed, 0.01f);

        cycleDuration =
            travelDuration * 2f +
            waitDuration * 2f;

        elapsedTime = cycleDuration * startOffset;

        rb.position = EvaluatePosition(elapsedTime);

        ResetSurfaceVelocity();
    }

    public override void OnNetworkDespawn()
    {
        ResetSurfaceVelocity();

        base.OnNetworkDespawn();
    }

    #endregion

    #region Movement

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned) return;

        if (!CanMove() || travelDuration <= 0f)
        {
            ResetSurfaceVelocity();
            return;
        }

        elapsedTime += Time.fixedDeltaTime;

        elapsedTime = Mathf.Repeat(
            elapsedTime,
            cycleDuration
        );

        Vector3 nextPosition =
            EvaluatePosition(elapsedTime);

        LinearVelocity =
            (nextPosition - rb.position) /
            Time.fixedDeltaTime;

        rb.MovePosition(nextPosition);
    }

    /// <summary>
    /// Calcula la posición correspondiente
    /// a un instante del ciclo.
    /// </summary>
    private Vector3 EvaluatePosition(float time)
    {
        if (travelDuration <= 0f)
            return worldPointA;

        // Desplazamiento desde A hasta B.
        if (time < travelDuration)
        {
            return Vector3.Lerp(
                worldPointA,
                worldPointB,
                time / travelDuration
            );
        }

        time -= travelDuration;

        // Espera en B.
        if (time < waitDuration)
            return worldPointB;

        time -= waitDuration;

        // Desplazamiento desde B hasta A.
        if (time < travelDuration)
        {
            return Vector3.Lerp(
                worldPointB,
                worldPointA,
                time / travelDuration
            );
        }

        // Espera en A.
        return worldPointA;
    }

    #endregion

    #region Match State

    private bool CanMove()
    {
        if (!waitForRaceStart)
            return true;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager == null)
            return true;

        return raceManager.IsSpawned &&
               raceManager.IsRacing;
    }

    #endregion

    #region Debug

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;

        Vector3 origin =
            Application.isPlaying && IsSpawned && IsServer
                ? initialPosition
                : transform.position;

        Vector3 a =
            origin + transform.rotation * pointA;

        Vector3 b =
            origin + transform.rotation * pointB;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(a, 0.3f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(b, 0.3f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(a, b);
    }

    #endregion
}