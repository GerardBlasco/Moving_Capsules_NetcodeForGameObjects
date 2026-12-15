using UnityEngine;

/// <summary>
/// Gestiona una plataforma giratoria capaz de
/// transportar a los jugadores sobre su superficie.
/// </summary>
[DefaultExecutionOrder(-100)]
public class RotatingPlatform : MovingSurface
{
    #region Variables

    #region Rotation Configuration

    [Header("Rotation Configuration")]

    [Tooltip("Velocidad de rotación en grados por segundo")]
    [SerializeField, Min(0f)]
    private float rotationSpeed = 40f;

    [Tooltip("Eje local de rotación de la plataforma")]
    [SerializeField]
    private Vector3 rotationAxis = Vector3.up;

    [Tooltip("Invierte el sentido de rotación")]
    [SerializeField]
    private bool reverseRotation = false;

    [Tooltip("Ángulo inicial de la plataforma")]
    [SerializeField, Range(0f, 360f)]
    private float startAngle = 0f;

    #endregion

    #region Match Configuration

    [Header("Match Configuration")]

    [Tooltip("Espera a que comience la carrera")]
    [SerializeField]
    private bool waitForRaceStart = true;

    #endregion

    #region Debug

    [Header("Debug")]

    [SerializeField]
    private bool showGizmos = true;

    [SerializeField, Min(0.1f)]
    private float gizmoRadius = 4f;

    #endregion

    #endregion

    #region Initialization

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        ResetSurfaceVelocity();

        if (!IsServer) return;

        if (rotationAxis.sqrMagnitude < 0.001f)
        {
            Debug.LogWarning(
                $"{name}: Eje de rotación inválido."
            );

            return;
        }

        Quaternion initialOffset =
            Quaternion.AngleAxis(
                startAngle,
                rotationAxis.normalized
            );

        rb.rotation *= initialOffset;
    }

    public override void OnNetworkDespawn()
    {
        ResetSurfaceVelocity();

        base.OnNetworkDespawn();
    }

    #endregion

    #region Rotation

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned) return;

        if (!CanRotate() ||
            rotationAxis.sqrMagnitude < 0.001f)
        {
            ResetSurfaceVelocity();

            return;
        }

        Vector3 localAxis =
            rotationAxis.normalized;

        Vector3 worldAxis =
            rb.rotation * localAxis;

        float direction =
            reverseRotation ? -1f : 1f;

        float signedSpeed =
            rotationSpeed * direction;

        // El disco no cambia de posición.
        LinearVelocity = Vector3.zero;

        // Velocidad angular expresada en radianes
        // por segundo y coordenadas globales.
        AngularVelocity =
            worldAxis *
            signedSpeed *
            Mathf.Deg2Rad;

        float rotationAmount =
            signedSpeed * Time.fixedDeltaTime;

        Quaternion deltaRotation =
            Quaternion.AngleAxis(
                rotationAmount,
                localAxis
            );

        rb.MoveRotation(
            rb.rotation * deltaRotation
        );
    }

    #endregion

    #region Match State

    /// <summary>
    /// Comprueba si la plataforma puede girar
    /// según el estado actual de la carrera.
    /// </summary>
    private bool CanRotate()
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

        if (rotationAxis.sqrMagnitude < 0.001f)
            return;

        Vector3 worldAxis =
            transform.TransformDirection(
                rotationAxis.normalized
            );

        Gizmos.color = Color.cyan;

        Gizmos.DrawLine(
            transform.position,
            transform.position + worldAxis * 3f
        );

        Vector3 radialDirection =
            Vector3.Cross(worldAxis, Vector3.forward);

        if (radialDirection.sqrMagnitude < 0.001f)
        {
            radialDirection =
                Vector3.Cross(worldAxis, Vector3.right);
        }

        radialDirection.Normalize();

        const int segments = 48;

        Vector3 previousPoint =
            transform.position +
            radialDirection * gizmoRadius;

        for (int i = 1; i <= segments; i++)
        {
            float angle =
                360f * i / segments;

            Vector3 nextPoint =
                transform.position +
                Quaternion.AngleAxis(angle, worldAxis) *
                radialDirection *
                gizmoRadius;

            Gizmos.DrawLine(
                previousPoint,
                nextPoint
            );

            previousPoint = nextPoint;
        }

    }

    #endregion
}