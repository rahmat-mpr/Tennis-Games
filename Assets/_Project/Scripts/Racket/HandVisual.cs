using UnityEngine;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>
    /// Poses the XR Hands sample hand mesh from the controller, no hand tracking needed: fingers follow the grip
    /// (index follows the trigger), close into a fist round the racket handle, or cup a held ball.
    /// The rig uses the OpenXR joint convention (Z along the bone, Y the back of the hand), so each finger joint
    /// bends toward the palm about its own local X axis.
    /// </summary>
    [DefaultExecutionOrder(100)] // after the grabber and the racket have settled who holds what
    public class HandVisual : MonoBehaviour
    {
        [SerializeField] private Grabber grabber;
        [SerializeField] private float poseSpeed = 12f; // full open-to-fist in ~0.08 s

        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        private static readonly string[] FingerJoints = { "Proximal", "Intermediate", "Distal" };
        private static readonly string[] ThumbJoints = { "Metacarpal", "Proximal", "Distal" };

        // Bend added to the model's relaxed pose, degrees per joint from knuckle to tip.
        private static readonly Vector3 FingerFist = new(55f, 70f, 35f);
        private static readonly Vector3 ThumbFist = new(10f, 30f, 35f);
        private static readonly Vector3 FingerCup = new(20f, 25f, 12f);
        private static readonly Vector3 ThumbCup = new(5f, 12f, 15f);

        private readonly Transform[,] _joints = new Transform[5, 3];
        private readonly Quaternion[,] _rest = new Quaternion[5, 3];
        private readonly float[] _curl = new float[5]; // 0 relaxed .. 1 fist
        private float _cup;                              // 0 .. 1 round a held ball

        private void Awake()
        {
            Transform[] bones = GetComponentsInChildren<Transform>(true);
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++)
                {
                    string suffix = Fingers[f] + (f == 0 ? ThumbJoints : FingerJoints)[j];
                    Transform bone = System.Array.Find(bones, b => b.name.EndsWith(suffix));
                    _joints[f, j] = bone;
                    _rest[f, j] = bone.localRotation;
                }
        }

        private void LateUpdate()
        {
            bool racket = grabber.HoldsRacket;
            bool ball = !racket && grabber.Held;
            float grip = XRInput.Axis(grabber.Node, CommonUsages.grip);
            float trigger = XRInput.Axis(grabber.Node, CommonUsages.trigger);
            float step = poseSpeed * Time.deltaTime;
            _cup = Mathf.MoveTowards(_cup, ball ? 1f : 0f, step);

            for (int f = 0; f < 5; f++)
            {
                float target = racket ? 1f : ball ? 0f
                    : f == 0 ? 0.6f * Mathf.Max(grip, trigger)
                    : f == 1 ? trigger : grip;
                _curl[f] = Mathf.MoveTowards(_curl[f], target, step);
                Vector3 fist = f == 0 ? ThumbFist : FingerFist;
                Vector3 cup = f == 0 ? ThumbCup : FingerCup;
                for (int j = 0; j < 3; j++)
                    _joints[f, j].localRotation = _rest[f, j] * Quaternion.Euler(fist[j] * _curl[f] + cup[j] * _cup, 0f, 0f);
            }
        }
    }
}
