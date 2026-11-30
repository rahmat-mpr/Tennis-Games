using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Tells the player which way to step for an announced wide serve, in their eye-line: glowing chevrons on the
    /// floor 3 m ahead (nearer would sit at the bottom edge of a headset's view), sliding toward the ball's lane, one chevron per snap step still needed (they drop away as
    /// the player steps). The first few wide serves of a session also show how to step.
    /// </summary>
    public class StepCue : MonoBehaviour
    {
        [SerializeField] private BallMachine machine;
        [SerializeField] private Transform playerHead;
        [SerializeField] private Transform[] chevrons; // each points along its local +X
        [SerializeField] private TMP_Text hint;
        [SerializeField] private float reach = 0.9f;    // closer than this, the ball is hittable without a step
        [SerializeField] private float step = 1f;       // one snap step (SnapStep)
        [SerializeField] private float ahead = 3f;      // metres in front of the head
        [SerializeField] private float spacing = 0.45f;
        [SerializeField] private int hintedServes = 3;

        private bool _wasWide;
        private int _wideCount;

        private void Awake() => Show(0, 0f);

        private void LateUpdate()
        {
            Vector3? wide = GameOptions.StepHelp ? machine.WideStrike : null; // the player can switch the help off in Settings
            if (wide.HasValue && !_wasWide) _wideCount++;
            _wasWide = wide.HasValue;
            if (!wide.HasValue)
            {
                Show(0, 0f);
                return;
            }

            Vector3 head = playerHead.position;
            float dx = wide.Value.x - head.x;
            int steps = Mathf.Clamp(Mathf.CeilToInt((Mathf.Abs(dx) - reach) / step), 0, chevrons.Length);
            Show(steps, Mathf.Sign(dx));
            if (steps == 0) return;

            float side = Mathf.Sign(dx);
            float slide = 0.18f * Mathf.Repeat(Time.time * 2.5f, 1f); // a steady drift toward the lane
            for (int i = 0; i < steps; i++)
                chevrons[i].SetPositionAndRotation(
                    new Vector3(head.x + side * (0.3f + i * spacing + slide), 0.012f, head.z + ahead),
                    Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f));
            if (hint.gameObject.activeSelf)
                hint.transform.position = new Vector3(head.x, 0.75f, head.z + ahead);
        }

        private void Show(int steps, float side)
        {
            for (int i = 0; i < chevrons.Length; i++) chevrons[i].gameObject.SetActive(i < steps);
            bool teach = steps > 0 && _wideCount <= hintedServes;
            if (teach) hint.text = side > 0f ? "FLICK THE STICK RIGHT TO STEP >>" : "<< FLICK THE STICK LEFT TO STEP";
            hint.gameObject.SetActive(teach);
        }
    }
}
