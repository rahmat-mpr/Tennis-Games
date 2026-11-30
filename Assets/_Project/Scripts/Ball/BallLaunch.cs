using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// A ball the moment it is hit or thrown: where it starts, its velocity, and where it would first land. Aim-assist
    /// providers get this to pick a point to steer toward (the court uses the landing, menu targets the whole path).
    /// </summary>
    public readonly struct BallLaunch
    {
        public readonly Vector3 Start;
        public readonly Vector3 Velocity;
        public readonly Vector3 Landing;

        public BallLaunch(Vector3 start, Vector3 velocity, Vector3 landing)
        {
            Start = start;
            Velocity = velocity;
            Landing = landing;
        }
    }
}
