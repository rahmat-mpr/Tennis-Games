using UnityEngine;

namespace TennisArcade
{
    public enum ShotKind
    {
        /// <summary>Player's return landed in the opponent court or hit a floating target.</summary>
        In,
        /// <summary>Player's return landed outside the opponent court (or on their own side after the net).</summary>
        Out,
        /// <summary>Player never hit the served ball.</summary>
        Missed
    }

    public readonly struct ShotOutcome
    {
        public readonly ShotKind Kind;
        public readonly int BasePoints;
        public readonly Target Target;
        public readonly Vector3 Position;

        public ShotOutcome(ShotKind kind, int basePoints, Target target, Vector3 position)
        {
            Kind = kind;
            BasePoints = basePoints;
            Target = target;
            Position = position;
        }
    }
}
