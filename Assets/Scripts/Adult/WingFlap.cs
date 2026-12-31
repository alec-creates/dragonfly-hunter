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
        private bool driven;
        private float unfurlAge = -1f;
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
        /// Takes over from the built-in beat for good. Call once a frame, after the body is posed.
        /// </summary>
        public void Drive(in WingPose pose, Quaternion bodyRotation, float deltaTime)
        {
            driven = true;
            Step(pose, bodyRotation, deltaTime);
        }

        /// <summary>The wings come out crumpled against the body and stretch to full size over <paramref name="seconds"/>.</summary>
        public void Unfurl(float seconds)
        {
            unfurlSeconds = Mathf.Max(0.01f, seconds);
            unfurlAge = 0f;
        }

        private void OnDisable()
        {
            if (unfurlAge < 0f) return;
            unfurlAge = -1f;
            Stretch(1f);
        }

        private void Update()
        {
            if (!driven) Step(WingPose.Flying, Quaternion.identity, Time.deltaTime);
        }

        private void Step(in WingPose pose, Quaternion bodyRotation, float deltaTime)
        {
            float furled = 0f;
            if (unfurlAge >= 0f)
            {
                unfurlAge += deltaTime;
                float open = Mathf.SmoothStep(0f, 1f, unfurlAge / unfurlSeconds);
                furled = 1f - open;
                Stretch(Mathf.Lerp(FurledLength, 1f, open));
                if (unfurlAge >= unfurlSeconds) unfurlAge = -1f;
            }

            beat = Mathf.Repeat(beat + deltaTime * flapsPerSecond * pose.FrequencyScale, 1f);
            float radians = beat * Mathf.PI * 2f;
            float stroke = amplitudeDegrees * pose.AmplitudeScale * (1f - furled);
            float sweep = Mathf.Lerp(pose.Sweep, FurledSweep, furled);
            Apply(foreWings, bodyRotation, pose.Raise + Mathf.Sin(radians) * stroke, sweep);
            Apply(hindWings, bodyRotation, pose.Raise + Mathf.Sin(radians + Mathf.PI * 0.5f) * stroke, sweep);
        }

        private static void Apply(Transform[] wings, Quaternion bodyRotation, float raise, float sweep)
        {
            if (wings == null) return;
            for (int i = 0; i < wings.Length; i++)
            {
                Transform wing = wings[i];
                if (wing == null) continue;
                // Left wings have negative local X; mirror so both sides flap up and sweep back together.
                float side = wing.localPosition.x >= 0f ? 1f : -1f;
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
        }
    }
}
