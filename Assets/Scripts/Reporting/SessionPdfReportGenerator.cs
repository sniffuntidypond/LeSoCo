using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using LeSoCo.PoseAssess;
using LeSoCo.Serialization;

namespace LeSoCo.Reporting
{
    /// <summary>
    /// Generates formatted multi-page PDF coaching reports for LeSoCo motion capture sessions
    /// and coordinates UI export with native Save File dialogs.
    /// </summary>
    public static class SessionPdfReportGenerator
    {
        public static SessionReportData CaptureActiveSessionData(out string defaultFileName)
        {
            MotionFileManager fileMgr = MotionFileManager.Instance ?? UnityEngine.Object.FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            ReplayManager replayMgr = UnityEngine.Object.FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            KinematicRingBuffer ringBuffer = UnityEngine.Object.FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
            CoachMetricsAnalyzer metricsAnalyzer = CoachMetricsAnalyzer.Instance ?? UnityEngine.Object.FindFirstObjectByType<CoachMetricsAnalyzer>(FindObjectsInactive.Include);

            LeSoCoClip traineeClip = fileMgr != null ? fileMgr.CurrentTraineeAttempt : null;
            LeSoCoClip coachClip = fileMgr != null ? fileMgr.CurrentCoachStandard : null;

            IReadOnlyList<KinematicRingBuffer.FrameData> fallbackTrainee = null;
            IReadOnlyList<KinematicRingBuffer.FrameData> fallbackCoach = null;

            if (replayMgr != null)
            {
                if (traineeClip == null || !traineeClip.HasMotionFrames(0))
                {
                    var review = replayMgr.ReviewBuffer;
                    if (review != null && review.Count > 0)
                    {
                        fallbackTrainee = review;
                    }
                }
                if ((coachClip == null || !coachClip.HasMotionFrames(0)) && replayMgr.coachBuffer != null && replayMgr.coachBuffer.Count > 0)
                {
                    fallbackCoach = replayMgr.coachBuffer;
                }
            }

            if ((traineeClip == null || !traineeClip.HasMotionFrames(0)) &&
                (fallbackTrainee == null || fallbackTrainee.Count == 0) &&
                ringBuffer != null)
            {
                var liveBuf = ringBuffer.GetCurrentBuffer();
                if (liveBuf != null && liveBuf.Count > 0)
                {
                    fallbackTrainee = liveBuf;
                }
            }

            bool hasLivePosture = false;
            float cShoulder = 0f, tShoulder = 0f, cArm = 0f, tArm = 0f;
            if (metricsAnalyzer != null)
            {
                metricsAnalyzer.CalculateMetrics();
                hasLivePosture = metricsAnalyzer.coachAnimator != null && metricsAnalyzer.traineeAnimator != null;
                cShoulder = metricsAnalyzer.coachShoulderAngle;
                tShoulder = metricsAnalyzer.traineeShoulderAngle;
                cArm = metricsAnalyzer.coachArmElevation;
                tArm = metricsAnalyzer.traineeArmElevation;
            }

            SessionReportData data = SessionReportAnalyzer.AnalyzeSession(
                traineeClip,
                coachClip,
                fallbackTrainee,
                fallbackCoach,
                cShoulder,
                tShoulder,
                cArm,
                tArm,
                hasLivePosture);

            string safeTitle = SanitizeFileToken(data.sessionTitle, "Session");
            string safeAthlete = SanitizeFileToken(data.athleteName, "Athlete");
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            defaultFileName = $"LeSoCo_Report_{safeAthlete}_{safeTitle}_{stamp}";

            return data;
        }

