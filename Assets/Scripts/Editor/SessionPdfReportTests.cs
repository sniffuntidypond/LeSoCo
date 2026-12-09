using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using LeSoCo.Reporting;
using LeSoCo.Serialization;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Automated Editor verification suite for the Coaching PDF Report feature.
    /// Tests PdfWriter PDF 1.4 compliance, SessionReportAnalyzer improvement detection,
    /// and SessionPdfReportGenerator end-to-end file generation.
    /// </summary>
    public static class SessionPdfReportTests
    {
        [MenuItem("LeSoCo/Run Session PDF Report Tests", false, 103)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Session PDF Report Test Suite...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("PdfWriter Generates Valid Multi-Page PDF 1.4 With Escaped Text", TestPdfWriterGeneratesValidMultiPagePdf, ref passed, ref failed);
            Test("SessionReportAnalyzer Detects Improvement Areas Against Coach Reference", TestAnalyzerDetectsImprovementAreasAgainstCoach, ref passed, ref failed);
            Test("SessionReportAnalyzer Handles Trainee-Only And Empty Sessions Gracefully", TestAnalyzerHandlesTraineeOnlyAndEmptySessions, ref passed, ref failed);
            Test("SessionPdfReportGenerator Writes Valid Coaching PDF File To Disk", TestPdfReportGeneratorWritesValidFile, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[PDF REPORT TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[PDF REPORT TEST SUITE] FAILED with {failed} failures.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
            else
            {
                Debug.Log("<color=green>[PDF REPORT TEST SUITE] ALL PDF REPORT TESTS PASSED!</color>");
                if (Application.isBatchMode) EditorApplication.Exit(0);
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
            if (!condition) throw new Exception(message);
        }

        private static void TestPdfWriterGeneratesValidMultiPagePdf()
        {
            var pdf = new PdfWriter();
            pdf.FillAndStrokeRoundedRect(40f, 40f, 515f, 60f, 8f, PdfColor.Navy);
            pdf.DrawText("Test Title (With Parentheses) & 45\u00B0", 56f, 70f, 14f, PdfColor.White, PdfFontStyle.Bold);
            pdf.DrawProgressBar(56f, 120f, 200f, 8f, 0.75f, PdfColor.Green, PdfColor.TrackGray);

            pdf.AddPage();
            pdf.DrawWrappedText("Page two wrapped paragraph for coach feedback verification.", 40f, 60f, 480f, 10f, 14f, PdfColor.Black);

            byte[] bytes = pdf.BuildPdfBytes();
            Assert(bytes != null && bytes.Length > 500, "Generated PDF byte array should be non-empty.");
            Assert(pdf.PageCount == 2, $"Expected 2 pages, got {pdf.PageCount}.");

            string ascii = Encoding.ASCII.GetString(bytes);
            Assert(ascii.StartsWith("%PDF-1.4"), "PDF must start with %PDF-1.4 header.");
            Assert(ascii.Contains("/Count 2"), "Pages object must declare /Count 2.");
            Assert(ascii.Contains("xref"), "PDF must contain xref table.");
            Assert(ascii.Contains("startxref"), "PDF must contain startxref.");
            Assert(ascii.TrimEnd().EndsWith("%%EOF"), "PDF must end with %%EOF.");
            Assert(ascii.Contains("\\(With Parentheses\\)"), "Parentheses in PDF text strings must be escaped.");
        }

        private static void TestAnalyzerDetectsImprovementAreasAgainstCoach()
        {
            // Build a strong Coach kick sequence and a weaker Trainee kick sequence
            List<KinematicRingBuffer.FrameData> coachFrames = BuildSyntheticKickFrames(
                frameCount: 150,
                fps: 60f,
                approachSpeed: 3.6f,
                peakFootVel: 14.5f,
                plantStabilityScale: 1.0f,
                trunkTwistDeg: 28f);

            List<KinematicRingBuffer.FrameData> traineeFrames = BuildSyntheticKickFrames(
                frameCount: 150,
                fps: 60f,
                approachSpeed: 1.6f,
                peakFootVel: 7.2f,
                plantStabilityScale: 0.25f,
                trunkTwistDeg: 6f);

            LeSoCoClip coachClip = LeSoCoClip.CreateFromBuffer(coachFrames, new ClipMetadata
            {
                title = "Pro Penalty Kick",
                athleteName = "Coach Alex",
                isCoachStandard = true,
                fps = 60f
            });

            LeSoCoClip traineeClip = LeSoCoClip.CreateFromBuffer(traineeFrames, new ClipMetadata
            {
                title = "Attempt 1",
                athleteName = "Trainee Sam",
                isCoachStandard = false,
                fps = 60f
            });

            traineeClip.annotations.Add(new SpatialAnnotation
            {
                tagID = 1,
                frameIndex = 95,
                timeStamp = 95f / 60f,
                bodyPartName = "RightFoot",
                title = "Ankle Lock",
                commentText = "Keep ankle locked downward through ball contact.",
                author = "Coach Alex"
            });

            SessionReportData report = SessionReportAnalyzer.AnalyzeSession(
                traineeClip,
                coachClip,
                liveCoachShoulder: 42f,
                liveTraineeShoulder: 70f,
                liveCoachArm: 60f,
                liveTraineeArm: 25f,
                hasLivePosture: true);

            Assert(report.hasCoachReference, "Report should recognize Coach reference.");
            Assert(report.hasKickStagesDetected, "Kick stages should be detected on synthetic kick.");
            Assert(report.improvementAreas.Count >= 4, $"Expected multiple evaluated areas, got {report.improvementAreas.Count}.");
            Assert(report.needsWorkCount >= 1, "Suboptimal trainee metrics + posture delta should flag at least 1 NeedsWork item.");
            Assert(report.improvementAreas[0].severity == ImprovementSeverity.NeedsWork, "NeedsWork items must be sorted first.");
            Assert(report.annotations.Count == 1, "Coach annotation should be included in report.");
            Assert(report.overallScore > 0 && report.overallScore < 100, $"Expected score between 1 and 99, got {report.overallScore}.");
        }

        private static void TestAnalyzerHandlesTraineeOnlyAndEmptySessions()
        {
            List<KinematicRingBuffer.FrameData> traineeFrames = BuildSyntheticKickFrames(
                frameCount: 120,
                fps: 60f,
                approachSpeed: 2.8f,
                peakFootVel: 11.5f,
                plantStabilityScale: 1.0f,
                trunkTwistDeg: 20f);

            LeSoCoClip traineeClip = LeSoCoClip.CreateFromBuffer(traineeFrames, new ClipMetadata
            {
                title = "Solo Drill",
                athleteName = "Sam",
                fps = 60f
            });

            SessionReportData soloReport = SessionReportAnalyzer.AnalyzeSession(traineeClip, null);
            Assert(!soloReport.hasCoachReference, "Solo session should not mark hasCoachReference.");
            Assert(soloReport.hasKickStagesDetected, "Solo kick should still detect stages.");
            Assert(soloReport.improvementAreas.Count > 0, "Solo session should evaluate against biomechanical benchmarks.");

            SessionReportData emptyReport = SessionReportAnalyzer.AnalyzeSession(null, null);
            Assert(emptyReport.frameCount == 0, "Empty session should have 0 frames.");
            Assert(!emptyReport.hasKickStagesDetected, "Empty session should not detect kick stages.");
        }

        private static void TestPdfReportGeneratorWritesValidFile()
        {
            List<KinematicRingBuffer.FrameData> coachFrames = BuildSyntheticKickFrames(140, 60f, 3.4f, 13.8f, 1.0f, 26f);
            List<KinematicRingBuffer.FrameData> traineeFrames = BuildSyntheticKickFrames(140, 60f, 2.0f, 8.5f, 0.4f, 10f);

            LeSoCoClip coachClip = LeSoCoClip.CreateFromBuffer(coachFrames, new ClipMetadata { title = "Coach Ref", athleteName = "Coach", isCoachStandard = true, fps = 60f });
            LeSoCoClip traineeClip = LeSoCoClip.CreateFromBuffer(traineeFrames, new ClipMetadata { title = "Session_Test", athleteName = "Jordan", fps = 60f });
            traineeClip.annotations.Add(new SpatialAnnotation
            {
                tagID = 1,
                frameIndex = 80,
                timeStamp = 1.33f,
                bodyPartName = "LeftFoot",
                title = "Plant Step",
                commentText = "Plant foot drifted slightly wide; step closer to ball line.",
                author = "Coach"
            });

            SessionReportData report = SessionReportAnalyzer.AnalyzeSession(traineeClip, coachClip);

            string tempPath = Path.Combine(Path.GetTempPath(), $"LeSoCo_TestReport_{Guid.NewGuid():N}.pdf");
            try
            {
                SessionPdfReportGenerator.GeneratePdf(report, tempPath);
                Assert(File.Exists(tempPath), "PDF file should exist on disk.");
                byte[] fileBytes = File.ReadAllBytes(tempPath);
                Assert(fileBytes.Length > 1500, $"Expected rich PDF (>1500 bytes), got {fileBytes.Length}.");

                string text = Encoding.ASCII.GetString(fileBytes);
                Assert(text.StartsWith("%PDF-1.4"), "Written file must be a valid PDF 1.4 document.");
                Assert(text.Contains("Coaching & Improvement Report"), "PDF must contain report title.");
                Assert(text.Contains("AREAS FOR IMPROVEMENT"), "PDF must contain Areas for Improvement section.");
                Assert(text.TrimEnd().EndsWith("%%EOF"), "Written PDF must end with %%EOF.");
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        private static List<KinematicRingBuffer.FrameData> BuildSyntheticKickFrames(
            int frameCount,
            float fps,
            float approachSpeed,
            float peakFootVel,
            float plantStabilityScale,
            float trunkTwistDeg)
        {
            var frames = new List<KinematicRingBuffer.FrameData>(frameCount);
            float dt = 1f / fps;
            int impactFrame = (int)(frameCount * 0.65f);
            int prepStart = (int)(frameCount * 0.40f);

            float zPos = 0f;
            for (int i = 0; i < frameCount; i++)
            {
                float t = i * dt;
                float speed = (i < prepStart) ? approachSpeed : approachSpeed * 0.35f;
                zPos += speed * dt;

                // Right foot kick arc peaking at impactFrame
                float rel = (i - impactFrame) / (fps * 0.18f);
                float swingEnv = Mathf.Exp(-rel * rel);
                float footZ = zPos + (i < impactFrame ? -0.35f * (1f - swingEnv) : 0.45f * swingEnv);
                float footY = 0.08f + (i > impactFrame ? 0.42f * swingEnv : 0.12f * swingEnv);
                if (i == impactFrame)
                {
                    footZ += (peakFootVel * dt);
                }

                // Plant foot drift when plantStabilityScale < 1
                float plantDrift = (i >= prepStart && i <= impactFrame) ? (1f - plantStabilityScale) * 0.22f * Mathf.Sin(i * 0.35f) : 0f;

                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = new Vector3(0f, 0.95f, zPos),
                    hipVelocity = new Vector3(0f, 0f, speed),
                    rightHipPos = new Vector3(0.11f, 0.90f, zPos),
                    rightKneePos = new Vector3(0.12f, 0.48f + footY * 0.3f, zPos + (footZ - zPos) * 0.4f),
                    rightFootPos = new Vector3(0.12f, footY, footZ),
                    rightToesPos = new Vector3(0.12f, footY, footZ + 0.15f),
                    leftHipPos = new Vector3(-0.11f, 0.90f, zPos),
                    leftKneePos = new Vector3(-0.12f + plantDrift * 0.5f, 0.48f, zPos),
                    leftFootPos = new Vector3(-0.14f + plantDrift, 0.05f, zPos + 0.05f),
                    leftToesPos = new Vector3(-0.14f + plantDrift, 0.04f, zPos + 0.20f)
                };

                float twist = (i >= prepStart && i <= impactFrame) ? trunkTwistDeg : 4f;
                f.boneRotations[HumanBodyBones.Hips] = Quaternion.Euler(0f, 10f, 0f);
                f.boneRotations[HumanBodyBones.Spine] = Quaternion.Euler(0f, twist, 0f);
                f.boneRotations[HumanBodyBones.Chest] = Quaternion.Euler(0f, twist, 0f);
                f.boneRotations[HumanBodyBones.RightLowerLeg] = Quaternion.Euler((i >= prepStart && i < impactFrame) ? -75f : -10f, 0f, 0f);
                f.boneRotations[HumanBodyBones.LeftUpperArm] = Quaternion.Euler(0f, 0f, 45f);

                frames.Add(f);
            }

            return frames;
        }
    }
}
