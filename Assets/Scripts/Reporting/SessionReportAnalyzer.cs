using System;
using System.Collections.Generic;
using UnityEngine;
using LeSoCo.PoseAssess;
using LeSoCo.Serialization;

namespace LeSoCo.Reporting
{
    public enum ImprovementSeverity
    {
        NeedsWork = 0,
        Watch = 1,
        Good = 2
    }

    [Serializable]
    public class ImprovementArea
    {
        public ImprovementSeverity severity;
        public string category;
        public string title;
        public string measuredText;
        public string targetText;
        public string deltaText;
        public string recommendation;
    }

    [Serializable]
    public class MetricComparisonRow
    {
        public string stageName;
        public string metricName;
        public string traineeValue;
        public string referenceValue;
        public string deltaText;
        public ImprovementSeverity status;
    }

    [Serializable]
    public class StageSummaryRow
    {
        public string stageName;
        public string frameRange;
        public string timeRange;
        public string durationText;
        public string coachDurationText;
        public string summaryNote;
    }

    [Serializable]
    public class KeyPoseSummaryItem
    {
        public int poseId;
        public string name;
        public string stageType;
        public int frameIndex;
        public float timeStamp;
        public string description;
    }

    [Serializable]
    public class AnnotationSummaryItem
    {
        public int tagId;
        public int frameIndex;
        public float timeStamp;
        public string bodyPart;
        public string title;
        public string comment;
        public string author;
        public int drawingCount;
    }

    [Serializable]
    public class SessionReportData
    {
        public string reportGeneratedAt;
        public string sessionTitle;
        public string athleteName;
        public string coachName;
        public string trialName;
        public string sessionDate;
        public float fps;
        public int frameCount;
        public float durationSeconds;
        public string kickingLeg;
        public string intendedZone;
        public string outcomeResult;
        public bool hasCoachReference;
        public bool hasKickStagesDetected;
        public string stageDetectionSummary;

        public int overallScore; // 0..100
        public int needsWorkCount;
        public int watchCount;
        public int goodCount;

        public List<ImprovementArea> improvementAreas = new List<ImprovementArea>();
        public List<StageSummaryRow> stageSummaries = new List<StageSummaryRow>();
        public List<MetricComparisonRow> metricRows = new List<MetricComparisonRow>();
        public List<KeyPoseSummaryItem> keyPoses = new List<KeyPoseSummaryItem>();
        public List<AnnotationSummaryItem> annotations = new List<AnnotationSummaryItem>();
    }

