using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes Pip ride along on a moving platform (Ferris wheel gondolas, moving platforms).
///
/// WHY IT'S NEEDED
/// A moving kinematic platform doesn't drag a dynamic Rigidbody2D (Pip) with it; she'd slide off,
/// get shoved up through it, or float above it as it drops away.
///
/// HOW (smooth, no jitter)
/// While Pip stands on top, the platform's own velocity is ADDED to hers for the physics step,
/// so the physics engine moves them together (her interpolation stays smooth, and she's never
/// pushed out of the floor, which used to make her flicker between "standing" and "jumping").
/// At the start of the next step it is taken back off, so PlayerController only ever sees her own
/// running/jumping speed.
///
///   1. The driver (e.g. RotatingWheel, early in the step) calls MoveTo(target): the last step's
///      boost is removed from Pip and the platform's velocity for this step is worked out.
///   2. PlayerController runs as normal.
///   3. This script (late in the step) checks whether Pip is standing on top and, if so, adds
///      the platform's velocity to hers.
///
/// Platforms without a driver still work: their velocity is measured from how far they moved.
///
/// Setup: on the moving platform, next to its kinematic Rigidbody2D and solid collider.
/// </summary>
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(Rigidbody2D))]
public class PlatformCarrier : MonoBehaviour
{
    [SerializeField, Tooltip("How far above the platform's top Pip's feet can be and still count as standing on it.")]
    private float standTolerance = 0.25f;

    private Rigidbody2D _body;
    private Collider2D _collider;
    private Vector2 _lastPosition;
    private Vector2 _velocity;          // The platform's velocity for this physics step.
    private bool _drivenThisStep;
    private Rigidbody2D _boosted;       // Who got the platform's velocity added last step...
    private Vector2 _boost;             // ...and how much.

    /// <summary>The solid colliders of every moving platform in the level. Only Pip rides them:
    /// enemies ignore them completely (EnemyBase), so they can't hitch a ride on the wheel.</summary>
    public static readonly List<Collider2D> AllColliders = new List<Collider2D>();

    private void OnEnable()
    {
        if (_collider == null)
            _collider = GetComponent<Collider2D>();
        if (_collider != null && !AllColliders.Contains(_collider))
            AllColliders.Add(_collider);
    }

    /// <summary>For tests and animation: is Pip riding right now?</summary>
    public bool HasRider => _boosted != null;

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _collider = GetComponent<Collider2D>();
        _lastPosition = _body.position;
    }

    private void OnDisable()
    {
        RemoveBoost();
        AllColliders.Remove(_collider);
    }

    /// <summary>Moves the platform to 'target' this physics step. Call it from FixedUpdate, before Pip moves.</summary>
    public void MoveTo(Vector2 target)
    {
        RemoveBoost();
        _velocity = (target - _body.position) / Time.fixedDeltaTime;
        _body.MovePosition(target);
        _drivenThisStep = true;
    }

    private void FixedUpdate()
    {
        if (!_drivenThisStep)
        {
            // No driver: measure how far we moved since last step.
            RemoveBoost();
            _velocity = (_body.position - _lastPosition) / Time.fixedDeltaTime;
        }
        _drivenThisStep = false;
        _lastPosition = _body.position;

        PlayerController pip = PlayerController.Current;
        Rigidbody2D rider = pip != null ? pip.GetComponent<Rigidbody2D>() : null;
        if (rider == null || !IsStandingOnTop(pip, rider))
            return;

        rider.linearVelocity += _velocity;
        _boosted = rider;
        _boost = _velocity;
    }

    private void RemoveBoost()
    {
        if (_boosted != null)
            _boosted.linearVelocity -= _boost;
        _boosted = null;
        _boost = Vector2.zero;
    }

    // Pip's pivot is at her feet: on top = feet near our top edge, over the platform, and not
    // flying upward off it (a jump).
    private bool IsStandingOnTop(PlayerController pip, Rigidbody2D rider)
    {
        if (pip.IsDashing && !pip.IsGrounded)
            return false;

        Bounds b = _collider.bounds;
        Vector2 feet = rider.position;
        float halfWidth = 0.3f;
        if (rider.TryGetComponent(out Collider2D body))
            halfWidth = body.bounds.extents.x * 0.8f;

        bool overIt = feet.x > b.min.x - halfWidth && feet.x < b.max.x + halfWidth;
        bool atTop = feet.y > b.max.y - 0.2f && feet.y < b.max.y + standTolerance;
        bool notJumping = rider.linearVelocity.y <= 0.5f;
        return overIt && atTop && notJumping;
    }
}
