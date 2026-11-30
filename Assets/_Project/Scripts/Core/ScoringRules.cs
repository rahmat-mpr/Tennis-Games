using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Every scoring number in one asset: points per target, the combo multiplier and the golden orb. Read while the game
    /// runs, so edits apply from the next round, also when made in Play mode (and they stay after Play mode ends).
    /// </summary>
    [CreateAssetMenu(menuName = "Tennis Arcade/Scoring Rules", fileName = "Scoring Rules")]
    public class ScoringRules : ScriptableObject
    {
        [Header("Points")]
        [Tooltip("A return that lands in the opponent court but misses every target.")]
        [Min(0)] public int courtPoints = 5;
        [Tooltip("Floor discs, in the order TargetManager lists them: large, medium, small.")]
        public int[] floorPoints = { 10, 25, 50 };
        [Tooltip("Purple floating orbs.")]
        [Min(0)] public int orbPoints = 30;
        [Tooltip("The golden orb (its points also get the golden multiplier).")]
        [Min(0)] public int goldenPoints = 50;

        [Header("Combo")]
        [Tooltip("In-court shots in a row for each step up of the multiplier (x1 → x2 → ...).")]
        [Min(1)] public int shotsPerMultiplierStep = 3;
        [Min(1)] public int maxMultiplier = 4;

        [Header("Golden orb")]
        [Tooltip("Score multiplier while golden is active, on top of the combo multiplier.")]
        [Min(1)] public int goldenMultiplier = 2;
        [Tooltip("Seconds the golden multiplier lasts after hitting the golden orb.")]
        [Min(0f)] public float goldenDuration = 8f;
        [Tooltip("Seconds between golden orb appearances (the first comes after 60 % of this).")]
        [Min(1f)] public float goldenEvery = 14f;
        [Tooltip("Seconds the golden orb stays before it disappears unhit.")]
        [Min(1f)] public float goldenLifetime = 6f;

        /// <summary>Points of the most valuable floor disc: hits worth this much or more get the big cheer.</summary>
        public int TopFloorPoints => floorPoints.Length == 0 ? 0 : Mathf.Max(floorPoints);
    }
}
