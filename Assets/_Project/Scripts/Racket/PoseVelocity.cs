using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Velocity of points on a tracked body, from its last two distinct poses and the time between them.
    /// Tracking updates once per rendered frame, but physics can step 0..n times per frame. A step that sees an
    /// unchanged pose keeps the last estimate instead of reading zero, and the next step is not doubled.
    /// </summary>
    public class PoseVelocity
    {
        /// <summary>A pose unchanged for this long counts as standing still.</summary>
        public float StaleAfter = 0.1f;

        private Pose _from;
        private Pose _to;
        private float _toTime;
        private float _dt = 1f / 90f;
        private bool _has;

        public void Reset() => _has = false;

        public void Push(Pose pose, float time)
        {
            if (!_has)
            {
                _from = _to = pose;
                _toTime = time;
                _has = true;
                return;
            }

            // ponytail: the time is when physics first saw the pose, not when tracking sampled it, so after a dropped
            // frame one estimate can be off by a frame. Read the device's own velocity if that ever matters.
            if (pose.position != _to.position || pose.rotation != _to.rotation)
            {
                _from = _to;
                _to = pose;
                _dt = Mathf.Max(time - _toTime, 1e-4f);
                _toTime = time;
            }
            else if (time - _toTime > StaleAfter)
            {
                _from = _to;
            }
        }

        /// <summary>World velocity of a point given in the body's local frame (includes rotation).</summary>
        public Vector3 PointVelocity(Vector3 local) =>
            (_to.position + _to.rotation * local - (_from.position + _from.rotation * local)) / _dt;
    }
}
