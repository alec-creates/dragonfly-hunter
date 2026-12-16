using System.Reflection;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiProfileResolveTests
    {
        [Test]
        public void NoProfileUsesTheCodeDefaultsForTheKind()
        {
            foreach (NpcBugKind kind in new[] { NpcBugKind.Fly, NpcBugKind.Moth, NpcBugKind.Dragonfly, NpcBugKind.PrayingMantis })
            {
                NpcAiTuning tuning = NpcAiProfile.Resolve(null, kind, out string problem);
                NpcAiTuning expected = NpcAiTuning.CreateDefault(kind);
                Assert.IsNull(problem);
                Assert.AreEqual(kind, tuning.Kind);
                Assert.AreEqual(expected.TerritoryRadius, tuning.TerritoryRadius);
                Assert.AreEqual(expected.IsAmbusher, tuning.IsAmbusher);
            }
        }

        [Test]
        public void AMatchingProfileIsUsed()
        {
            NpcAiProfile profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            try
            {
                SetField(profile, "territoryRadius", 9f);
                NpcAiTuning tuning = NpcAiProfile.Resolve(profile, NpcBugKind.Dragonfly, out string problem);
                Assert.IsNull(problem);
                Assert.AreEqual(9f, tuning.TerritoryRadius);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void AProfileForAnotherKindFallsBackAndSaysWhy()
        {
            NpcAiProfile profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            try
            {
                NpcAiTuning tuning = NpcAiProfile.Resolve(profile, NpcBugKind.Moth, out string problem);
                Assert.AreEqual(NpcBugKind.Moth, tuning.Kind);
                Assert.IsNotNull(problem);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void AnInvalidProfileFallsBackAndSaysWhy()
        {
            NpcAiProfile profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            try
            {
                // Leash inside the territory: ToTuning throws, which OnValidate normally prevents.
                SetField(profile, "leashRadius", 1f);
                NpcAiTuning tuning = NpcAiProfile.Resolve(profile, NpcBugKind.Dragonfly, out string problem);
                Assert.AreEqual(NpcAiTuning.CreateDefault(NpcBugKind.Dragonfly).LeashRadius, tuning.LeashRadius);
                Assert.IsNotNull(problem);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        private static void SetField(NpcAiProfile profile, string name, object value)
        {
            FieldInfo field = typeof(NpcAiProfile).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, name);
            field.SetValue(profile, value);
        }
    }
}
