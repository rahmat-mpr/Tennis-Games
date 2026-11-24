using UnityEngine;

namespace TennisArcade
{
    /// <summary>Plain score and combo bookkeeping for one round.</summary>
    public class ScoreKeeper
    {
        public const int MaxMultiplier = 4;
        public const int ShotsPerMultiplierStep = 3;

        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Shots { get; private set; }
        public int ShotsIn { get; private set; }

        public int Multiplier => Mathf.Min(1 + Combo / ShotsPerMultiplierStep, MaxMultiplier);
        public float Accuracy => Shots == 0 ? 0f : (float)ShotsIn / Shots;

        public void Reset()
        {
            Score = Combo = BestCombo = Shots = ShotsIn = 0;
        }

        /// <summary>Counts a good shot and returns the points it earned after combo and golden multipliers.</summary>
        public int RegisterIn(int basePoints, bool golden)
        {
            Shots++;
            ShotsIn++;
            Combo++;
            if (Combo > BestCombo) BestCombo = Combo;
            int points = basePoints * Multiplier * (golden ? 2 : 1);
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