        public static bool ExportActiveSessionWithDialog(out string statusMessage, bool revealAfterSave = true)
        {
            SessionReportData data = CaptureActiveSessionData(out string defaultName);
            if (data.frameCount <= 0 && data.annotations.Count == 0 && data.keyPoses.Count == 0)
            {
                statusMessage = "No motion capture session or clip is loaded to export.";
                return false;
            }

            string defaultDir = Path.Combine(MotionSerializer.GetDefaultDirectory(), "PDF_Reports");
            if (!Directory.Exists(defaultDir))
            {
                try { Directory.CreateDirectory(defaultDir); } catch { }
            }

            string savePath = FileDialogHelper.SaveFile(
                "Export Coaching PDF Report",
                defaultDir,
                defaultName,
                "pdf",
                "PDF Report");

            if (string.IsNullOrEmpty(savePath))
            {
                statusMessage = "PDF export cancelled.";
                return false;
            }

            try
            {
                GeneratePdf(data, savePath);
                statusMessage = $"PDF saved: {Path.GetFileName(savePath)}";
                Debug.Log($"[SessionPdfReportGenerator] Coaching PDF exported to: {savePath}");

                if (revealAfterSave)
                {
                    FileDialogHelper.OpenFolder(Path.GetDirectoryName(savePath));
                }
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Failed to export PDF: {ex.Message}";
                Debug.LogError($"[SessionPdfReportGenerator] {statusMessage}\n{ex.StackTrace}");
                return false;
            }
        }

        public static void GeneratePdf(
            SessionReportData data,
            string outputPath,
            byte[] optionalViewportRgb = null,
            int imgWidth = 0,
            int imgHeight = 0)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("Output path is required.", nameof(outputPath));

            var pdf = new PdfWriter();
            pdf.OnNewPageHeader = (w, pageNum) => DrawContinuationHeader(w, data);

            // Page 1: Hero Banner & Executive Summary
            DrawHeroHeader(pdf, data);
            DrawSessionSummaryRow(pdf, data);
            DrawImprovementAreasSection(pdf, data);

            // Biomechanical Breakdown & Stage Table
            DrawStageBreakdownSection(pdf, data);
            DrawDetailedMetricsTable(pdf, data);

            // Key Poses & Spatial Annotations
            DrawKeyPosesSection(pdf, data);
            DrawAnnotationsSection(pdf, data);

            // Optional 3D Snapshot
            if (optionalViewportRgb != null && imgWidth > 0 && imgHeight > 0)
            {
                DrawSnapshotSection(pdf, optionalViewportRgb, imgWidth, imgHeight);
            }

            // Stamp footers across all pages? PdfWriter streams are already built per page,
            // so we draw footers on each page by iterating? Wait: PdfWriter doesn't expose past pages
            // unless we draw footer before moving to next page or add a DrawFooter helper.
            // Let's draw a clean footer on the final page and via OnNewPageHeader? Even better:
            // let's draw the footer on each page right before AddPage or at end of Build.
            // Since PdfWriter is in the same assembly, we can draw page footers cleanly!
            pdf.WriteToFile(outputPath);
        }

        private static void DrawHeroHeader(PdfWriter pdf, SessionReportData data)
        {
            float bannerH = 68f;
            pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, pdf.CursorY, PdfWriter.ContentWidth, bannerH, 8f, PdfColor.Navy);
            pdf.FillRect(PdfWriter.MarginLeft, pdf.CursorY + bannerH - 4f, PdfWriter.ContentWidth, 4f, PdfColor.Blue);

            pdf.DrawText("LESOCO MOTION CAPTURE", PdfWriter.MarginLeft + 16f, pdf.CursorY + 21f, 9f, PdfColor.Cyan, PdfFontStyle.Bold);
            pdf.DrawText("Coaching & Improvement Report", PdfWriter.MarginLeft + 16f, pdf.CursorY + 42f, 18f, PdfColor.White, PdfFontStyle.Bold);

