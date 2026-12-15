using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using DG.Tweening;

/// <summary>
/// Aplica knockback a los jugadores que impactan
/// contra el bumper y reproduce su animación.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class BumperController : NetworkBehaviour
{
    #region Variables

    #region References

    [Header("References")]

    [Tooltip("Objeto visual que se escala al impactar")]
    [SerializeField]
    private Transform visualTransform;

    private Vector3 ogScale;

    private Sequence bumpSequence;

    #endregion

    #region Knockback Configuration

    [Header("Knockback Configuration")]

    [SerializeField, Min(0f)]
    private float bumpForce = 10f;

    [SerializeField, Min(0f)]
    private float verticalForce = 2f;

    [SerializeField, Min(0f)]
    private float knockbackDuration = 0.8f;

    [SerializeField, Min(0f)]
    private float hitCooldown = 1f;

    private readonly Dictionary<ulong, float>
        nextHitTimes = new();

    #endregion

    #region Animation Configuration

    [Header("Animation Configuration")]

    [SerializeField, Min(1f)]
    private float scaleMultiplier = 1.2f;

    [SerializeField, Min(0.01f)]
    private float expandDuration = 0.15f;

    [SerializeField, Min(0.01f)]
    private float recoverDuration = 0.3f;

    #endregion

    #endregion

    #region Initialization

    private void Awake()
    {
        if (visualTransform == null)
        {
            visualTransform = transform;
        }

        ogScale = visualTransform.localScale;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        nextHitTimes.Clear();
    }

    public override void OnNetworkDespawn()
    {
        nextHitTimes.Clear();

        StopBumperAnimation();

        base.OnNetworkDespawn();
    }

    #endregion

    #region Collision Detection

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer || !IsSpawned) return;

        PlayerController player =
            collision.collider
                .GetComponentInParent<PlayerController>();

        if (player == null || !player.IsSpawned)
            return;

        if (player.IsEliminated)
            return;

        RaceGameManager raceManager =
            RaceGameManager.Instance;

        if (raceManager != null)
        {
            if (!raceManager.IsSpawned ||
                !raceManager.IsRacing)
            {
                return;
            }

            if (!raceManager.IsParticipant(
                player.OwnerClientId))
            {
                return;
            }
        }

        ulong clientId = player.OwnerClientId;

        if (nextHitTimes.TryGetValue(
            clientId,
            out float nextHitTime))
        {
            if (Time.time < nextHitTime)
                return;
        }

        Vector3 bumpDirection =
            player.transform.position -
            transform.position;

        bumpDirection.y = 0f;

        if (bumpDirection.sqrMagnitude < 0.001f)
        {
            bumpDirection =
                -collision.GetContact(0).normal;

            bumpDirection.y = 0f;
        }

        bumpDirection.Normalize();

        Vector3 knockback =
            bumpDirection * bumpForce +
            Vector3.up * verticalForce;

        player.AddKnockback(
            knockback,
            knockbackDuration
        );

        nextHitTimes[clientId] =
            Time.time + hitCooldown;

        PlayBumperAnimationClientRpc();
    }

    #endregion

    #region Animation

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayBumperAnimationClientRpc()
    {
        StopBumperAnimation();

        bumpSequence = DOTween.Sequence();

        bumpSequence.Append(
            visualTransform
                .DOScale(
                    ogScale * scaleMultiplier,
                    expandDuration
                )
                .SetEase(Ease.OutElastic)
        );

        bumpSequence.Append(
            visualTransform
                .DOScale(
                    ogScale,
                    recoverDuration
                )
                .SetEase(Ease.OutElastic)
        );
    }

    private void StopBumperAnimation()
    {
        if (bumpSequence != null)
        {
            bumpSequence.Kill();
            bumpSequence = null;
        }

        if (visualTransform != null)
        {
            visualTransform.localScale = ogScale;
        }
    }

    public override void OnDestroy()
    {
        StopBumperAnimation();

        base.OnDestroy();
    }

    #endregion
}