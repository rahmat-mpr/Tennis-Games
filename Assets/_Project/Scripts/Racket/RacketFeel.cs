using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// How the strings send the ball back, in one asset so it can be tuned in the headset: edits made in Play mode stay
    /// after Play mode ends. The head's size stays on <see cref="Racket"/>, because it has to match the 3D model.
    /// </summary>
    [CreateAssetMenu(menuName = "Tennis Arcade/Racket Feel", fileName = "Racket Feel")]
    public class RacketFeel : ScriptableObject
    {
        [Header("Bounce off the strings")]
        [Tooltip("Share of the ball's speed into the strings that comes back out (higher = livelier strings).")]
        [Range(0f, 1f)] public float restitution = 0.8f;
        [Tooltip("Share of the ball's speed along the strings that is kept (lower = the strings grip the ball more).")]
        [Range(0f, 1f)] public float tangentKeep = 0.7f;

        [Header("Sweet spot")]
        [Tooltip("Radius around the middle of the strings, metres.")]
        [Min(0f)] public float sweetSpotRadius = 0.065f;
        [Tooltip("Pace multiplier for a sweet-spot hit (1.15 = 15 % faster).")]
        [Min(1f)] public float sweetSpotBoost = 1.15f;

        [Header("Return speed (m/s)")]
        [Tooltip("A forward return is never slower than this, so a soft block still reaches the far court.")]
        [Min(0f)] public float minReturnSpeed = 9f;
        [Min(1f)] public float maxReturnSpeed = 32f;

        [Header("Haptics")]
        [Tooltip("Hit rumble strength (0-1) for a still racket and for a full swing.")]
        public Vector2 hitRumble = new(0.35f, 1f);
        [Tooltip("Swing speed (m/s) that gives the full rumble.")]
        [Min(0.1f)] public float fullRumbleSwing = 12f;
    }
}
