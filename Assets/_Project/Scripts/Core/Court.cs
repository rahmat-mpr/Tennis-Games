using UnityEngine;

namespace TennisArcade
{
    /// <summary>Real tennis court dimensions in metres. The net sits on z = 0, the player defends z &lt; 0.</summary>
    public static class Court
    {
        public const float HalfLength = 11.885f;
        public const float SinglesHalfWidth = 4.115f;
        public const float DoublesHalfWidth = 5.485f;
        public const float ServiceLineZ = 6.40f;
        public const float NetHeightCenter = 0.914f;
        public const float NetHeightPost = 1.07f;
        public const float NetHalfWidth = 6.40f;

        /// <summary>True when a bounce at <paramref name="p"/> is inside the opponent's singles court (lines count as in).</summary>
        public static bool InOpponentCourt(Vector3 p, float margin = 0f) =>
            p.z > 0f && p.z <= HalfLength + margin && Mathf.Abs(p.x) <= SinglesHalfWidth + margin;
    }
}
