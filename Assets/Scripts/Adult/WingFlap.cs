using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The wing pivots of a flyer. On its own it rocks them at the tuned beat, fore and hind wings out of phase, which is how
    /// real dragonflies fly. An animator can take it over (<see cref="Drive"/>) to change the beat with the flight and to
    /// hold the wings swept, raised or folded. It also unfurls them after a molt (<see cref="Unfurl"/>).
    /// </summary>
    [DefaultExecutionOrder(60)] // after every animator, so the wings sit on the body as it is posed this frame
    public class WingFlap : MonoBehaviour
    {
        [SerializeField] private Transform[] foreWings;
        [SerializeField] private Transform[] hindWings;
        [SerializeField] private float flapsPerSecond = 18f;
        [SerializeField] private float amplitudeDegrees = 30f;

        private const string PivotPrefix = "WingPivot";
        private const float FurledLength = 0.12f;
        private const float FurledSweep = 70f;

        private float beat;
        private WingPose pose = WingPose.Flying;
        private Quaternion bodyRotation = Quaternion.identity;
        private float[] foreSides;
        private float[] hindSides;
        private bool unfurling;
        private float unfurlStarted;
        private float unfurlSeconds;

        /// <summary>Where the fore wings are in their beat: 1 at the top, -1 at the bottom.</summary>
        public float Stroke => Mathf.Sin(beat * Mathf.PI * 2f);

        /// <summary>The wings of <paramref name="model"/>, adding still ones for a model whose prefab never flapped.</summary>
        public static WingFlap Ensure(Transform model)
        {
            if (model == null) return null;
            if (model.TryGetComponent(out WingFlap found)) return found;
            WingFlap made = model.gameObject.AddComponent<WingFlap>();
            made.amplitudeDegrees = 0f;
            made.FindPivots();
            return made;
        }

        /// <summary>
        /// Holds the wings like this from now on, on a body turned by <paramref name="body"/>. The beat itself runs every
        /// frame whatever happens here: an animator may skip frames for a far bug, and a beat that does would seem to stop.
        /// </summary>
        public void Drive(in WingPose wanted, Quaternion body)
        {
            pose = wanted;
            bodyRotation = body;
        }

        /// <summary>The wings come out crumpled against the body and stretch to full size over <paramref name="seconds"/>. None opens them at once.</summary>
        public void Unfurl(float seconds)
        {
            if (seconds <= 0f)
            {
                unfurling = false;
                Stretch(1f);
                return;
            }
            unfurlSeconds = Mathf.Max(0.01f, seconds);
            unfurlStarted = Time.time;
            unfurling = true;
        }

        private void Awake() => FindSides();

        private void OnDisable()
        {
            if (!unfurling) return;
            unfurling = false;
            Stretch(1f);
        }

        private void LateUpdate()
        {
            float furled = 0f;
            if (unfurling)
            {
                // By the clock, not by steps: an animator skips a far bug, which must not come near still crumpled.
                float age = Time.time - unfurlStarted;
                float open = Mathf.SmoothStep(0f, 1f, age / unfurlSeconds);
                furled = 1f - open;
                Stretch(Mathf.Lerp(FurledLength, 1f, open));
                unfurling = age < unfurlSeconds;
            }

            beat = Mathf.Repeat(beat + Time.deltaTime * flapsPerSecond * pose.FrequencyScale, 1f);
            float radians = beat * Mathf.PI * 2f;
            float stroke = amplitudeDegrees * pose.AmplitudeScale * (1f - furled);
            float sweep = Mathf.Lerp(pose.Sweep, FurledSweep, furled);
            Apply(foreWings, foreSides, bodyRotation, pose.Raise + Mathf.Sin(radians) * stroke, sweep);
            Apply(hindWings, hindSides, bodyRotation, pose.Raise + Mathf.Sin(radians + Mathf.PI * 0.5f) * stroke, sweep);
        }

        private static void Apply(Transform[] wings, float[] sides, Quaternion bodyRotation, float raise, float sweep)
        {
            if (wings == null) return;
            for (int i = 0; i < wings.Length; i++)
            {
                Transform wing = wings[i];
                if (wing == null) continue;
                // Mirrored, so both sides flap up and sweep back together.
                float side = sides[i];
                wing.localRotation = bodyRotation * Quaternion.Euler(0f, 0f, side * raise) * Quaternion.Euler(0f, side * sweep, 0f);
            }
        }

        private void Stretch(float length)
        {
            Stretch(foreWings, length);
            Stretch(hindWings, length);
        }

        private static void Stretch(Transform[] wings, float length)
        {
            if (wings == null) return;
            for (int i = 0; i < wings.Length; i++)
                if (wings[i] != null) wings[i].localScale = new Vector3(length, 1f, Mathf.Lerp(0.5f, 1f, length));
        }

        private void FindPivots()
        {
            var fore = new List<Transform>();
            var hind = new List<Transform>();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (!child.name.StartsWith(PivotPrefix, System.StringComparison.Ordinal)) continue;
                (child.localPosition.z >= 0f ? fore : hind).Add(child);
            }
            foreWings = fore.ToArray();
            hindWings = hind.ToArray();
            FindSides();
        }

        // Read once at rest: a banked body carries a pivot across its own middle, and the wing would flip over.
        private void FindSides()
        {
            foreSides = SidesOf(foreWings);
            hindSides = SidesOf(hindWings);
        }

        private static float[] SidesOf(Transform[] wings)
        {
            if (wings == null) return null;
            var sides = new float[wings.Length];
            for (int i = 0; i < wings.Length; i++) sides[i] = wings[i] != null && wings[i].localPosition.x < 0f ? -1f : 1f;
            return sides;
        }
    }
}
