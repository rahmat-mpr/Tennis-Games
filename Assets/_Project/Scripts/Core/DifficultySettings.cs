using UnityEngine;

namespace TennisArcade
{
    [CreateAssetMenu(menuName = "Tennis Arcade/Difficulty", fileName = "Difficulty")]
    public class DifficultySettings : ScriptableObject
    {
        public string displayName = "Normal";
        public Color color = Color.white;
        [Min(10f)] public float roundSeconds = 60f;

        [Header("Ball machine")]
        [Min(1f)] public float serveInterval = 2.4f;
        [Tooltip("Seconds from launch to the bounce on the player's side. Lower = faster ball.")]
        public Vector2 preBounceTime = new(0.95f, 1.1f);
        [Range(0f, 1f)] public float backhandChance = 0.25f;
        [Min(0f)] public float sideJitter = 0.2f;
        [Min(0f)] public float robotSlideRange = 2f;
        [Tooltip("Share of serves aimed wide of the player, at a fixed spot they have to snap-step to.")]
        [Range(0f, 1f)] public float wideChance = 0.4f;
        [Tooltip("How far to the side of the player a wide serve arrives, metres.")]
        public Vector2 wideDistance = new(1.4f, 2f);

        [Header("Player help")]
        [Range(0f, 1f)] public float aimAssist = 0.35f;

        [Header("Results")]
        [Tooltip("Score needed for 1, 2 and 3 stars.")]
        public int[] starScores = { 150, 350, 600 };

        [Header("Targets")]
        [Range(0, 3)] public int floatingTargets = 2;
        public bool movingTargets;
    }
}
