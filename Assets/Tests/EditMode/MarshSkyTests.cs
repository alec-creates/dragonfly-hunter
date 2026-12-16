using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshSkyTests
    {
        [Test]
        public void ColorsAtFollowsDayToSunsetToNight()
        {
            var settings = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                Assert.That(settings.ColorsAt(0f).zenith, Is.EqualTo(settings.day.zenith));
                Assert.That(settings.ColorsAt(0.5f).horizon, Is.EqualTo(settings.sunset.horizon));
                Assert.That(settings.ColorsAt(1f).zenith, Is.EqualTo(settings.night.zenith));
                // Night is darker than day overhead.
                Assert.That(settings.ColorsAt(1f).zenith.grayscale, Is.LessThan(settings.ColorsAt(0f).zenith.grayscale));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AppliesToMarshAndArenaByDefault()
        {
            var settings = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                Assert.That(settings.AppliesTo("MarshRun"), Is.True);
                Assert.That(settings.AppliesTo("Arena"), Is.True);
                Assert.That(settings.AppliesTo("MainMenu"), Is.False);
                Assert.That(settings.WantsFarGround("Arena"), Is.True);
                Assert.That(settings.WantsFarGround("MarshRun"), Is.False, "The marsh has its own far ground.");
                settings.skyEnabled = false;
                Assert.That(settings.AppliesTo("MarshRun"), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void HorizonLayersStayWithinTheirHeightsAndWrapAround()
        {
            var settings = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                foreach (MarshSkySettings.HorizonLayer layer in settings.layers)
                {
                    Mesh mesh = HorizonMeshes.Build(layer);
                    try
                    {
                        Assert.That(mesh.vertexCount, Is.GreaterThan(100), layer.name);
                        Bounds bounds = mesh.bounds;
                        // A ring of radius 1 all the way round.
                        Assert.That(bounds.min.x, Is.LessThan(-0.99f), layer.name);
                        Assert.That(bounds.max.x, Is.GreaterThan(0.99f), layer.name);
                        Assert.That(bounds.min.z, Is.LessThan(-0.99f), layer.name);
                        Assert.That(bounds.max.z, Is.GreaterThan(0.99f), layer.name);
                        // Big lone trees may stand up to about three times the layer's top; nothing taller.
                        float limit = Mathf.Tan(layer.maxHeight * 3f * Mathf.Deg2Rad);
                        Assert.That(bounds.max.y, Is.LessThan(limit), layer.name);
                        Assert.That(bounds.max.y, Is.GreaterThan(Mathf.Tan(layer.minHeight * Mathf.Deg2Rad)), layer.name);
                    }
                    finally
                    {
                        Object.DestroyImmediate(mesh);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void HorizonMeshesAreTheSameForTheSameSeed()
        {
            var settings = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                MarshSkySettings.HorizonLayer layer = settings.layers[settings.layers.Length - 1];
                Mesh a = HorizonMeshes.Build(layer);
                Mesh b = HorizonMeshes.Build(layer);
                Assert.That(b.vertices, Is.EqualTo(a.vertices));
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
