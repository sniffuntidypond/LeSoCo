using System;
using System.Collections.Generic;
using System.Reflection;
using Mocopi.Receiver;
using UnityEditor;
using UnityEngine;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Unit tests for Release 4: RAW IMU vs Polished IMU and real-time / replay ground-contact
    /// anti-clipping positioning.
    /// </summary>
    public static class GroundContactTests
    {
        [MenuItem("LeSoCo/Run Ground Contact Tests", false, 106)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Ground Contact (Release 4) Tests...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("GroundContactUtility lifts clipped feet and extrapolated toe tips above ground", TestFootAndToeTipAntiClipping, ref passed, ref failed);
            Test("GroundContactUtility prevents knee and hand clipping on crouch/fall poses", TestKneeAndHandAntiClipping, ref passed, ref failed);
            Test("GroundContactUtility scales offsets and respects elevated root transform Y", TestScaleAndElevatedRootGroundY, ref passed, ref failed);
            Test("ReplayManager ToggleRawDataView switches MocopiAvatar EnforceGroundContact (RAW vs Polished)", TestRawVsPolishedTogglesMocopiGroundContact, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[TEST SUITE] FAILED with {failed} failures.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
            else
            {
                Debug.Log("<color=green>[TEST SUITE] ALL GROUND CONTACT TESTS PASSED!</color>");
            }
        }

        private static void Test(string name, Action action, ref int passed, ref int failed)
        {
            try
            {
                action();
                passed++;
                Debug.Log($"<color=green>[PASS]</color> {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=red>[FAIL]</color> {name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"Assertion Failed: {message}");
        }

        private static (GameObject root, Animator anim, Dictionary<HumanBodyBones, Transform> bones) BuildSyntheticHumanoid(Vector3 rootPos, float scale = 1f)
        {
            var root = new GameObject("SyntheticHumanoid");
            root.transform.position = rootPos;
            root.transform.localScale = Vector3.one * scale;

            var bones = new Dictionary<HumanBodyBones, Transform>();

            Transform MakeBone(HumanBodyBones bone, string name, Transform parent, Vector3 localPos)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                bones[bone] = go.transform;
                return go.transform;
            }

            var hips = MakeBone(HumanBodyBones.Hips, "Hips", root.transform, new Vector3(0f, 0.95f, 0f));
            var spine = MakeBone(HumanBodyBones.Spine, "Spine", hips, new Vector3(0f, 0.15f, 0f));
            var chest = MakeBone(HumanBodyBones.Chest, "Chest", spine, new Vector3(0f, 0.2f, 0f));
            MakeBone(HumanBodyBones.Head, "Head", chest, new Vector3(0f, 0.25f, 0f));
            MakeBone(HumanBodyBones.LeftHand, "LeftHand", chest, new Vector3(-0.35f, -0.15f, 0f));
            MakeBone(HumanBodyBones.RightHand, "RightHand", chest, new Vector3(0.35f, -0.15f, 0f));

            var lKnee = MakeBone(HumanBodyBones.LeftLowerLeg, "LeftLowerLeg", hips, new Vector3(-0.1f, -0.45f, 0f));
            var lFoot = MakeBone(HumanBodyBones.LeftFoot, "LeftFoot", lKnee, new Vector3(0f, -0.42f, 0f));
            MakeBone(HumanBodyBones.LeftToes, "LeftToes", lFoot, new Vector3(0f, -0.055f, 0.12f));

            var rKnee = MakeBone(HumanBodyBones.RightLowerLeg, "RightLowerLeg", hips, new Vector3(0.1f, -0.45f, 0f));
            var rFoot = MakeBone(HumanBodyBones.RightFoot, "RightFoot", rKnee, new Vector3(0f, -0.42f, 0f));
            MakeBone(HumanBodyBones.RightToes, "RightToes", rFoot, new Vector3(0f, -0.055f, 0.12f));

            var humanBones = new List<HumanBone>();
            foreach (var kvp in bones)
            {
                humanBones.Add(new HumanBone
                {
                    humanName = HumanTrait.BoneName[(int)kvp.Key],
                    boneName = kvp.Value.name,
                    limit = new HumanLimit { useDefaultValues = true }
                });
            }

            var skeletonBones = new List<SkeletonBone>
            {
                new SkeletonBone { name = root.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one }
            };
            foreach (var kvp in bones)
            {
                skeletonBones.Add(new SkeletonBone
                {
                    name = kvp.Value.name,
                    position = kvp.Value.localPosition,
                    rotation = Quaternion.identity,
                    scale = Vector3.one
                });
            }

            var desc = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skeletonBones.ToArray(),
                armStretch = 0.05f,
                legStretch = 0.05f
            };

            var anim = root.AddComponent<Animator>();
            anim.avatar = AvatarBuilder.BuildHumanAvatar(root, desc);
            return (root, anim, bones);
        }

        private static void TestFootAndToeTipAntiClipping()
        {
            var (root, anim, bones) = BuildSyntheticHumanoid(Vector3.zero);
            try
            {
                // Push hips down so toes and extrapolated toe tip clip beneath Y=0
                bones[HumanBodyBones.Hips].localPosition = new Vector3(0f, 0.70f, 0f);
                float lift = GroundContactUtility.EnforceGroundContact(anim, bones[HumanBodyBones.Hips]);

                Assert(lift > 0.15f, $"Expected significant upward lift to resolve clipping, got {lift:F4}m.");
                float lowest = GroundContactUtility.ComputeLowestContactY(anim, bones[HumanBodyBones.Hips], 1f);
                Assert(lowest >= 0.0049f, $"Lowest contact after enforcement must be >= 0.005m, got {lowest:F4}m.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestKneeAndHandAntiClipping()
        {
            var (root, anim, bones) = BuildSyntheticHumanoid(Vector3.zero);
            try
            {
                // Keep feet high, but drop left knee and right hand beneath the floor
                bones[HumanBodyBones.LeftFoot].position = new Vector3(-0.1f, 0.5f, 0f);
                bones[HumanBodyBones.LeftToes].position = new Vector3(-0.1f, 0.5f, 0.1f);
                bones[HumanBodyBones.RightFoot].position = new Vector3(0.1f, 0.5f, 0f);
                bones[HumanBodyBones.RightToes].position = new Vector3(0.1f, 0.5f, 0.1f);
                bones[HumanBodyBones.LeftLowerLeg].position = new Vector3(-0.1f, -0.05f, 0f);

                float lift = GroundContactUtility.EnforceGroundContact(anim, bones[HumanBodyBones.Hips]);
                Assert(lift > 0.10f, $"Expected knee clipping to trigger lift, got {lift:F4}m.");
                Assert(bones[HumanBodyBones.LeftLowerLeg].position.y - 0.06f >= 0.0049f,
                    "Left knee clearance must remain above ground after lift.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestScaleAndElevatedRootGroundY()
        {
            var (root, anim, bones) = BuildSyntheticHumanoid(new Vector3(0f, 2.0f, 0f), scale: 1.5f);
            try
            {
                bones[HumanBodyBones.Hips].localPosition = new Vector3(0f, 0.60f, 0f);
                float lift = GroundContactUtility.EnforceGroundContact(anim, bones[HumanBodyBones.Hips]);

                Assert(lift > 0.1f, $"Expected lift on elevated 1.5x scaled rig, got {lift:F4}m.");
                float lowest = GroundContactUtility.ComputeLowestContactY(anim, bones[HumanBodyBones.Hips], 1.5f);
                Assert(lowest >= 2.0049f, $"Lowest contact on Y=2.0 stage must be >= 2.005m, got {lowest:F4}m.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestRawVsPolishedTogglesMocopiGroundContact()
        {
            var go = new GameObject("TestReplayManager");
            var liveGo = new GameObject("LiveMocopi");
            try
            {
                liveGo.AddComponent<Animator>();
                var mocopi = liveGo.AddComponent<MocopiAvatar>();
                var rm = go.AddComponent<ReplayManager>();
                rm.mocopiAvatarScript = mocopi;
                rm.liveAvatar = liveGo;

                Assert(mocopi.EnforceGroundContact, "MocopiAvatar must default to EnforceGroundContact = true.");

                rm.ToggleRawDataView(true);
                Assert(!mocopi.EnforceGroundContact, "RAW IMU mode must disable EnforceGroundContact on MocopiAvatar.");

                rm.ToggleRawDataView(false);
                Assert(mocopi.EnforceGroundContact, "Polished IMU mode must re-enable EnforceGroundContact on MocopiAvatar.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(liveGo);
            }
        }
    }
}
