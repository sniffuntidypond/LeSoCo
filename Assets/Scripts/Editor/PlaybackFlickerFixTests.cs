using System;
using System.Collections.Generic;
using System.Reflection;
using Mocopi.Receiver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Regression tests for the Mocopi post-recording playback flicker / overlapping T-pose bug
    /// across Coach mode, multi-session cycles, and scene avatar wiring.
    /// </summary>
    public static class PlaybackFlickerFixTests
    {
        private static readonly BindingFlags PrivateInstance =
            BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("LeSoCo/Run Playback Flicker Fix Tests", false, 105)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Playback Flicker Fix Tests...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("MocopiAvatar Update skips pose overwrite while IsLockSkeletonUpdate is true and resets buffer on unlock", TestMocopiLockBlocksUpdateAvatarPoseAndResetsOnUnlock, ref passed, ref failed);
            Test("ReplayManager resolves inactive Player_Replay without overwriting liveAnimator fallback", TestEnsureAvatarReferencesResolvesInactivePlayerReplay, ref passed, ref failed);
            Test("ReplayManager keeps live and replay avatars strictly separated across Record -> Play -> Reset -> Record cycles", TestReplayManagerMultiSessionNoOverlapAndLocksAllMocopi, ref passed, ref failed);
            Test("LeSoCo_v1.3.10 scene wires Player_Live and inactive Player_Replay cleanly for playback", TestLeSoCoScenePlaybackWiringNoOverlap, ref passed, ref failed);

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
                Debug.Log("<color=green>[TEST SUITE] ALL PLAYBACK FLICKER FIX TESTS PASSED!</color>");
            }
        }

        private static void Test(string name, Action testAction, ref int passed, ref int failed)
        {
            try
            {
                testAction();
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
            if (!condition)
            {
                throw new Exception($"Assertion Failed: {message}");
            }
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, PrivateInstance);
            if (mi == null)
            {
                throw new Exception($"Method '{methodName}' not found on {target.GetType().Name}.");
            }
            mi.Invoke(target, args);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, PrivateInstance);
            if (fi == null)
            {
                throw new Exception($"Field '{fieldName}' not found on {target.GetType().Name}.");
            }
            return (T)fi.GetValue(target);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, PrivateInstance);
            if (fi == null)
            {
                throw new Exception($"Field '{fieldName}' not found on {target.GetType().Name}.");
            }
            fi.SetValue(target, value);
        }

        private static List<KinematicRingBuffer.FrameData> CreateSyntheticMotionFrames(int count, float baseYawDeg)
        {
            var frames = new List<KinematicRingBuffer.FrameData>(count);
            for (int i = 0; i < count; i++)
            {
                var frame = new KinematicRingBuffer.FrameData
                {
                    timeStamp = i / 60f,
                    hipPosition = new Vector3(0f, 1.0f, 0f),
                    boneRotations = new Dictionary<HumanBodyBones, Quaternion>
                    {
                        { HumanBodyBones.Hips, Quaternion.Euler(0f, baseYawDeg + i * 0.5f, 0f) },
                        { HumanBodyBones.Spine, Quaternion.Euler(5f, 0f, 0f) },
                        { HumanBodyBones.RightUpperArm, Quaternion.Euler(0f, 0f, -35f) }
                    }
                };
                frames.Add(frame);
            }
            return frames;
        }

        private static void TestMocopiLockBlocksUpdateAvatarPoseAndResetsOnUnlock()
        {
            var root = new GameObject("Test_MocopiAvatar_Lock");
            try
            {
                var anim = root.AddComponent<Animator>();
                var mocopi = root.AddComponent<MocopiAvatar>();
                InvokePrivate(mocopi, "Awake");

                // Simulate an active initialized Mocopi skeleton with buffered pose updates pending
                SetPrivateField(mocopi, "isSkeletonInitialized", true);
                SetPrivateField(mocopi, "isSkeletonUpdated", true);
                SetPrivateField(mocopi, "lastUsedIndex", 0);

                // Even if poseBuffer/humanPoseHandlerDst were active, locking must short-circuit Update()
                // before InvokeUpdateSkeleton(), BufferAvatarPose(), and UpdateAvatarPose() execute.
                mocopi.IsLockSkeletonUpdate = true;
                InvokePrivate(mocopi, "Update");

                bool stillUpdated = GetPrivateField<bool>(mocopi, "isSkeletonUpdated");
                int bufferedIdxWhileLocked = GetPrivateField<int>(mocopi, "lastUsedIndex");
                Assert(!stillUpdated, "Locked MocopiAvatar.Update() must clear isSkeletonUpdated instead of buffering/applying pose.");
                Assert(bufferedIdxWhileLocked == 0, "Locking must preserve/skip UpdateAvatarPose without throwing or mutating playback state.");

                // Unlocking must reset buffer indices so stale pre-review timestamps are discarded
                mocopi.IsLockSkeletonUpdate = false;
                int resetIdx = GetPrivateField<int>(mocopi, "lastUsedIndex");
                Assert(resetIdx == -1, $"Unlocking IsLockSkeletonUpdate must call ResetBuffer() (expected lastUsedIndex=-1, got {resetIdx}).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestEnsureAvatarReferencesResolvesInactivePlayerReplay()
        {
            var container = new GameObject("Test_ReplayRef_Root");
            var liveGo = new GameObject("Player_Live");
            var replayGo = new GameObject("Player_Replay");
            try
            {
                liveGo.transform.SetParent(container.transform, false);
                replayGo.transform.SetParent(container.transform, false);

                var liveAnim = liveGo.AddComponent<Animator>();
                var replayAnim = replayGo.AddComponent<Animator>();
                replayGo.SetActive(false); // Matches LeSoCo_v1.3.10 scene setup

                var replayMgr = container.AddComponent<ReplayManager>();
                replayMgr.liveAvatar = liveGo;
                replayMgr.replayAvatarAnimator = null;

                replayMgr.EnsureAvatarReferences();

                Assert(replayMgr.replayAvatarAnimator == replayAnim,
                    $"Expected EnsureAvatarReferences to bind inactive Player_Replay Animator, got {(replayMgr.replayAvatarAnimator != null ? replayMgr.replayAvatarAnimator.name : "null")}.");
                Assert(replayMgr.playerAnimator == liveAnim, "Expected playerAnimator to bind to Player_Live.");

                // Also verify explicit single-avatar assignment (used by DockingSystemTests) is preserved
                replayMgr.replayAvatarAnimator = liveAnim;
                SetPrivateField(replayMgr, "replayAnimatorResolvedAsFallback", false);
                replayMgr.EnsureAvatarReferences();
                Assert(replayMgr.replayAvatarAnimator == liveAnim, "Explicitly assigned replayAvatarAnimator must not be overwritten.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(container);
            }
        }

        private static void TestReplayManagerMultiSessionNoOverlapAndLocksAllMocopi()
        {
            var root = new GameObject("Test_MultiSession_Root");
            var liveGo = new GameObject("Player_Live");
            var replayGo = new GameObject("Player_Replay");
            var extraMocopiGo = new GameObject("Extra_Mocopi");

            try
            {
                liveGo.AddComponent<Animator>();
                liveGo.AddComponent<SkinnedMeshRenderer>();
                var liveMocopi = liveGo.AddComponent<MocopiAvatar>();
                InvokePrivate(liveMocopi, "Awake");

                extraMocopiGo.AddComponent<Animator>();
                var extraMocopi = extraMocopiGo.AddComponent<MocopiAvatar>();
                InvokePrivate(extraMocopi, "Awake");

                var replayAnim = replayGo.AddComponent<Animator>();
                replayGo.AddComponent<SkinnedMeshRenderer>();
                replayGo.SetActive(false);

                var replayMgr = root.AddComponent<ReplayManager>();
                replayMgr.liveAvatar = liveGo;
                replayMgr.replayAvatarAnimator = replayAnim;
                replayMgr.mocopiAvatarScript = liveMocopi;
                replayMgr.isCoachMode = true;

                var ringBuffer = root.AddComponent<KinematicRingBuffer>();
                replayMgr.dataBuffer = ringBuffer;
                ringBuffer.replayManager = replayMgr;

                for (int session = 1; session <= 2; session++)
                {
                    // 1. Live recording preparation unlocks all MocopiAvatars and shows Player_Live only
                    ringBuffer.StartRecordingUI(true);
                    Assert(liveGo.activeSelf && !replayGo.activeSelf, $"Session {session}: StartRecordingUI must keep Player_Live active and Player_Replay inactive.");
                    Assert(!liveMocopi.IsLockSkeletonUpdate && !extraMocopi.IsLockSkeletonUpdate,
                        $"Session {session}: StartRecordingUI must unlock all MocopiAvatar instances.");

                    // 2. Load recorded motion & enter review / play
                    var frames = CreateSyntheticMotionFrames(30, session * 45f);
                    replayMgr.SetCoachBuffer(frames, forceReviewUpdate: false, rawFrames: frames);
                    replayMgr.StartManualReview();
                    replayMgr.Play();

                    Assert(replayMgr.isReviewMode && replayMgr.isPlaying, $"Session {session}: ReplayManager must be in active review playback.");
                    Assert(!liveGo.activeSelf && replayGo.activeSelf,
                        $"Session {session}: Playback must hide liveAvatar and activate separate replayAvatar (no overlap).");
                    Assert(!replayAnim.enabled, $"Session {session}: replayAvatarAnimator must remain disabled so Animator cannot overwrite frames.");
                    Assert(liveMocopi.IsLockSkeletonUpdate && extraMocopi.IsLockSkeletonUpdate,
                        $"Session {session}: All MocopiAvatar instances must be locked during review playback.");

                    // Simulate Update ticks while floatFrameIndex advances less than 1 integer frame (slow-motion / high FPS)
                    for (int tick = 0; tick < 5; tick++)
                    {
                        InvokePrivate(replayMgr, "Update");
                        InvokePrivate(liveMocopi, "Update");
                        Assert(!liveGo.activeSelf && replayGo.activeSelf, $"Session {session} tick {tick}: Live and Replay must never overlap during playback.");
                        Assert(!replayAnim.enabled, $"Session {session} tick {tick}: replayAvatarAnimator must remain disabled.");
                        Assert(liveMocopi.IsLockSkeletonUpdate, $"Session {session} tick {tick}: MocopiAvatar must remain locked.");
                    }

                    // 3. Reset for next session restores live avatar cleanly
                    replayMgr.ResetReplaySession();
                    Assert(liveGo.activeSelf && !replayGo.activeSelf, $"Session {session}: ResetReplaySession must restore Player_Live and hide Player_Replay.");
                    Assert(!liveMocopi.IsLockSkeletonUpdate && !extraMocopi.IsLockSkeletonUpdate,
                        $"Session {session}: ResetReplaySession must unlock all MocopiAvatars for future recording.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(liveGo);
                UnityEngine.Object.DestroyImmediate(replayGo);
                UnityEngine.Object.DestroyImmediate(extraMocopiGo);
            }
        }

        private static void TestLeSoCoScenePlaybackWiringNoOverlap()
        {
            string scenePath = "Assets/Scenes/LeSoCo_v1.3.10.unity";
            if (!System.IO.File.Exists(scenePath))
            {
                Debug.LogWarning($"[PlaybackFlickerFixTests] Skipping scene test; {scenePath} not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Assert(scene.IsValid() && scene.isLoaded, $"Failed to open {scenePath}");

            ReplayManager replayMgr = UnityEngine.Object.FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            Assert(replayMgr != null, "ReplayManager missing in LeSoCo_v1.3.10 scene.");

            replayMgr.EnsureAvatarReferences();
            Assert(replayMgr.liveAvatar != null, "liveAvatar missing after EnsureAvatarReferences.");
            Assert(replayMgr.replayAvatarAnimator != null, "replayAvatarAnimator missing after EnsureAvatarReferences.");
            Assert(replayMgr.replayAvatarAnimator.gameObject != replayMgr.liveAvatar,
                $"Expected distinct Player_Live and Player_Replay in {scenePath}, got same object {replayMgr.liveAvatar.name}.");

            MocopiAvatar mocopi = replayMgr.liveAvatar.GetComponentInChildren<MocopiAvatar>(true);
            Assert(mocopi != null, "MocopiAvatar missing on Player_Live.");
            Assert(mocopi.Animator != null && mocopi.Animator.avatar != null && mocopi.Animator.avatar.isHuman,
                "Player_Live Animator must have a valid Humanoid avatar.");

            // Verify locking stops HumanPoseHandler.SetHumanPose from snapping a posed bone back to T-pose
            Transform hips = mocopi.Animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform rightArm = mocopi.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Assert(hips != null && rightArm != null, "Humanoid hips/RightUpperArm transforms not found.");

            Quaternion posedRot = Quaternion.Euler(12f, 80f, -25f);
            rightArm.localRotation = posedRot;

            // Prepare HumanPoseHandler and non-empty pose buffer entry to replicate post-recording live state
            var handler = new HumanPoseHandler(mocopi.Animator.avatar, mocopi.transform);
            SetPrivateField(mocopi, "humanPoseHandlerDst", handler);
            SetPrivateField(mocopi, "isSkeletonInitialized", true);
            SetPrivateField(mocopi, "lastUsedIndex", 0);

            var frames = CreateSyntheticMotionFrames(20, 15f);
            replayMgr.SetCoachBuffer(frames, forceReviewUpdate: false, rawFrames: frames);
            replayMgr.isCoachMode = true;
            replayMgr.StartManualReview();
            replayMgr.Play();

            Assert(!replayMgr.liveAvatar.activeSelf, "Player_Live must be deactivated during Coach playback in LeSoCo_v1.3.10.");
            Assert(replayMgr.replayAvatarAnimator.gameObject.activeSelf, "Player_Replay must be active during Coach playback in LeSoCo_v1.3.10.");
            Assert(mocopi.IsLockSkeletonUpdate, "Player_Live MocopiAvatar must be locked during Coach playback.");

            // Run Mocopi Update while locked and verify posed bone does not snap
            SetPrivateField(mocopi, "isSkeletonUpdated", true);
            InvokePrivate(mocopi, "Update");
            Assert(Quaternion.Angle(rightArm.localRotation, posedRot) < 0.01f,
                "Locked MocopiAvatar.Update() altered Humanoid bone rotation!");

            replayMgr.ResetReplaySession();
            Assert(replayMgr.liveAvatar.activeSelf && !replayMgr.replayAvatarAnimator.gameObject.activeSelf,
                "ResetReplaySession must restore Player_Live and hide Player_Replay in LeSoCo_v1.3.10.");
            Assert(!mocopi.IsLockSkeletonUpdate, "MocopiAvatar must be unlocked after ResetReplaySession.");
        }
    }
}
