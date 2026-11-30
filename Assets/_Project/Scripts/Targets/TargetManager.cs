using System.Collections;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>Places, scores and respawns the targets on the opponent court.</summary>
    public class TargetManager : MonoBehaviour
    {
        [SerializeField] private ScoringRules scoring;
        [SerializeField] private Target[] floorTargets; // large, medium, small: ScoringRules.floorPoints follows this order
        [SerializeField] private Target[] floatingTargets;
        [SerializeField] private Target goldenTarget;

        [Header("Placement (opponent half)")]
        [SerializeField] private Vector2 zoneX = new(-3.3f, 3.3f);
        [SerializeField] private Vector2 zoneZ = new(3f, 10.6f);
        [SerializeField] private Vector2 floatHeight = new(1.3f, 2.4f);
        [SerializeField] private float respawnDelay = 0.6f;

        [Header("Aim assist")]
        [SerializeField] private float assistRadius = 2.5f;

        private DifficultySettings _difficulty;
        private bool _running;
        private float _nextGoldenAt;
        private float _goldenHideAt;

        /// <summary>Points for a ball that lands in but misses every target.</summary>
        public int CourtPoints => scoring.courtPoints;

        private void Awake() => ApplyScoring();

        /// <summary>Hands each target its points from the scoring asset (again every round, so edits apply).</summary>
        private void ApplyScoring()
        {
            for (int i = 0; i < floorTargets.Length && i < scoring.floorPoints.Length; i++) floorTargets[i].SetPoints(scoring.floorPoints[i]);
            foreach (Target t in floatingTargets) t.SetPoints(scoring.orbPoints);
            goldenTarget.SetPoints(scoring.goldenPoints);
        }

        public void Begin(DifficultySettings difficulty)
        {
            ApplyScoring();
            _difficulty = difficulty;
            _running = true;
            foreach (Target t in floorTargets) PlaceFloor(t);
            for (int i = 0; i < floatingTargets.Length; i++)
            {
                if (i < difficulty.floatingTargets) PlaceFloating(floatingTargets[i]);
                else floatingTargets[i].Hide();
            }
            goldenTarget.Hide();
            _nextGoldenAt = Time.time + scoring.goldenEvery * 0.6f;
        }

        public void End()
        {
            _running = false;
            StopAllCoroutines();
            foreach (Target t in floatingTargets) t.Hide();
            goldenTarget.Hide();
        }

        /// <summary>Smallest floor target that contains the landing point, or null.</summary>
        public Target FindLandingTarget(Vector3 p)
        {
            Target best = null;
            foreach (Target t in floorTargets)
                if (t.ContainsLanding(p) && (!best || t.Radius < best.Radius)) best = t;
            return best;
        }

        /// <summary>Aim assist: nearest floor target to the natural landing point, or a point pulled back inside the lines.</summary>
        public Vector3? GetAssistPoint(Vector3 landing)
        {
            Target nearest = null;
            float bestSqr = assistRadius * assistRadius;
            foreach (Target t in floorTargets)
            {
                if (!t.IsAlive) continue;
                Vector3 d = t.transform.position - landing;
                d.y = 0f;
                if (d.sqrMagnitude < bestSqr)
                {
                    bestSqr = d.sqrMagnitude;
                    nearest = t;
                }
            }
            if (nearest) return new Vector3(nearest.transform.position.x, landing.y, nearest.transform.position.z);

            // Racket only asks for forward shots, so a landing on our own side means "into the net": lift it into the court.
            const float inset = 0.6f;
            return new Vector3(
                Mathf.Clamp(landing.x, -Court.SinglesHalfWidth + inset, Court.SinglesHalfWidth - inset),
                landing.y,
                Mathf.Clamp(landing.z, 3f, Court.HalfLength - 2f));
        }

        public void OnTargetHit(Target target)
        {
            target.Hide();
            if (!target.IsGolden) StartCoroutine(Respawn(target));
        }

        private IEnumerator Respawn(Target target)
        {
            yield return new WaitForSeconds(respawnDelay);
            if (!_running) yield break;
            if (target.IsFloating) PlaceFloating(target);
            else PlaceFloor(target);
        }

        private void Update()
        {
            if (!_running) return;
            if (!goldenTarget.IsAlive && Time.time >= _nextGoldenAt)
            {
                PlaceFloating(goldenTarget);
                _goldenHideAt = Time.time + scoring.goldenLifetime;
                _nextGoldenAt = Time.time + scoring.goldenEvery;
            }
            else if (goldenTarget.IsAlive && Time.time >= _goldenHideAt)
            {
                goldenTarget.Hide();
            }
        }

        private void PlaceFloor(Target target)
        {
            Vector3 best = RandomPoint(0.002f);
            // ponytail: rejection sampling, 20 tries is enough for 3 discs on a 6.6 x 7.6 m zone.
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector3 candidate = RandomPoint(0.002f);
                if (!Overlaps(target, candidate)) { best = candidate; break; }
            }
            target.Place(best, false);
        }

        private void PlaceFloating(Target target)
        {
            Vector3 p = RandomPoint(Random.Range(floatHeight.x, floatHeight.y));
            p.z = Mathf.Clamp(p.z, 4f, 9f);
            bool moving = _difficulty && _difficulty.movingTargets;
            if (moving) p.x = Mathf.Clamp(p.x, -1.5f, 1.5f);
            target.Place(p, moving);
        }

        private bool Overlaps(Target target, Vector3 candidate)
        {
            foreach (Target other in floorTargets)
            {
                if (other == target || !other.IsAlive) continue;
                Vector3 d = other.transform.position - candidate;
                d.y = 0f;
                if (d.magnitude < other.Radius + target.Radius + 0.3f) return true;
            }
            return false;
        }

        private Vector3 RandomPoint(float y) =>
            new(Random.Range(zoneX.x, zoneX.y), y, Random.Range(zoneZ.x, zoneZ.y));
    }
}
