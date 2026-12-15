using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Clase base de las superficies capaces
/// de transportar a los jugadores.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
public abstract class MovingSurface : NetworkBehaviour
{
    #region References

    protected Rigidbody rb;

    #endregion

    #region Properties

    public Vector3 LinearVelocity
    {
        get;
        protected set;
    }

    public Vector3 AngularVelocity
    {
        get;
        protected set;
    }

    #endregion

    #region Initialization

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    #endregion

    #region Surface Movement

    /// <summary>
    /// Devuelve la velocidad de la superficie
    /// en una posición concreta del mundo.
    /// </summary>
    public Vector3 GetVelocityAtPoint(Vector3 worldPoint)
    {
        Vector3 offset =
            worldPoint - rb.worldCenterOfMass;

        Vector3 rotationalVelocity = Vector3.Cross(
            AngularVelocity,
            offset
        );

        return LinearVelocity + rotationalVelocity;
    }

    /// <summary>
    /// Reinicia las velocidades de la superficie.
    /// </summary>
    protected void ResetSurfaceVelocity()
    {
        LinearVelocity = Vector3.zero;
        AngularVelocity = Vector3.zero;
    }

    #endregion
}