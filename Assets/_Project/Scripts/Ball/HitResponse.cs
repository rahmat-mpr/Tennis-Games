using UnityEngine;

namespace TennisArcade
{
    /// <summary>Pure racket-vs-ball response math, kept free of MonoBehaviour so it can be unit tested.</summary>
    public static class HitResponse
    {
        public const float NetMargin = 0.2f;

        /// <summary>
        /// Impulse response in the racket's frame: the normal part of the relative velocity reflects with
        /// <paramref name="restitution"/>, the tangential part keeps <paramref name="tangentKeep"/>, then the racket velocity is added back.
        /// </summary>
        public static Vector3 Reflect(Vector3 ballVelocity, Vector3 racketVelocity, Vector3 normal, float restitution, float tangentKeep)
        {
            Vector3 rel = ballVelocity - racketVelocity;
            Vector3 normalPart = Vector3.Dot(rel, normal) * normal;
            Vector3 tangentPart = rel - normalPart;
            return -restitution * normalPart + tangentKeep * tangentPart + racketVelocity;
        }

        /// <summary>Where a ball launched from <paramref name="start"/> first reaches <paramref name="groundY"/>.</summary>
        public static Vector3 PredictLanding(Vector3 start, Vector3 velocity, float gravity, float groundY)
        {
            float t = Ballistics.TimeToHeight(start, velocity, groundY, gravity);
            return t < 0f ? start : Ballistics.PositionAt(start, velocity, t, gravity);
        }

        /// <summary>
        /// Blends the shot toward a trajectory that lands on <paramref name="aimPoint"/>, keeping roughly the same pace.
        /// strength 0 = pure physics, 1 = always lands on the aim point.
        /// </summary>
        public static Vector3 Assist(Vector3 start, Vector3 velocity, Vector3 aimPoint, float strength, float gravity)
        {
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            if (horizontalSpeed < 1f || strength <= 0f) return velocity;
            Vector3 flat = aimPoint - start;
            flat.y = 0f;
            float time = Mathf.Clamp(flat.magnitude / horizontalSpeed, 0.45f, 2.0f);
            Vector3 ideal = Ballistics.LaunchVelocity(start, aimPoint, time, gravity);
            // Same pace when possible, but loop it higher until the assisted line clears the net.
            while (time < 2.0f && !Ballistics.ClearsNet(start, ideal, time, gravity, Court.NetHeightCenter + NetMargin))
            {
                time += 0.05f;
                ideal = Ballistics.LaunchVelocity(start, aimPoint, time, gravity);
            }
            return Vector3.Lerp(velocity, ideal, Mathf.Clamp01(strength));
        }

        /// <summary>Lifts weak forward shots to a minimum pace so gentle blocks still reach the other side.</summary>
        public static Vector3 EnsureMinSpeed(Vector3 velocity, float minSpeed)
        {
            float speed = velocity.magnitude;
            return speed > 1e-3f && speed < minSpeed ? velocity * (minSpeed / speed) : velocity;
        }
    }
}
