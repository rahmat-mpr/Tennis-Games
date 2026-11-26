using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// A court type. Real tennis courts differ mainly in how the ball leaves the ground: clay grips the ball
    /// (slower, higher bounce), grass lets it skid (faster, lower), hard courts sit in between.
    /// </summary>
    [CreateAssetMenu(menuName = "Tennis Arcade/Court Surface", fileName = "Court")]
    public class CourtSurface : ScriptableObject
    {
        public string displayName = "Hard";
        public Color courtColor = new(0.16f, 0.34f, 0.62f);
        public Color apronColor = new(0.18f, 0.42f, 0.36f);

        [Tooltip("Share of vertical speed kept on a bounce (higher = bounces higher).")]
        [Range(0.5f, 0.95f)] public float restitution = 0.75f;
        [Tooltip("Share of horizontal speed kept on a bounce (lower = slower court).")]
        [Range(0.5f, 1f)] public float friction = 0.85f;

        [Tooltip("Dust kicked up on each bounce (clay). Alpha 0 = none.")]
        public Color dustColor = Color.clear;
    }
}
