using UnityEngine;

namespace TennisArcade
{
    /// <summary>Drag-free projectile math shared by the ball machine, the aim assist and the tests.</summary>
    public static class Ballistics
    {
        /// <summary>Velocity that carries a ball from <paramref name="from"/> to <paramref name="to"/> in exactly <paramref name="time"/> seconds.</summary>
        public static Vector3 LaunchVelocity(Vector3 from, Vector3 to, float time, float gravity)
        {
            Vector3 d = to - from;
            return new Vector3(d.x / time, d.y / time + 0.5f * gravity * time, d.z / time);
        }

        public static Vector3 PositionAt(Vector3 p0, Vector3 v0, float t, float gravity) =>
            p0 + v0 * t + 0.5f * gravity * t * t * Vector3.down;

        /// <summary>Time until the ball falls to height <paramref name="y"/> (the later root), or -1 if it never does.</summary>
        public static float TimeToHeight(Vector3 p0, Vector3 v0, float y, float gravity)
        {
            float a = 0.5f * gravity, b = -v0.y, c = y - p0.y;
            float disc = b * b - 4f * a * c;
            if (disc < 0f) return -1f;
            float t = (-b + Mathf.Sqrt(disc)) / (2f * a);
            return t >= 0f ? t : -1f;
        }

        /// <summary>Simple bounce off flat ground: vertical speed flips and loses energy, horizontal speed loses some to friction.</summary>
        public static Vector3 Bounce(Vector3 v, float restitution, float friction) =>
            new Vector3(v.x * friction, -v.y * restitution, v.z * friction);

        public struct ServeParams
        {
            public Vector3 Launch;
            public Vector3 Strike;
            public float PreBounceTime;
            public float GroundY;
            public float Restitution;
            public float Friction;
            public float Gravity;
            public float NetClearance;
        }

        /// <summary>
        /// Finds a launch velocity so the ball bounces once on the player's side and then passes through the strike point.
        /// Scans bounce points along the line launch→strike and keeps the one whose post-bounce height is closest.
        /// </summary>
        public static bool SolveBounceServe(in ServeParams p, out Vector3 velocity, out Vector3 bouncePoint)
        {
            velocity = Vector3.zero;
            bouncePoint = Vector3.zero;
            Vector3 flat = p.Strike - p.Launch;
            flat.y = 0f;
            float bestError = float.MaxValue;

            // ponytail: 61-step linear scan, plenty for one solve per serve.
            for (float f = 0.35f; f <= 0.951f; f += 0.01f)
            {
                Vector3 bounce = p.Launch + flat * f;
                bounce.y = p.GroundY;
                Vector3 v1 = LaunchVelocity(p.Launch, bounce, p.PreBounceTime, p.Gravity);
                if (!ClearsNet(p.Launch, v1, p.PreBounceTime, p.Gravity, p.NetClearance)) continue;

                Vector3 arrive = v1 + p.Gravity * p.PreBounceTime * Vector3.down;
                Vector3 v2 = Bounce(arrive, p.Restitution, p.Friction);
                float horizontalSpeed = new Vector2(v2.x, v2.z).magnitude;
                if (horizontalSpeed < 0.1f) continue;

                float t2 = flat.magnitude * (1f - f) / horizontalSpeed;
                float height = p.GroundY + v2.y * t2 - 0.5f * p.Gravity * t2 * t2;
                float error = Mathf.Abs(height - p.Strike.y);
                if (error < bestError)
                {
                    bestError = error;
                    velocity = v1;
                    bouncePoint = bounce;
                }
            }
            // ponytail: a fast serve can't always rise to a high strike point; within 30 cm is still on the racket's arc.
            return bestError < 0.3f;
        }

        /// <summary>
        /// Like <see cref="SolveBounceServe"/>, but on a low, fast court (grass) a quick serve can't rise to the strike
        /// height, so it retries with a slightly slower serve before giving up.
        /// </summary>
        public static bool SolveBounceServeWithRetry(ServeParams p, out Vector3 velocity, out Vector3 bouncePoint, out float preBounceTime)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (SolveBounceServe(p, out velocity, out bouncePoint))
                {
                    preBounceTime = p.PreBounceTime;
                    return true;
                }
                p.PreBounceTime *= 1.15f;
            }
            velocity = Vector3.zero;
            bouncePoint = Vector3.zero;
            preBounceTime = p.PreBounceTime;
            return false;
        }

        /// <summary>True if the flight crosses z = 0 above <paramref name="clearance"/> (or never crosses within the given time).</summary>
        public static bool ClearsNet(Vector3 p0, Vector3 v0, float maxTime, float gravity, float clearance)
        {
            if (Mathf.Abs(v0.z) < 1e-4f || Mathf.Sign(p0.z) == Mathf.Sign(p0.z + v0.z * maxTime)) return true;
            float t = -p0.z / v0.z;
            return PositionAt(p0, v0, t, gravity).y >= clearance;
        }
    }
}