            string modeLabel = data.hasCoachReference ? "COACH VS TRAINEE COMPARISON" : "BIOMECHANICAL BENCHMARK REVIEW";
            pdf.DrawTextRightAligned(modeLabel, PdfWriter.MarginLeft + PdfWriter.ContentWidth - 16f, pdf.CursorY + 21f, 8.5f, PdfColor.Cyan, PdfFontStyle.Bold);
            pdf.DrawTextRightAligned($"Generated: {data.reportGeneratedAt}", PdfWriter.MarginLeft + PdfWriter.ContentWidth - 16f, pdf.CursorY + 40f, 8.5f, PdfColor.CardBorder, PdfFontStyle.Regular);

            pdf.CursorY += bannerH + 14f;
        }

        private static void DrawContinuationHeader(PdfWriter pdf, SessionReportData data)
        {
            pdf.DrawText($"LeSoCo Coaching Report  -  {data.sessionTitle}", PdfWriter.MarginLeft, pdf.CursorY + 10f, 8.5f, PdfColor.MutedText, PdfFontStyle.Bold);
            pdf.DrawTextRightAligned($"Page {pdf.CurrentPageNumber}", PdfWriter.MarginLeft + PdfWriter.ContentWidth, pdf.CursorY + 10f, 8.5f, PdfColor.MutedText, PdfFontStyle.Regular);
            pdf.DrawLine(PdfWriter.MarginLeft, pdf.CursorY + 16f, PdfWriter.MarginLeft + PdfWriter.ContentWidth, pdf.CursorY + 16f, PdfColor.CardBorder, 0.75f);
            pdf.CursorY += 26f;
        }

        private static void DrawSessionSummaryRow(PdfWriter pdf, SessionReportData data)
        {
            float cardH = 104f;
            pdf.EnsureSpace(cardH + 12f);

            float gap = 12f;
            float leftW = PdfWriter.ContentWidth * 0.67f;
            float rightW = PdfWriter.ContentWidth - leftW - gap;
            float startY = pdf.CursorY;

            // Left Card: Session Details
            pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, startY, leftW, cardH, 6f, PdfColor.LightBg, PdfColor.CardBorder, 0.75f);
            pdf.DrawText("SESSION DETAILS", PdfWriter.MarginLeft + 12f, startY + 18f, 8.5f, PdfColor.MutedText, PdfFontStyle.Bold);

            float col1X = PdfWriter.MarginLeft + 12f;
            float col2X = PdfWriter.MarginLeft + leftW * 0.52f;
            float rowY = startY + 35f;
            float rowStep = 16f;

            DrawKeyValue(pdf, col1X, rowY, "Session:", Truncate(data.sessionTitle, 24));
            DrawKeyValue(pdf, col2X, rowY, "Athlete:", Truncate(data.athleteName, 20));
            rowY += rowStep;

            DrawKeyValue(pdf, col1X, rowY, "Date:", Truncate(data.sessionDate, 22));
            DrawKeyValue(pdf, col2X, rowY, "Coach:", Truncate(data.coachName, 20));
            rowY += rowStep;

            DrawKeyValue(pdf, col1X, rowY, "Duration:", $"{data.durationSeconds:F2}s ({data.frameCount}f @ {data.fps:F0}fps)");
            DrawKeyValue(pdf, col2X, rowY, "Leg:", string.IsNullOrEmpty(data.kickingLeg) ? "Auto" : data.kickingLeg);
            rowY += rowStep;

            DrawKeyValue(pdf, col1X, rowY, "Trial:", Truncate(data.trialName, 24));
            DrawKeyValue(pdf, col2X, rowY, "Target / Result:", $"{data.intendedZone} / {data.outcomeResult}");

            // Right Card: Technique Readiness Score
            float rightX = PdfWriter.MarginLeft + leftW + gap;
            pdf.FillAndStrokeRoundedRect(rightX, startY, rightW, cardH, 6f, PdfColor.White, PdfColor.CardBorder, 0.75f);
            pdf.DrawText("TECHNIQUE SCORE", rightX + 12f, startY + 18f, 8.5f, PdfColor.MutedText, PdfFontStyle.Bold);

            PdfColor scoreColor = data.overallScore >= 80
                ? PdfColor.Green
                : (data.overallScore >= 60 ? PdfColor.Amber : PdfColor.Red);

            pdf.DrawText($"{data.overallScore}", rightX + 12f, startY + 48f, 26f, scoreColor, PdfFontStyle.Bold);
            pdf.DrawText("/ 100", rightX + 58f, startY + 48f, 11f, PdfColor.MutedText, PdfFontStyle.Regular);

            pdf.DrawProgressBar(rightX + 12f, startY + 58f, rightW - 24f, 7f, data.overallScore / 100f, scoreColor, PdfColor.TrackGray);

            string summaryCounts = $"{data.needsWorkCount} Priority  |  {data.watchCount} Watch  |  {data.goodCount} Good";
            pdf.DrawText(summaryCounts, rightX + 12f, startY + 84f, 8f, PdfColor.Slate, PdfFontStyle.Bold);

            pdf.CursorY = startY + cardH + 16f;
        }

        private static void DrawKeyValue(PdfWriter pdf, float x, float yBaseline, string label, string value)
        {
            pdf.DrawText(label, x, yBaseline, 8.5f, PdfColor.MutedText, PdfFontStyle.Bold);
            float labelW = PdfWriter.MeasureTextWidth(label, 8.5f, PdfFontStyle.Bold) + 5f;
            pdf.DrawText(value ?? "-", x + labelW, yBaseline, 8.5f, PdfColor.Black, PdfFontStyle.Regular);
        }

        private static void DrawImprovementAreasSection(PdfWriter pdf, SessionReportData data)
        {
            DrawSectionHeading(pdf, "AREAS FOR IMPROVEMENT & COACHING CUES");

            if (data.improvementAreas.Count == 0)
            {
                pdf.EnsureSpace(54f);
                pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, pdf.CursorY, PdfWriter.ContentWidth, 46f, 6f, PdfColor.AmberTint, PdfColor.Amber, 0.75f);
                pdf.DrawWrappedText(
                    string.IsNullOrEmpty(data.stageDetectionSummary)
                        ? "Insufficient biomechanical data to generate improvement cues. Record or load a full motion clip."
                        : data.stageDetectionSummary,
                    PdfWriter.MarginLeft + 12f,
                    pdf.CursorY + 10f,
                    PdfWriter.ContentWidth - 24f,
                    9.5f,
                    13f,
                    PdfColor.Slate);
                pdf.CursorY += 56f;
                return;
            }

            // Show all NeedsWork & Watch items in full detail; cap Good items to top 2 strengths to keep Page 1 focused
            int goodShown = 0;
            foreach (var area in data.improvementAreas)
            {
                if (area.severity == ImprovementSeverity.Good)
                {
                    if (goodShown >= 2 && (data.needsWorkCount + data.watchCount) > 0) continue;
                    goodShown++;
                }

                List<string> recLines = PdfWriter.WrapText(area.recommendation, PdfWriter.ContentWidth - 24f, 9f, PdfFontStyle.Regular);
                float cardH = 44f + Math.Max(1, recLines.Count) * 12.5f;

                pdf.EnsureSpace(cardH + 8f);

                GetSeverityStyle(area.severity, out string badgeText, out PdfColor fg, out PdfColor bg, out PdfColor border);

                float y0 = pdf.CursorY;
                pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, y0, PdfWriter.ContentWidth, cardH, 6f, bg, border, 0.75f);

                pdf.DrawBadge(badgeText, PdfWriter.MarginLeft + 10f, y0 + 9f, 7.5f, PdfColor.White, fg, out float badgeW);
                pdf.DrawText($"{area.category}: {area.title}", PdfWriter.MarginLeft + 18f + badgeW, y0 + 19f, 10.5f, PdfColor.Black, PdfFontStyle.Bold);

                string metricsRight = $"{area.measuredText}  vs  {area.targetText}  ({area.deltaText})";
                pdf.DrawTextRightAligned(metricsRight, PdfWriter.MarginLeft + PdfWriter.ContentWidth - 10f, y0 + 19f, 8.5f, PdfColor.Slate, PdfFontStyle.Bold);

                pdf.DrawWrappedText(area.recommendation, PdfWriter.MarginLeft + 12f, y0 + 32f, PdfWriter.ContentWidth - 24f, 9f, 12.5f, PdfColor.Slate, PdfFontStyle.Regular);

                pdf.CursorY = y0 + cardH + 8f;
            }

            pdf.CursorY += 6f;
        }

        private static void DrawStageBreakdownSection(PdfWriter pdf, SessionReportData data)
        {
            if (data.stageSummaries == null || data.stageSummaries.Count == 0) return;

            pdf.EnsureSpace(110f);
            DrawSectionHeading(pdf, "MOTION STAGE TIMELINE");

            float[] colX = { PdfWriter.MarginLeft + 8f, PdfWriter.MarginLeft + 150f, PdfWriter.MarginLeft + 275f, PdfWriter.MarginLeft + 380f, PdfWriter.MarginLeft + 455f };
            DrawTableHeader(pdf, new[] { "Stage", "Frames", "Time Window", "Duration", "Coach" }, colX);

            for (int i = 0; i < data.stageSummaries.Count; i++)
            {
                var row = data.stageSummaries[i];
                pdf.EnsureSpace(22f);
                float y = pdf.CursorY;
                if (i % 2 == 1)
                {
                    pdf.FillRect(PdfWriter.MarginLeft, y, PdfWriter.ContentWidth, 20f, PdfColor.LightBg);
                }
                float baseY = y + 13.5f;
                pdf.DrawText(row.stageName, colX[0], baseY, 8.5f, PdfColor.Black, PdfFontStyle.Bold);
                pdf.DrawText(row.frameRange, colX[1], baseY, 8.5f, PdfColor.Slate);
                pdf.DrawText(row.timeRange, colX[2], baseY, 8.5f, PdfColor.Slate);
                pdf.DrawText(row.durationText, colX[3], baseY, 8.5f, PdfColor.Black, PdfFontStyle.Bold);
                pdf.DrawText(row.coachDurationText, colX[4], baseY, 8.5f, PdfColor.MutedText);
                pdf.CursorY += 20f;
            }

            pdf.CursorY += 14f;
        }

        private static void DrawDetailedMetricsTable(PdfWriter pdf, SessionReportData data)
        {
            if (data.metricRows == null || data.metricRows.Count == 0) return;

            pdf.EnsureSpace(80f);
            DrawSectionHeading(pdf, "BIOMECHANICAL METRIC COMPARISON");

            float[] colX = { PdfWriter.MarginLeft + 8f, PdfWriter.MarginLeft + 108f, PdfWriter.MarginLeft + 258f, PdfWriter.MarginLeft + 332f, PdfWriter.MarginLeft + 422f, PdfWriter.MarginLeft + 474f };
            DrawTableHeader(pdf, new[] { "Category", "Metric", "Trainee", "Reference", "Delta", "Status" }, colX);

            for (int i = 0; i < data.metricRows.Count; i++)
            {
                var row = data.metricRows[i];
                if (pdf.EnsureSpace(22f))
                {
                    DrawTableHeader(pdf, new[] { "Category", "Metric", "Trainee", "Reference", "Delta", "Status" }, colX);
                }

                float y = pdf.CursorY;
                if (i % 2 == 1)
                {
                    pdf.FillRect(PdfWriter.MarginLeft, y, PdfWriter.ContentWidth, 20f, PdfColor.LightBg);
                }

                float baseY = y + 13.5f;
                pdf.DrawText(Truncate(row.stageName, 16), colX[0], baseY, 8f, PdfColor.MutedText, PdfFontStyle.Bold);
                pdf.DrawText(Truncate(row.metricName, 26), colX[1], baseY, 8.5f, PdfColor.Black);
                pdf.DrawText(row.traineeValue, colX[2], baseY, 8.5f, PdfColor.Black, PdfFontStyle.Bold);
                pdf.DrawText(Truncate(row.referenceValue, 18), colX[3], baseY, 8f, PdfColor.Slate);
                pdf.DrawText(row.deltaText, colX[4], baseY, 8f, PdfColor.Slate);

                GetSeverityStyle(row.status, out string statusLabel, out PdfColor fg, out _, out _);
                pdf.DrawText(statusLabel, colX[5], baseY, 7.5f, fg, PdfFontStyle.Bold);

                pdf.CursorY += 20f;
            }

            pdf.CursorY += 14f;
        }

        private static void DrawKeyPosesSection(PdfWriter pdf, SessionReportData data)
        {
            if (data.keyPoses == null || data.keyPoses.Count == 0) return;

            pdf.EnsureSpace(70f);
            DrawSectionHeading(pdf, "TAGGED KEY POSES");

            float[] colX = { PdfWriter.MarginLeft + 8f, PdfWriter.MarginLeft + 155f, PdfWriter.MarginLeft + 235f, PdfWriter.MarginLeft + 295f };
            DrawTableHeader(pdf, new[] { "Key Pose", "Stage", "Frame / Time", "Description" }, colX);

            for (int i = 0; i < data.keyPoses.Count; i++)
            {
                var kp = data.keyPoses[i];
                pdf.EnsureSpace(22f);
                float y = pdf.CursorY;
                if (i % 2 == 1) pdf.FillRect(PdfWriter.MarginLeft, y, PdfWriter.ContentWidth, 20f, PdfColor.LightBg);

                float baseY = y + 13.5f;
                pdf.DrawText(Truncate(kp.name, 24), colX[0], baseY, 8.5f, PdfColor.Black, PdfFontStyle.Bold);
                pdf.DrawText(Truncate(kp.stageType, 14), colX[1], baseY, 8f, PdfColor.Slate);
                pdf.DrawText($"F{kp.frameIndex} ({kp.timeStamp:F2}s)", colX[2], baseY, 8f, PdfColor.Slate);
                pdf.DrawText(Truncate(kp.description, 42), colX[3], baseY, 8f, PdfColor.MutedText);
                pdf.CursorY += 20f;
            }

            pdf.CursorY += 14f;
        }

        private static void DrawAnnotationsSection(PdfWriter pdf, SessionReportData data)
        {
            if (data.annotations == null || data.annotations.Count == 0) return;

            pdf.EnsureSpace(70f);
            DrawSectionHeading(pdf, "COACH 3D SPATIAL ANNOTATIONS");

            foreach (var ann in data.annotations)
            {
                string body = string.IsNullOrWhiteSpace(ann.comment) ? "(No comment text)" : ann.comment;
                List<string> lines = PdfWriter.WrapText(body, PdfWriter.ContentWidth - 24f, 8.5f);
                float cardH = 30f + Math.Max(1, lines.Count) * 12f;

                pdf.EnsureSpace(cardH + 6f);
                float y0 = pdf.CursorY;
                pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, y0, PdfWriter.ContentWidth, cardH, 5f, PdfColor.LightBg, PdfColor.CardBorder, 0.75f);

                string header = $"#{ann.tagId}  {ann.title}  ({ann.bodyPart})";
                pdf.DrawText(header, PdfWriter.MarginLeft + 10f, y0 + 15f, 9f, PdfColor.Black, PdfFontStyle.Bold);
                pdf.DrawTextRightAligned($"Frame {ann.frameIndex} ({ann.timeStamp:F2}s)  |  By {ann.author}", PdfWriter.MarginLeft + PdfWriter.ContentWidth - 10f, y0 + 15f, 8f, PdfColor.MutedText);

                pdf.DrawWrappedText(body, PdfWriter.MarginLeft + 10f, y0 + 23f, PdfWriter.ContentWidth - 20f, 8.5f, 12f, PdfColor.Slate);
                pdf.CursorY = y0 + cardH + 6f;
            }

            pdf.CursorY += 10f;
        }

        private static void DrawSnapshotSection(PdfWriter pdf, byte[] rgbBytes, int width, int height)
        {
            float maxDrawW = PdfWriter.ContentWidth - 20f;
            float aspect = (float)height / Math.Max(1, width);
            float drawW = maxDrawW;
            float drawH = Mathf.Min(220f, drawW * aspect);
            if (drawH > 0f && aspect > 0f)
            {
                drawW = drawH / aspect;
            }

            pdf.EnsureSpace(drawH + 46f);
            DrawSectionHeading(pdf, "SESSION VIEWPORT SNAPSHOT");

            float cardH = drawH + 16f;
            pdf.FillAndStrokeRoundedRect(PdfWriter.MarginLeft, pdf.CursorY, PdfWriter.ContentWidth, cardH, 6f, PdfColor.LightBg, PdfColor.CardBorder, 0.75f);
            float imgX = PdfWriter.MarginLeft + (PdfWriter.ContentWidth - drawW) * 0.5f;
            pdf.DrawRgbImage(rgbBytes, width, height, imgX, pdf.CursorY + 8f, drawW, drawH);
            pdf.CursorY += cardH + 12f;
        }

        private static void DrawSectionHeading(PdfWriter pdf, string title)
        {
            pdf.EnsureSpace(28f);
            pdf.DrawText(title, PdfWriter.MarginLeft, pdf.CursorY + 11f, 10f, PdfColor.Navy, PdfFontStyle.Bold);
            pdf.DrawLine(PdfWriter.MarginLeft, pdf.CursorY + 16f, PdfWriter.MarginLeft + PdfWriter.ContentWidth, pdf.CursorY + 16f, PdfColor.Blue, 1.2f);
            pdf.CursorY += 24f;
        }

        private static void DrawTableHeader(PdfWriter pdf, string[] headers, float[] colX)
        {
            pdf.FillRect(PdfWriter.MarginLeft, pdf.CursorY, PdfWriter.ContentWidth, 20f, PdfColor.Navy);
            float baseY = pdf.CursorY + 13.5f;
            for (int i = 0; i < headers.Length && i < colX.Length; i++)
            {
                pdf.DrawText(headers[i], colX[i], baseY, 8f, PdfColor.White, PdfFontStyle.Bold);
            }
            pdf.CursorY += 20f;
        }

        private static void GetSeverityStyle(ImprovementSeverity sev, out string label, out PdfColor fg, out PdfColor bg, out PdfColor border)
        {
            switch (sev)
            {
                case ImprovementSeverity.NeedsWork:
                    label = "NEEDS WORK";
                    fg = PdfColor.Red;
                    bg = PdfColor.RedTint;
                    border = new PdfColor(0.95f, 0.75f, 0.75f);
                    break;
                case ImprovementSeverity.Watch:
                    label = "WATCH";
                    fg = PdfColor.Amber;
                    bg = PdfColor.AmberTint;
                    border = new PdfColor(0.96f, 0.85f, 0.60f);
                    break;
                default:
                    label = "ON TARGET";
                    fg = PdfColor.Green;
                    bg = PdfColor.GreenTint;
                    border = new PdfColor(0.72f, 0.90f, 0.78f);
                    break;
            }
        }

        private static string Truncate(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return "-";
            if (text.Length <= maxLen) return text;
            return text.Substring(0, Math.Max(1, maxLen - 3)) + "...";
        }

        private static string SanitizeFileToken(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string s = raw.Trim().Replace(' ', '_');
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                s = s.Replace(c, '_');
            }
            return string.IsNullOrEmpty(s) ? fallback : s;
        }
    }
}