    /// <summary>
    /// Analyzes a motion capture session (Trainee clip/frames, optional Coach reference,
    /// live posture metrics, key poses, and spatial annotations) to identify concrete
    /// areas for coaching improvement.
    /// </summary>
    public static class SessionReportAnalyzer
    {
        public static SessionReportData AnalyzeSession(
            LeSoCoClip traineeClip,
            LeSoCoClip coachClip,
            IReadOnlyList<KinematicRingBuffer.FrameData> fallbackTraineeFrames = null,
            IReadOnlyList<KinematicRingBuffer.FrameData> fallbackCoachFrames = null,
            float liveCoachShoulder = 0f,
            float liveTraineeShoulder = 0f,
            float liveCoachArm = 0f,
            float liveTraineeArm = 0f,
            bool hasLivePosture = false)
        {
            var report = new SessionReportData
            {
                reportGeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            List<KinematicRingBuffer.FrameData> traineeFrames = ExtractFrames(traineeClip, fallbackTraineeFrames);
            List<KinematicRingBuffer.FrameData> coachFrames = ExtractFrames(coachClip, fallbackCoachFrames);

            // If only a coach clip was loaded and no trainee clip exists, analyze the loaded clip as the primary subject
            bool analyzingCoachOnly = (traineeFrames == null || traineeFrames.Count == 0) && (coachFrames != null && coachFrames.Count > 0);
            if (analyzingCoachOnly)
            {
                traineeFrames = coachFrames;
                traineeClip = coachClip;
                coachFrames = null;
                coachClip = null;
            }

            report.hasCoachReference = coachFrames != null && coachFrames.Count > 1;

            PopulateMetadata(report, traineeClip, coachClip, traineeFrames);

            KickStageDetectionResult traineeStages = null;
            KickStageDetectionResult coachStages = null;

            if (traineeFrames != null && traineeFrames.Count >= 10)
            {
                traineeStages = KickStageDetector.DetectStages(traineeFrames, report.fps, KickLegPreference.AutoDetect);
                report.hasKickStagesDetected = traineeStages != null && traineeStages.success;
                report.stageDetectionSummary = traineeStages != null ? traineeStages.statusMessage : "Stage detection unavailable.";
                if (traineeStages != null && string.IsNullOrEmpty(report.kickingLeg))
                {
                    report.kickingLeg = traineeStages.identifiedKickingLeg == KickLegPreference.LeftLeg ? "L" : "R";
                }
            }
            else
            {
                report.hasKickStagesDetected = false;
                report.stageDetectionSummary = traineeFrames == null || traineeFrames.Count == 0
                    ? "No motion frames recorded in this session."
                    : $"Insufficient frames ({traineeFrames.Count}) for full kick-stage decomposition (minimum 10 required).";
            }

            if (report.hasCoachReference && coachFrames.Count >= 10)
            {
                coachStages = KickStageDetector.DetectStages(coachFrames, report.fps, KickLegPreference.AutoDetect);
            }

            if (report.hasKickStagesDetected)
            {
                BuildStageSummaries(report, traineeStages, coachStages);
                EvaluateKickMetrics(report, traineeStages, coachStages);
            }

            if (hasLivePosture)
            {
                EvaluatePostureMetrics(report, liveCoachShoulder, liveTraineeShoulder, liveCoachArm, liveTraineeArm);
            }

            ExtractKeyPoses(report, traineeClip, traineeStages);
            ExtractAnnotations(report, traineeClip, coachClip);

            // Sort improvement areas: NeedsWork -> Watch -> Good
            report.improvementAreas.Sort((a, b) => a.severity.CompareTo(b.severity));

            ComputeScoreAndCounts(report);

            return report;
        }

        private static List<KinematicRingBuffer.FrameData> ExtractFrames(
            LeSoCoClip clip,
            IReadOnlyList<KinematicRingBuffer.FrameData> fallback)
        {
            if (clip != null && clip.HasMotionFrames(0))
            {
                var unpacked = clip.ToRuntimeFrames(useRaw: false);
                if (unpacked != null && unpacked.Count > 0) return unpacked;
            }

            if (fallback != null && fallback.Count > 0)
            {
                var list = new List<KinematicRingBuffer.FrameData>(fallback.Count);
                for (int i = 0; i < fallback.Count; i++)
                {
                    if (fallback[i] != null) list.Add(fallback[i]);
                }
                return list;
            }

            return new List<KinematicRingBuffer.FrameData>();
        }

        private static void PopulateMetadata(
            SessionReportData report,
            LeSoCoClip primaryClip,
            LeSoCoClip coachClip,
            List<KinematicRingBuffer.FrameData> primaryFrames)
        {
            ClipMetadata meta = primaryClip != null ? primaryClip.metadata : null;
            TrialSaveMetadata trial = meta != null ? meta.trialMetadata : null;

            report.sessionTitle = !string.IsNullOrWhiteSpace(meta?.title) ? meta.title : "Motion Capture Session";
            report.athleteName = !string.IsNullOrWhiteSpace(meta?.athleteName) ? meta.athleteName : "Athlete";
            report.coachName = !string.IsNullOrWhiteSpace(coachClip?.metadata?.athleteName)
                ? coachClip.metadata.athleteName
                : (!string.IsNullOrWhiteSpace(meta?.coachName) ? meta.coachName : "Coach");
            report.trialName = !string.IsNullOrWhiteSpace(trial?.trialName) ? trial.trialName : "-";
            report.sessionDate = !string.IsNullOrWhiteSpace(meta?.dateRecorded) ? meta.dateRecorded : DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            report.fps = (meta != null && meta.fps > 1f) ? meta.fps : 60f;
            report.frameCount = primaryFrames != null && primaryFrames.Count > 0
                ? primaryFrames.Count
                : (primaryClip != null ? primaryClip.frameCount : 0);
            report.durationSeconds = report.frameCount > 0 ? report.frameCount / report.fps : (meta != null ? meta.durationSeconds : 0f);
            report.kickingLeg = !string.IsNullOrWhiteSpace(trial?.kickingFoot) ? trial.kickingFoot : "";
            report.intendedZone = !string.IsNullOrWhiteSpace(trial?.intendedZone) ? trial.intendedZone : "-";
            report.outcomeResult = !string.IsNullOrWhiteSpace(trial?.outcomeResult) ? trial.outcomeResult : "-";
        }

        private static void BuildStageSummaries(
            SessionReportData report,
            KickStageDetectionResult trainee,
            KickStageDetectionResult coach)
        {
            var traineeStages = new[] { trainee.runUp, trainee.preparation, trainee.ballContact, trainee.followThrough };
            var coachStages = coach != null && coach.success
                ? new[] { coach.runUp, coach.preparation, coach.ballContact, coach.followThrough }
                : null;

            for (int i = 0; i < traineeStages.Length; i++)
            {
                StageMetrics t = traineeStages[i];
                if (t == null) continue;
                StageMetrics c = (coachStages != null && i < coachStages.Length) ? coachStages[i] : null;

                report.stageSummaries.Add(new StageSummaryRow
                {
                    stageName = string.IsNullOrEmpty(t.stageName) ? t.stage.ToString() : t.stageName,
                    frameRange = $"F{t.startFrame}-F{t.endFrame} (Key: F{t.keyFrame})",
                    timeRange = $"{t.startTime:F2}s - {t.endTime:F2}s",
                    durationText = $"{t.durationSeconds:F2}s",
                    coachDurationText = c != null ? $"{c.durationSeconds:F2}s" : "-",
                    summaryNote = t.description ?? ""
                });
            }
        }

        private static void EvaluateKickMetrics(
            SessionReportData report,
            KickStageDetectionResult trainee,
            KickStageDetectionResult coach)
        {
            bool hasCoach = coach != null && coach.success;

            // 1. Run-Up: Approach Speed (m/s)
            if (trainee.runUp != null)
            {
                float tSpeed = trainee.runUp.approachSpeedMs;
                float cSpeed = hasCoach && coach.runUp != null ? coach.runUp.approachSpeedMs : 0f;
                EvaluateHigherBetterOrMatch(
                    report,
                    "Run-Up",
                    "Approach Speed",
                    tSpeed,
                    hasCoach ? cSpeed : 2.5f,
                    hasCoach,
                    "m/s",
                    warnTolRatio: 0.18f,
                    failTolRatio: 0.35f,
                    lowCue: "Increase approach tempo during the run-up to build linear momentum into the plant step.",
                    highCue: "Approach speed is noticeably faster than reference; ensure controlled deceleration on plant.",
                    goodCue: "Approach speed provides solid momentum into the preparation phase.");
            }

            // 2. Preparation: Plant Foot Stability (%)
            if (trainee.preparation != null)
            {
                float tStab = trainee.preparation.plantFootStabilityScore;
                float cStab = hasCoach && coach.preparation != null ? coach.preparation.plantFootStabilityScore : 82f;
                EvaluateMinimumThreshold(
                    report,
                    "Preparation",
                    "Plant Foot Stability",
                    tStab,
                    hasCoach ? Mathf.Min(cStab, 85f) : 78f,
                    hasCoach,
                    "%",
                    warnDelta: 10f,
                    failDelta: 22f,
                    lowCue: "Anchor the non-kicking plant foot firmly 15-20 cm beside the ball with a slight knee bend to prevent lateral slip.",
                    goodCue: "Plant foot remains stable and well-anchored through wind-up.");

                // 3. Preparation: Max Kicking Knee Flexion (deg)
                float tKneeFlex = trainee.preparation.maxKickingKneeFlexionDeg;
                float cKneeFlex = hasCoach && coach.preparation != null ? coach.preparation.maxKickingKneeFlexionDeg : 75f;
                EvaluateMinimumThreshold(
                    report,
                    "Preparation",
                    "Kicking Knee Cocking (Flexion)",
                    tKneeFlex,
                    hasCoach ? cKneeFlex : 65f,
                    hasCoach,
                    "deg",
                    warnDelta: 12f,
                    failDelta: 25f,
                    lowCue: "Increase heel-to-glute knee flexion during backswing to load the quadriceps for a faster whip.",
                    goodCue: "Strong knee flexion coil during the preparation backswing.");

                // 4. Preparation: Trunk Counter-Rotation (deg)
                float tTrunk = trainee.preparation.trunkCounterRotationDeg;
                float cTrunk = hasCoach && coach.preparation != null ? coach.preparation.trunkCounterRotationDeg : 22f;
                EvaluateMinimumThreshold(
                    report,
                    "Preparation",
                    "Trunk Counter-Rotation",
                    tTrunk,
                    hasCoach ? cTrunk : 18f,
                    hasCoach,
                    "deg",
                    warnDelta: 6f,
                    failDelta: 12f,
                    lowCue: "Rotate upper torso away from the kicking hip during wind-up to store elastic rotational torque.",
                    goodCue: "Effective torso-pelvis separation creates rotational power.");

                // 5. Preparation: Balance Arm Abduction (deg)
                float tArmAbd = trainee.preparation.balanceArmAbductionDeg;
                float cArmAbd = hasCoach && coach.preparation != null ? coach.preparation.balanceArmAbductionDeg : 45f;
                EvaluateMinimumThreshold(
                    report,
                    "Preparation",
                    "Balance Arm Abduction",
                    tArmAbd,
                    hasCoach ? cArmAbd : 35f,
                    hasCoach,
                    "deg",
                    warnDelta: 12f,
                    failDelta: 22f,
                    lowCue: "Extend the non-kicking arm outward (35-65 deg) to counter-balance hip rotation and stabilize posture.",
                    goodCue: "Non-kicking arm provides effective lateral counterbalance.");
            }

            // 6. Ball Contact: Contact Foot Velocity (m/s)
            if (trainee.ballContact != null)
            {
                float tFootVel = trainee.ballContact.contactFootVelocityMs;
                float cFootVel = hasCoach && coach.ballContact != null ? coach.ballContact.contactFootVelocityMs : 12.0f;
                EvaluateMinimumThreshold(
                    report,
                    "Ball Contact",
                    "Contact Foot Velocity",
                    tFootVel,
                    hasCoach ? cFootVel : 10.5f,
                    hasCoach,
                    "m/s",
                    warnDelta: hasCoach ? Mathf.Max(1.2f, cFootVel * 0.12f) : 1.5f,
                    failDelta: hasCoach ? Mathf.Max(2.5f, cFootVel * 0.25f) : 3.0f,
                    lowCue: "Accelerate the shank through impact by snapping the knee from flexed wind-up into ball contact.",
                    goodCue: "High foot speed at impact transfers strong kinetic energy to the ball.");

                // 7. Ball Contact: Knee Angular Velocity (deg/s)
                float tAngVel = trainee.ballContact.kneeAngularVelocityDegPerSec;
                float cAngVel = hasCoach && coach.ballContact != null ? coach.ballContact.kneeAngularVelocityDegPerSec : 550f;
                EvaluateMinimumThreshold(
                    report,
                    "Ball Contact",
                    "Knee Extension Angular Velocity",
                    tAngVel,
                    hasCoach ? cAngVel : 450f,
                    hasCoach,
                    "deg/s",
                    warnDelta: hasCoach ? Mathf.Max(75f, cAngVel * 0.15f) : 80f,
                    failDelta: hasCoach ? Mathf.Max(150f, cAngVel * 0.30f) : 160f,
                    lowCue: "Delay knee extension until the thigh swings forward so the lower leg whips explosively into contact.",
                    goodCue: "Crisp proximal-to-distal knee snap at ball contact.");
            }

            // 8. Follow-Through: Pelvic Rotation (deg) & Apex Height (m)
            if (trainee.followThrough != null)
            {
                float tPelvic = trainee.followThrough.pelvicRotationDeg;
                float cPelvic = hasCoach && coach.followThrough != null ? coach.followThrough.pelvicRotationDeg : 32f;
                EvaluateMinimumThreshold(
                    report,
                    "Follow-Through",
                    "Pelvic Follow-Through Rotation",
                    tPelvic,
                    hasCoach ? cPelvic : 25f,
                    hasCoach,
                    "deg",
                    warnDelta: 8f,
                    failDelta: 15f,
                    lowCue: "Allow the hips to rotate fully through the target line after impact instead of stopping the swing early.",
                    goodCue: "Full pelvic rotation through the follow-through.");

                float tApex = trainee.followThrough.followThroughApexHeightMeters;
                float cApex = hasCoach && coach.followThrough != null ? coach.followThrough.followThroughApexHeightMeters : 0.45f;
                EvaluateMinimumThreshold(
                    report,
                    "Follow-Through",
                    "Follow-Through Foot Apex Height",
                    tApex,
                    hasCoach ? cApex : 0.35f,
                    hasCoach,
                    "m",
                    warnDelta: 0.08f,
                    failDelta: 0.16f,
                    lowCue: "Finish the swing high and forward toward the target to avoid chopping down on the ball.",
                    goodCue: "Follow-through arc reaches a clean deceleration apex.");
            }
        }

        private static void EvaluatePostureMetrics(
            SessionReportData report,
            float coachShoulder,
            float traineeShoulder,
            float coachArm,
            float traineeArm)
        {
            float shoulderDelta = traineeShoulder - coachShoulder;
            float absShoulder = Mathf.Abs(shoulderDelta);
            ImprovementSeverity shoulderSev = absShoulder > 20f
                ? ImprovementSeverity.NeedsWork
                : (absShoulder > 10f ? ImprovementSeverity.Watch : ImprovementSeverity.Good);

            string shoulderRec = shoulderSev == ImprovementSeverity.Good
                ? "Shoulder orientation aligns cleanly with the coach reference."
                : "Adjust torso/shoulder orientation relative to the target line to match the coach's shielding alignment.";

            AddEvaluation(
                report,
                "Upper-Body Posture",
                "Shoulder Orientation",
                $"{traineeShoulder:F1} deg",
                $"{coachShoulder:F1} deg (Coach)",
                $"{(shoulderDelta >= 0 ? "+" : "")}{shoulderDelta:F1} deg",
                shoulderSev,
                shoulderRec);

            float armDelta = traineeArm - coachArm;
            float absArm = Mathf.Abs(armDelta);
            ImprovementSeverity armSev = absArm > 20f
                ? ImprovementSeverity.NeedsWork
                : (absArm > 10f ? ImprovementSeverity.Watch : ImprovementSeverity.Good);

            string armRec = armSev == ImprovementSeverity.Good
                ? "Shielding/balance arm elevation matches the coach reference."
                : (armDelta < 0f
                    ? "Raise the balance/shielding arm higher to maintain upper-body stability and protection."
                    : "Lower the raised arm slightly to avoid unnecessary upper-body tension.");

            AddEvaluation(
                report,
                "Upper-Body Posture",
                "Arm Elevation",
                $"{traineeArm:F1} deg",
                $"{coachArm:F1} deg (Coach)",
                $"{(armDelta >= 0 ? "+" : "")}{armDelta:F1} deg",
                armSev,
                armRec);
        }

        private static void EvaluateMinimumThreshold(
            SessionReportData report,
            string category,
            string metricName,
            float actual,
            float target,
            bool isCoachRef,
            string unit,
            float warnDelta,
            float failDelta,
            string lowCue,
            string goodCue)
        {
            float deficit = target - actual;
            ImprovementSeverity sev;
            string rec;

            if (deficit >= failDelta)
            {
                sev = ImprovementSeverity.NeedsWork;
                rec = lowCue;
            }
            else if (deficit >= warnDelta)
            {
                sev = ImprovementSeverity.Watch;
                rec = lowCue;
            }
            else
            {
                sev = ImprovementSeverity.Good;
                rec = goodCue;
            }

            float diff = actual - target;
            string sign = diff >= 0f ? "+" : "";
            string targetLabel = isCoachRef ? $"{target:F1} {unit} (Coach)" : $"{target:F1} {unit} (Target)";

            AddEvaluation(
                report,
                category,
                metricName,
                $"{actual:F1} {unit}",
                targetLabel,
                $"{sign}{diff:F1} {unit}",
                sev,
                rec);
        }

        private static void EvaluateHigherBetterOrMatch(
            SessionReportData report,
            string category,
            string metricName,
            float actual,
            float target,
            bool isCoachRef,
            string unit,
            float warnTolRatio,
            float failTolRatio,
            string lowCue,
            string highCue,
            string goodCue)
        {
            float safeTarget = Mathf.Max(0.1f, target);
            float diff = actual - safeTarget;
            float ratio = Mathf.Abs(diff) / safeTarget;

            ImprovementSeverity sev;
            string rec;

            if (diff < 0f)
            {
                if (ratio >= failTolRatio) { sev = ImprovementSeverity.NeedsWork; rec = lowCue; }
                else if (ratio >= warnTolRatio) { sev = ImprovementSeverity.Watch; rec = lowCue; }
                else { sev = ImprovementSeverity.Good; rec = goodCue; }
            }
            else
            {
                if (isCoachRef && ratio >= failTolRatio * 1.4f) { sev = ImprovementSeverity.Watch; rec = highCue; }
                else { sev = ImprovementSeverity.Good; rec = goodCue; }
            }

            string sign = diff >= 0f ? "+" : "";
            string targetLabel = isCoachRef ? $"{target:F2} {unit} (Coach)" : $"{target:F2} {unit} (Target)";

            AddEvaluation(
                report,
                category,
                metricName,
                $"{actual:F2} {unit}",
                targetLabel,
                $"{sign}{diff:F2} {unit}",
                sev,
                rec);
        }

        private static void AddEvaluation(
            SessionReportData report,
            string category,
            string metricName,
            string measuredText,
            string targetText,
            string deltaText,
            ImprovementSeverity severity,
            string recommendation)
        {
            report.metricRows.Add(new MetricComparisonRow
            {
                stageName = category,
                metricName = metricName,
                traineeValue = measuredText,
                referenceValue = targetText,
                deltaText = deltaText,
                status = severity
            });

            report.improvementAreas.Add(new ImprovementArea
            {
                severity = severity,
                category = category,
                title = metricName,
                measuredText = measuredText,
                targetText = targetText,
                deltaText = deltaText,
                recommendation = recommendation
            });
        }

        private static void ExtractKeyPoses(
            SessionReportData report,
            LeSoCoClip clip,
            KickStageDetectionResult stages)
        {
            if (clip != null && clip.keyPoses != null && clip.keyPoses.Count > 0)
            {
                foreach (var kp in clip.keyPoses)
                {
                    if (kp == null) continue;
                    report.keyPoses.Add(new KeyPoseSummaryItem
                    {
                        poseId = kp.poseID,
                        name = kp.name,
                        stageType = kp.stageType,
                        frameIndex = kp.frameIndex,
                        timeStamp = kp.timeStamp,
                        description = kp.description ?? ""
                    });
                }
                return;
            }

            if (stages != null && stages.success)
            {
                var stageArr = new[] { stages.runUp, stages.preparation, stages.ballContact, stages.followThrough };
                int poseId = 1;
                foreach (var st in stageArr)
                {
                    if (st == null || st.stage == KickStage.None) continue;
                    var kp = st.ToKeyPoseData(poseId++);
                    report.keyPoses.Add(new KeyPoseSummaryItem
                    {
                        poseId = kp.poseID,
                        name = kp.name,
                        stageType = kp.stageType,
                        frameIndex = kp.frameIndex,
                        timeStamp = kp.timeStamp,
                        description = kp.description ?? ""
                    });
                }
            }
        }

        private static void ExtractAnnotations(
            SessionReportData report,
            LeSoCoClip traineeClip,
            LeSoCoClip coachClip)
        {
            void AppendFromClip(LeSoCoClip clip, string fallbackAuthor)
            {
                if (clip == null || clip.annotations == null) return;
                foreach (var ann in clip.annotations)
                {
                    if (ann == null) continue;
                    report.annotations.Add(new AnnotationSummaryItem
                    {
                        tagId = ann.tagID,
                        frameIndex = ann.frameIndex,
                        timeStamp = ann.timeStamp,
                        bodyPart = !string.IsNullOrWhiteSpace(ann.bodyPartName)
                            ? ann.bodyPartName
                            : (!string.IsNullOrWhiteSpace(ann.attachedBoneName) ? ann.attachedBoneName : "General"),
                        title = !string.IsNullOrWhiteSpace(ann.title) ? ann.title : "Coaching Note",
                        comment = ann.commentText ?? "",
                        author = !string.IsNullOrWhiteSpace(ann.author) ? ann.author : fallbackAuthor,
                        drawingCount = ann.elements != null ? ann.elements.Count : 0
                    });
                }
            }

            AppendFromClip(traineeClip, "Coach");
            if (coachClip != null && coachClip != traineeClip)
            {
                AppendFromClip(coachClip, "Coach");
            }
        }

        private static void ComputeScoreAndCounts(SessionReportData report)
        {
            int needsWork = 0;
            int watch = 0;
            int good = 0;
            int totalPoints = 0;

            foreach (var item in report.improvementAreas)
            {
                switch (item.severity)
                {
                    case ImprovementSeverity.NeedsWork:
                        needsWork++;
                        totalPoints += 40;
                        break;
                    case ImprovementSeverity.Watch:
                        watch++;
                        totalPoints += 75;
                        break;
                    case ImprovementSeverity.Good:
                        good++;
                        totalPoints += 100;
                        break;
                }
            }

            report.needsWorkCount = needsWork;
            report.watchCount = watch;
            report.goodCount = good;

            int count = report.improvementAreas.Count;
            report.overallScore = count > 0 ? Mathf.Clamp(Mathf.RoundToInt((float)totalPoints / count), 0, 100) : 0;
        }
    }
}
