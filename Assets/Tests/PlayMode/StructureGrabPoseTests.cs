using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Foldfield.Tests
{
    public sealed class StructureGrabPoseTests : IPrebuildSetup, IPostBuildCleanup
    {
        public void Setup()
        {
            PlayModeScene.DisableXrStartup();
        }

        public void Cleanup()
        {
            PlayModeScene.RestoreXrStartup();
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return PlayModeScene.Load();
        }

        [UnityTest]
        public IEnumerator TwoHandsZoomTheStructureWithTheirSeparation()
        {
            var grab = FindGrab();
            grab.enabled = false;

            var left = grab.GripsForTests[0];
            var right = grab.GripsForTests[1];
            PlaceHands(left, right, 0.3f);
            grab.ApplyTwoHandPoseForTests();

            PlaceHands(left, right, 0.6f);
            grab.ApplyTwoHandPoseForTests();
            yield return null;

            Assert.That(grab.transform.localScale.x, Is.EqualTo(2f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator TwoHandsRotateTheStructureWithTheLineBetweenThem()
        {
            var grab = FindGrab();
            grab.enabled = false;
            var startRotation = grab.transform.rotation;

            var left = grab.GripsForTests[0];
            var right = grab.GripsForTests[1];
            PlaceHands(left, right, 0.3f);
            grab.ApplyTwoHandPoseForTests();

            left.transform.SetPositionAndRotation(new Vector3(0f, 1.4f, 1.05f), Quaternion.identity);
            right.transform.SetPositionAndRotation(new Vector3(0f, 1.4f, 1.35f), Quaternion.identity);
            left.HoldForTests();
            right.HoldForTests();
            grab.ApplyTwoHandPoseForTests();
            yield return null;

            var expected = Quaternion.Euler(0f, -90f, 0f) * startRotation;
            Assert.That(Quaternion.Angle(grab.transform.rotation, expected), Is.LessThan(0.5f));
        }

        static StructureGrab FindGrab()
        {
            var grab = Object.FindAnyObjectByType<StructureGrab>();
            Assert.That(grab, Is.Not.Null);
            Assert.That(grab.GripsForTests, Is.Not.Null);
            Assert.That(grab.GripsForTests.Length, Is.EqualTo(2));
            return grab;
        }

        static void PlaceHands(ControllerGrip left, ControllerGrip right, float separation)
        {
            var center = new Vector3(0f, 1.4f, 1.2f);
            var half = separation * 0.5f;
            left.transform.SetPositionAndRotation(center + Vector3.left * half, Quaternion.identity);
            right.transform.SetPositionAndRotation(center + Vector3.right * half, Quaternion.identity);
            left.HoldForTests();
            right.HoldForTests();
        }
    }
}
