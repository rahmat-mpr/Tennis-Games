using NUnit.Framework;
using UnityEngine;

namespace TennisArcade.Tests
{
    public class GameMathTests
    {
        private const float G = 9.81f;
        private const float BallRadius = 0.045f;

        [Test]
        public void LaunchVelocity_ReachesTargetAtGivenTime()
        {
            var from = new Vector3(0f, 1f, 10f);
            var to = new Vector3(1f, 0.5f, -10f);
            Vector3 v = Ballistics.LaunchVelocity(from, to, 1.2f, G);
            Vector3 p = Ballistics.PositionAt(from, v, 1.2f, G);
            Assert.That(Vector3.Distance(p, to), Is.LessThan(1e-3f));
        }

        // Pre-bounce times cover the Easy, Normal and Hard ranges; strike points cover forehand and backhand.
        [TestCase(1.4f, 0.6f, 1.15f)]
        [TestCase(1.25f, 0.6f, 0.85f)]
        [TestCase(1.0f, -0.6f, 1.0f)]
        [TestCase(0.8f, 0.9f, 0.85f)]
        public void BounceServe_ClearsNetBouncesOnPlayerSideAndHitsStrikePoint(float preBounceTime, float strikeX, float strikeY)
        {
            var serve = new Ballistics.ServeParams
            {
                Launch = new Vector3(0.5f, 1.1f, 10.9f),
                Strike = new Vector3(strikeX, strikeY, -12.25f),
                PreBounceTime = preBounceTime,
                GroundY = BallRadius,
                Restitution = 0.75f,
                Friction = 0.85f,
                Gravity = G,
                NetClearance = Court.NetHeightCenter + 0.15f,
            };

            Assert.That(Ballistics.SolveBounceServe(serve, out Vector3 v, out Vector3 bounce), Is.True);
            Assert.That(bounce.z, Is.LessThan(0f).And.GreaterThan(-Court.HalfLength), "bounce on the player's half");
            Assert.That(Ballistics.ClearsNet(serve.Launch, v, preBounceTime, G, serve.NetClearance), Is.True);

            // Fly it like TennisBall does: analytic to the bounce, Ballistics.Bounce, analytic to the strike plane.
            Vector3 arrive = v + G * preBounceTime * Vector3.down;
            Vector3 v2 = Ballistics.Bounce(arrive, serve.Restitution, serve.Friction);
            float t2 = (serve.Strike.z - bounce.z) / v2.z;
            Vector3 atStrike = Ballistics.PositionAt(bounce, v2, t2, G);
            Assert.That(Vector3.Distance(atStrike, serve.Strike), Is.LessThan(0.3f));
        }

        // Hard, clay and grass bounce coefficients, against the fastest and slowest serves and a high strike point.
        [TestCase(0.75f, 0.85f, 0.8f)]
        [TestCase(0.75f, 0.85f, 1.4f)]
        [TestCase(0.82f, 0.72f, 0.8f)]
        [TestCase(0.82f, 0.72f, 1.4f)]
        [TestCase(0.70f, 0.92f, 0.8f)]
        [TestCase(0.70f, 0.92f, 1.4f)]
        public void BounceServeWithRetry_WorksOnEveryCourtSurface(float restitution, float friction, float preBounceTime)
        {
            var serve = new Ballistics.ServeParams
            {
                Launch = new Vector3(0.5f, 1.22f, 9.8f),
                Strike = new Vector3(0.9f, 1.15f, -12.25f),
                PreBounceTime = preBounceTime,
                GroundY = BallRadius,
                Restitution = restitution,
                Friction = friction,
                Gravity = G,
                NetClearance = Court.NetHeightCenter + 0.15f,
            };
            Assert.That(Ballistics.SolveBounceServeWithRetry(serve, out _, out Vector3 bounce, out float used), Is.True);
            Assert.That(bounce.z, Is.LessThan(0f));
            Assert.That(used, Is.GreaterThanOrEqualTo(preBounceTime));
        }

        [Test]
        public void Reflect_StillRacket_ReturnsBallWithRestitution()
        {
            Vector3 v = HitResponse.Reflect(new Vector3(0f, 0f, -20f), Vector3.zero, Vector3.forward, 0.8f, 1f);
            Assert.That(v.z, Is.EqualTo(16f).Within(1e-3f));
        }

        [Test]
        public void Reflect_SwingAddsPace()
        {
            Vector3 still = HitResponse.Reflect(new Vector3(0f, 0f, -20f), Vector3.zero, Vector3.forward, 0.8f, 1f);
            Vector3 swung = HitResponse.Reflect(new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, 10f), Vector3.forward, 0.8f, 1f);
            Assert.That(swung.z, Is.GreaterThan(still.z + 10f));
        }

