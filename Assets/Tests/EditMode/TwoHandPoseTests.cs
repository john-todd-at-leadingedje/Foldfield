using NUnit.Framework;
using UnityEngine;

namespace Foldfield.Tests
{
    public sealed class TwoHandPoseTests
    {
        [Test]
        public void ZoomDoublesScaleWhenHandsMoveTwiceAsFarApart()
        {
            var scale = TwoHandPose.Scale(1f, 0.3f, 0.6f, 0.2f, 8f);
            Assert.That(scale, Is.EqualTo(2f).Within(0.0001f));
        }

        [Test]
        public void ZoomStaysInsideTheScaleLimits()
        {
            Assert.That(TwoHandPose.Scale(1f, 0.2f, 4f, 0.2f, 8f), Is.EqualTo(8f));
            Assert.That(TwoHandPose.Scale(1f, 0.4f, 0.02f, 0.2f, 8f), Is.EqualTo(0.2f));
        }

        [Test]
        public void RotateFollowsTheLineBetweenTheHands()
        {
            Assert.That(TwoHandPose.TryFrame(Vector3.up, Vector3.up, Vector3.right, out var start), Is.True);
            Assert.That(TwoHandPose.TryFrame(Vector3.up, Vector3.up, Vector3.forward, out var turned), Is.True);

            var rotation = TwoHandPose.Rotate(start, turned, Quaternion.identity);
            var expected = Quaternion.Euler(0f, -90f, 0f);
            Assert.That(Quaternion.Angle(rotation, expected), Is.LessThan(0.1f));
        }

        [Test]
        public void RotateWaitsUntilTheHandsAreFarEnoughApart()
        {
            Assert.That(TwoHandPose.TryFrame(Vector3.up, Vector3.up, new Vector3(0.01f, 0f, 0f), out _), Is.False);
        }
    }
}
