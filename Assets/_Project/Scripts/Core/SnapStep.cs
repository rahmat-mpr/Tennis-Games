using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>
    /// Snap step: flick either thumbstick left or right to hop one step along the baseline behind a short fade.
    /// No smooth motion, so nothing for the inner ear to disagree with. Only during a round; once it ends the rig
    /// hops back to the stand, so the pedestal and the results are in front again.
    /// </summary>
    public class SnapStep : MonoBehaviour
    {
        [SerializeField] private Transform rig;
        [SerializeField] private Renderer fade; // black shell round the head
        [SerializeField] private GameManager game;
        [SerializeField] private Racket racket;
        [SerializeField] private Grabber[] hands;
        [SerializeField] private float step = 1f;
        [SerializeField] private float limit = 3f;       // furthest from the stand, each way
        [SerializeField] private float fadeTime = 0.08f; // each way: fade out, hop, fade in

        private const float Rearm = 0.3f; // stick hysteresis: one hop per flick (the press threshold is GameOptions.StickPress)

        private Material _fadeMat;
        private float _offset;
        private bool _armed = true;
        private bool _busy;

        private bool InRound => game.Current is GameManager.State.Countdown or GameManager.State.Playing;

        /// <summary>Mid-hop: a step asked for now is ignored.</summary>
        public bool Busy => _busy;

        private void Awake()
        {
            _fadeMat = fade.material;
            _fadeMat.renderQueue = (int)RenderQueue.Overlay; // over the hands and particles, whatever the asset was saved with
            fade.enabled = false;
        }

        private void Update()
        {
            if (_busy) return;
            if (!InRound)
            {
                if (Mathf.Abs(_offset) > 0.001f) StartCoroutine(Hop(-_offset)); // back to the stand
                return;
            }
            float x = StickX();
            if (Mathf.Abs(x) < Rearm) _armed = true;
            else if (_armed && Mathf.Abs(x) > GameOptions.StickPress)
            {
                _armed = false;
                Step(x > 0f ? 1 : -1);
            }
        }

        /// <summary>One step right (+1) or left (-1); nothing at the limit or mid-hop.</summary>
        public void Step(int direction)
        {
            if (_busy) return;
            float dx = Mathf.Clamp(_offset + direction * step, -limit, limit) - _offset;
            if (Mathf.Abs(dx) > 0.001f) StartCoroutine(Hop(dx));
        }

        private static float StickX()
        {
            float l = XRInput.Stick(XRNode.LeftHand).x, r = XRInput.Stick(XRNode.RightHand).x;
            return Mathf.Abs(l) > Mathf.Abs(r) ? l : r;
        }

        private IEnumerator Hop(float dx)
        {
            _busy = true;
            yield return Fade(0f, 1f);
            rig.position += new Vector3(dx, 0f, 0f);
            _offset += dx;
            // The racket and palms would read the hop as a 60 m/s swing: start their motion history afresh.
            racket.ResetMotion();
            foreach (Grabber hand in hands) hand.ResetMotion();
            yield return Fade(1f, 0f);
            _busy = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            fade.enabled = true;
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, t / fadeTime));
                yield return null;
            }
            SetAlpha(to);
            fade.enabled = to > 0f;
        }

        private void SetAlpha(float a) => _fadeMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, a));
    }
}