        [Test]
        public void Assist_FullStrength_LandsOnAimPoint()
        {
            var start = new Vector3(0.6f, 1f, -12f);
            var aim = new Vector3(-2f, BallRadius, 7f);
            Vector3 v = HitResponse.Assist(start, new Vector3(3f, 4f, 18f), aim, 1f, G);
            Vector3 landing = HitResponse.PredictLanding(start, v, G, BallRadius);
            Assert.That(Vector3.Distance(landing, aim), Is.LessThan(0.05f));
        }

        [Test]
        public void Assist_ShortAimFromLowContact_StillClearsNet()
        {
            var start = new Vector3(0.7f, 0.8f, -12.25f);
            var aim = new Vector3(0.7f, BallRadius, 3f);
            Vector3 v = HitResponse.Assist(start, new Vector3(0f, -0.5f, 22f), aim, 1f, G);
            Assert.That(Ballistics.ClearsNet(start, v, 2f, G, Court.NetHeightCenter + HitResponse.NetMargin - 0.01f), Is.True);
            Assert.That(Vector3.Distance(HitResponse.PredictLanding(start, v, G, BallRadius), aim), Is.LessThan(0.05f));
        }

        [Test]
        public void ScoreKeeper_ComboRaisesMultiplierAndMissResetsIt()
        {
            var score = new ScoreKeeper();
            for (int i = 0; i < 3; i++) score.RegisterIn(10, false); // 10 + 10 + 20
            Assert.That(score.Score, Is.EqualTo(40));
            Assert.That(score.Multiplier, Is.EqualTo(2));
            score.RegisterMiss();
            Assert.That(score.Multiplier, Is.EqualTo(1));
            Assert.That(score.BestCombo, Is.EqualTo(3));
            Assert.That(score.Accuracy, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(score.RegisterIn(25, true), Is.EqualTo(50));
        }
    

        [Test]
        public void PoseVelocity_RepeatedPhysicsStep_NeitherZeroNorDoubled()
        {
            const float dt = 1f / 90f;
            var motion = new PoseVelocity();
            var pose = new Pose(Vector3.zero, Quaternion.identity);
            motion.Push(pose, 0f);
            pose.position += Vector3.forward * 0.1f;            // 9 m/s
            motion.Push(pose, dt);
            Assert.That(motion.PointVelocity(Vector3.zero).z, Is.EqualTo(9f).Within(1e-3f));

            motion.Push(pose, 2f * dt);                         // second step in the same frame: pose unchanged
            Assert.That(motion.PointVelocity(Vector3.zero).z, Is.EqualTo(9f).Within(1e-3f));

            pose.position += Vector3.forward * 0.2f;            // next frame covers two steps of motion
            motion.Push(pose, 3f * dt);
            Assert.That(motion.PointVelocity(Vector3.zero).z, Is.EqualTo(9f).Within(1e-3f));

            motion.Push(pose, 3f * dt + 0.2f);                  // held still
            Assert.That(motion.PointVelocity(Vector3.zero).magnitude, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void PoseVelocity_IncludesRotation()
        {
            var motion = new PoseVelocity();
            motion.Push(new Pose(Vector3.zero, Quaternion.identity), 0f);
            motion.Push(new Pose(Vector3.zero, Quaternion.Euler(0f, 1f, 0f)), 0.01f);
            // A point 0.5 m along +Z turning 100 deg/s about Y moves along +X at about 0.87 m/s.
            Vector3 v = motion.PointVelocity(new Vector3(0f, 0f, 0.5f));
            Assert.That(v.x, Is.EqualTo(0.5f * 100f * Mathf.Deg2Rad).Within(0.01f));
        }

        [Test]
        public void GameOptions_ListenersSeeTheNewValueAndLevelsClamp()
        {
            bool help = GameOptions.StepHelp;
            int music = GameOptions.MusicLevel;
            bool seenHelp = help;
            int seenMusic = -1;
            void OnChanged()
            {
                seenHelp = GameOptions.StepHelp;
                seenMusic = GameOptions.MusicLevel;
            }
            GameOptions.Changed += OnChanged;
            try
            {
                GameOptions.StepHelp = !help;
                Assert.That(seenHelp, Is.EqualTo(!help), "a listener must read the new value");
                GameOptions.MusicLevel = 0;
                Assert.That(seenMusic, Is.EqualTo(0));
                GameOptions.MusicLevel = 99;
                Assert.That(GameOptions.MusicLevel, Is.EqualTo(GameOptions.VolumeSteps));
            }
            finally
            {
                GameOptions.Changed -= OnChanged;
                GameOptions.StepHelp = help;
                GameOptions.MusicLevel = music;
            }
        }
    }
}
