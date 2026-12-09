using System;
using System.Collections.Generic;
using LeSoCo.Serialization;
using LeSoCo.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Unit tests for 60 / 120 FPS recording session selection, buffer scaling, and playback FPS resolution.
    /// </summary>
    public static class RecordingFrameRateTests
    {
        [MenuItem("LeSoCo/Run Recording Frame Rate Tests", false, 106)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Recording Frame Rate Tests...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("KinematicRingBuffer SetTargetFPS scales maxFrames and overrunFrames", TestRingBufferSetTargetFPS, ref passed, ref failed);
            Test("RecordingDashboardPanel SetRecordingFPS persists preference and updates ring buffer", TestDashboardSetRecordingFPS, ref passed, ref failed);
            Test("ReplayManager GetActivePlaybackFPS prefers active clip metadata fps", TestReplayManagerActivePlaybackFPS, ref passed, ref failed);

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
                Debug.Log("<color=green>[TEST SUITE] ALL RECORDING FRAME RATE TESTS PASSED!</color>");
            }
        }

        private static void Test(string name, Action testAction, ref int passed, ref int failed)
        {
            try
            {
                testAction();
                Debug.Log($"[PASS] {name}");
                passed++;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FAIL] {name}: {ex.Message}\n{ex.StackTrace}");
                failed++;
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void TestRingBufferSetTargetFPS()
        {
            var go = new GameObject("TestRingBuffer");
            try
            {
                var rb = go.AddComponent<KinematicRingBuffer>();
                rb.bufferDurationSeconds = 10f;

                rb.SetTargetFPS(60f);
                Assert(Mathf.Approximately(rb.targetFPS, 60f), $"Expected targetFPS 60, got {rb.targetFPS}");
                Assert(rb.maxFrames == 600, $"Expected maxFrames 600 at 60 FPS, got {rb.maxFrames}");
                Assert(rb.overrunFrames == 90, $"Expected overrunFrames 90 at 60 FPS, got {rb.overrunFrames}");

                rb.SetTargetFPS(120f);
                Assert(Mathf.Approximately(rb.targetFPS, 120f), $"Expected targetFPS 120, got {rb.targetFPS}");
                Assert(rb.maxFrames == 1200, $"Expected maxFrames 1200 at 120 FPS, got {rb.maxFrames}");
                Assert(rb.overrunFrames == 180, $"Expected overrunFrames 180 at 120 FPS, got {rb.overrunFrames}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void TestDashboardSetRecordingFPS()
        {
            bool hadPrev = PlayerPrefs.HasKey(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS);
            float prevPref = PlayerPrefs.GetFloat(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS, 60f);

            var rbGo = new GameObject("TestDashboardRingBuffer");
            var dashGo = new GameObject("TestRecordingDashboard");
            try
            {
                var rb = rbGo.AddComponent<KinematicRingBuffer>();
                var dash = dashGo.AddComponent<RecordingDashboardPanel>();

                dash.fps60Button = CreateDummyButton("FPS_60_Button", dashGo.transform);
                dash.fps120Button = CreateDummyButton("FPS_120_Button", dashGo.transform);

                dash.SetRecordingFPS(120f);
                Assert(Mathf.Approximately(dash.selectedRecordingFPS, 120f), $"Expected selectedRecordingFPS 120, got {dash.selectedRecordingFPS}");
                Assert(Mathf.Approximately(rb.targetFPS, 120f), $"Expected ringBuffer.targetFPS 120, got {rb.targetFPS}");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS, 0f), 120f), "Expected PlayerPrefs to store 120 FPS");

                dash.SetRecordingFPS(60f);
                Assert(Mathf.Approximately(dash.selectedRecordingFPS, 60f), $"Expected selectedRecordingFPS 60, got {dash.selectedRecordingFPS}");
                Assert(Mathf.Approximately(rb.targetFPS, 60f), $"Expected ringBuffer.targetFPS 60, got {rb.targetFPS}");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS, 0f), 60f), "Expected PlayerPrefs to store 60 FPS");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dashGo);
                UnityEngine.Object.DestroyImmediate(rbGo);
                if (hadPrev) PlayerPrefs.SetFloat(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS, prevPref);
                else PlayerPrefs.DeleteKey(RecordingDashboardPanel.PREF_KEY_RECORDING_FPS);
                PlayerPrefs.Save();
            }
        }

        private static void TestReplayManagerActivePlaybackFPS()
        {
            var rbGo = new GameObject("TestPlaybackRingBuffer");
            var rmGo = new GameObject("TestReplayManager");
            var fmGo = new GameObject("TestMotionFileManager");
            try
            {
                var rb = rbGo.AddComponent<KinematicRingBuffer>();
                rb.SetTargetFPS(60f);

                var rm = rmGo.AddComponent<ReplayManager>();
                rm.dataBuffer = rb;
                rm.SetCoachMode(false);

                var fm = fmGo.AddComponent<MotionFileManager>();
                var clip120 = new LeSoCoClip
                {
                    metadata = new ClipMetadata { fps = 120f, title = "Test120" }
                };
                fm.SetCurrentTraineeAttempt(clip120);

                float activeFps = rm.GetActivePlaybackFPS();
                Assert(Mathf.Approximately(activeFps, 120f), $"Expected active playback FPS 120 from clip metadata, got {activeFps}");

                fm.SetCurrentTraineeAttempt(null);
                float fallbackFps = rm.GetActivePlaybackFPS();
                Assert(Mathf.Approximately(fallbackFps, 60f), $"Expected fallback FPS 60 from ringBuffer, got {fallbackFps}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fmGo);
                UnityEngine.Object.DestroyImmediate(rmGo);
                UnityEngine.Object.DestroyImmediate(rbGo);
            }
        }

        private static Button CreateDummyButton(string name, Transform parent)
        {
            var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);
            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(btnGo.transform, false);
            return btnGo.GetComponent<Button>();
        }
    }
}
