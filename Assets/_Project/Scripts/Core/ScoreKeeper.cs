using UnityEngine;

namespace TennisArcade
{
    /// <summary>Plain score and combo bookkeeping for one round. The rules come from <see cref="ScoringRules"/>.</summary>
    public class ScoreKeeper
    {
        public int ShotsPerMultiplierStep { get; }
        public int MaxMultiplier { get; }
        public int GoldenMultiplier { get; }

        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Shots { get; private set; }
        public int ShotsIn { get; private set; }

        public int Multiplier => Mathf.Min(1 + Combo / ShotsPerMultiplierStep, MaxMultiplier);
        public float Accuracy => Shots == 0 ? 0f : (float)ShotsIn / Shots;

        public ScoreKeeper(int shotsPerMultiplierStep = 3, int maxMultiplier = 4, int goldenMultiplier = 2)
        {
            ShotsPerMultiplierStep = Mathf.Max(1, shotsPerMultiplierStep);
            MaxMultiplier = Mathf.Max(1, maxMultiplier);
            GoldenMultiplier = Mathf.Max(1, goldenMultiplier);
        }

        public ScoreKeeper(ScoringRules rules) : this(rules.shotsPerMultiplierStep, rules.maxMultiplier, rules.goldenMultiplier) { }

        /// <summary>Counts a good shot and returns the points it earned after combo and golden multipliers.</summary>
        public int RegisterIn(int basePoints, bool golden)
        {
            Shots++;
            ShotsIn++;
            Combo++;
            if (Combo > BestCombo) BestCombo = Combo;
            int points = basePoints * Multiplier * (golden ? GoldenMultiplier : 1);
            Score += points;
            return points;
        }

        public void RegisterMiss()
        {
            Shots++;
            Combo = 0;
        }
    }
}
