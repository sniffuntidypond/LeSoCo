using System.Collections.Generic;
using UnityEngine;

namespace LeSoCo.Serialization
{
    /// <summary>
    /// Trial metadata attached to a saved .lsc motion clip.
    /// Generates a plain-English, self-explanatory filename:
    /// {Date}_{Person}_Target-{Intended}_{Outcome}_{Take}
    /// (Example: 2026-12-09_Alex_Target-TopRight_Miss-HighOver_02).
    /// Detailed outcome, failure cause, and optional research fields are stored inside the .lsc metadata.
    /// </summary>
    [System.Serializable]
    public class TrialSaveMetadata
    {
        // Resolved filename (without .lsc extension)
        public string trialName = "2026-12-09_Coach_Goal_01";
        public bool isPenaltyMode = false;

        // Identity
        public string participantPseudonym = "Coach";
        public string expertiseCriterion = "";
        public string consentVersion = "";

        // Session
        public string sessionId = "";
        public string sessionDateTime = "";
        public string venueSurface = "";
        public string operatorIds = "";
        public string weather = "";
        public string ballId = "";

        // Trial
        public string trialId = "01";
        public string natVarBlock = "NAT";
        public string variationExtreme = "";
        public string repetition = "";

        // Context
        public string kickingFoot = "Right";
        public string approachSide = "";
        public string startMarkerCoordinates = "";
        public string intendedZone = "Top Right";

        // Outcome & Coaching Cause
        public string actualZoneCoordinates = "";
        public string outcomeResult = "Goal"; // Goal / Miss / Saved / Hit Post
        public string failureCause = ""; // Coach/trainee note on what caused a miss/error

        // Events
        public string runUpTimestamp = "";
        public string preparationTimestamp = "";
        public string contactTimestamp = "";
        public string kickEndTimestamp = "";
        public string followThroughTimestamp = "";
        public string annotatorAndConfidence = "";

        // Capture
        public string sensorIdsLocations = "";
        public string receiverIds = "";
        public string appFirmwareVersion = "";
        public string calibrationId = "";
        public string exportedFrameTime = "";

        // QC
        public string qcSlippage = "";
        public string qcDrift = "";
        public string qcDisconnect = "";
        public string qcDroppedFrame = "";
        public string qcSync = "";
        public string qcRetakeExclusionReason = "";

        // Traceability
        public string rawBvhHash = "";
        public string videoFilenameHash = "";
        public string metadataVersion = "1.0";
        public string preprocessingCommitModelVersion = "";

        public string BuildFormattedTrialName()
        {
            return BuildFormattedTrialName(includeAdvanced: false, includeTarget: isPenaltyMode);
        }

        public string BuildFormattedTrialName(bool includeAdvanced)
        {
            return BuildFormattedTrialName(includeAdvanced, includeTarget: isPenaltyMode);
        }

        public string BuildFormattedTrialName(bool includeAdvanced, bool includeTarget)
        {
            string dateToken = SanitizeToken(sessionId, System.DateTime.Now.ToString("yyyy-MM-dd"));
            string personToken = SanitizeToken(participantPseudonym, "Athlete");
            string targetToken = SanitizeReadableSegment(intendedZone, "TopRight");
            string outcomeToken = BuildOutcomeSegment();
            string takeToken = SanitizeToken(trialId, "01");

            string baseName = includeTarget
                ? $"{dateToken}_{personToken}_Target-{targetToken}_{outcomeToken}_{takeToken}"
                : $"{dateToken}_{personToken}_{outcomeToken}_{takeToken}";
            if (!includeAdvanced)
            {
                return baseName;
            }

            var tokens = new System.Collections.Generic.List<string> { baseName };
            AddReadableIfPresent(tokens, expertiseCriterion);
            AddReadableIfPresent(tokens, consentVersion);
            AddReadableIfPresent(tokens, venueSurface);
            AddReadableIfPresent(tokens, operatorIds);
            AddReadableIfPresent(tokens, weather);
            AddReadableIfPresent(tokens, ballId);
            AddReadableIfPresent(tokens, natVarBlock);
            AddReadableIfPresent(tokens, kickingFoot);
            AddReadableIfPresent(tokens, approachSide);
            AddReadableIfPresent(tokens, startMarkerCoordinates);
            AddReadableIfPresent(tokens, annotatorAndConfidence);
            AddReadableIfPresent(tokens, sensorIdsLocations);
            AddReadableIfPresent(tokens, qcSlippage);
            AddReadableIfPresent(tokens, rawBvhHash);

            return string.Join("_", tokens);
        }

        private static void AddReadableIfPresent(System.Collections.Generic.List<string> tokens, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            string clean = SanitizeReadableSegment(value, string.Empty);
            if (!string.IsNullOrEmpty(clean))
            {
                tokens.Add(clean);
            }
        }

        private string BuildOutcomeSegment()
        {
            string baseOutcome = SanitizeReadableSegment(outcomeResult, "Goal");
            bool isGoal = string.Equals(baseOutcome, "Goal", System.StringComparison.OrdinalIgnoreCase);

            if (!isGoal && !string.IsNullOrWhiteSpace(actualZoneCoordinates))
            {
                string actualToken = SanitizeReadableSegment(actualZoneCoordinates, string.Empty);
                if (!string.IsNullOrEmpty(actualToken))
                {
                    return $"{baseOutcome}-{actualToken}";
                }
            }

            return baseOutcome;
        }

        private static string SanitizeReadableSegment(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;

            string[] parts = value.Trim().Split(new[] { ' ', '/', '\\', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            var sb = new System.Text.StringBuilder();
            foreach (string part in parts)
            {
                string clean = SanitizeToken(part, string.Empty);
                if (string.IsNullOrEmpty(clean)) continue;
                if (clean.Length > 1)
                {
                    sb.Append(char.ToUpperInvariant(clean[0]));
                    sb.Append(clean.Substring(1));
                }
                else
                {
                    sb.Append(clean.ToUpperInvariant());
                }
            }

            string result = sb.ToString();
            return string.IsNullOrEmpty(result) ? fallback : result;
        }

        private static string SanitizeToken(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string trimmed = value.Trim().Replace(' ', '_');
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            {
                trimmed = trimmed.Replace(c, '_');
            }
            return string.IsNullOrEmpty(trimmed) ? fallback : trimmed;
        }

        public TrialSaveMetadata Clone()
        {
            return (TrialSaveMetadata)this.MemberwiseClone();
        }
    }

    [System.Serializable]
    public class ClipMetadata
    {
        public string title = "Motion Clip";
        public string athleteName = "Athlete";
        public string coachName = "Coach";
        public bool isCoachStandard = false;
        public string referenceCoachClip = "";
        public string dateRecorded = "";
        public string dateModified = "";
        public float fps = 60f;
        public float durationSeconds = 10f;
        public int frameCount = 0;
        public string sensorMode = "mocopi_Professional_12";
        public int sensorCount = 12; // Mocopi Pro default
        public string skeleton = "UnityHumanoid";
        public string avatarName = "Standard_Soccer_Player";
        public string appVersion = "LeSoCo_v4.0.0";
        public bool hasRawMotion = true;
        public bool hasPolishedMotion = true;
        public bool hasKeyPoses = true;
        public bool hasAnnotations = true;
        public string polishNotes = "Contact spike smoothed";
        public TrialSaveMetadata trialMetadata = new TrialSaveMetadata();
    }

    [System.Serializable]
    public struct SerializableBoneRotation
    {
        public HumanBodyBones bone;
        public Quaternion rotation;
    }

    [System.Serializable]
    public class SerializableMotionFrame
    {
        public float timeStamp;
        public Vector3 hipPosition;
        public Vector3 rightFootPos;
        public Vector3 rightKneePos;
        public List<SerializableBoneRotation> boneRotations = new List<SerializableBoneRotation>();
    }

    /// <summary>
    /// The universal modular container for an `.lsc` (LeSoCo Motion Clip) v1.3 file.
    /// Stores rawMotion (permanent QC data), polishedMotion (filtered data), keyPoses (up to 5),
    /// and spatial annotations.
    /// Provides full backward compatibility with legacy v1.2 clips.
    /// </summary>
    [System.Serializable]
    public class LeSoCoClip
    {
        public const int MAX_KEY_POSES_PER_CLIP = 5;
        public const int MAX_ANNOTATIONS_PER_KEY_POSE = int.MaxValue;

        public string format = "LSC";
        public string formatVersion = "1.3";
        public ClipMetadata metadata = new ClipMetadata();

        public LscMotionTrack rawMotion;
        public LscMotionTrack polishedMotion;
        public List<KeyPoseData> keyPoses = new List<KeyPoseData>();
        public List<SpatialAnnotation> annotations = new List<SpatialAnnotation>();

        // Legacy v1.2 field maintained for seamless backward compatibility
        public List<SerializableMotionFrame> frames = new List<SerializableMotionFrame>();

        /// <summary>
        /// Total number of recorded frames in this clip across its metadata, tracks, or legacy frame list.
        /// </summary>
        public int frameCount
        {
            get
            {
                if (metadata != null && metadata.frameCount > 0) return metadata.frameCount;
                if (polishedMotion != null && polishedMotion.frames != null && polishedMotion.frames.Count > 0) return polishedMotion.frames.Count;
                if (rawMotion != null && rawMotion.frames != null && rawMotion.frames.Count > 0) return rawMotion.frames.Count;
                if (frames != null) return frames.Count;
                return 0;
            }
        }

        /// <summary>
        /// Returns true if this clip contains more than <paramref name="minFrames"/> recorded motion frames
        /// in any of its v1.3 or legacy v1.2 tracks.
        /// </summary>
        public bool HasMotionFrames(int minFrames = 1)
        {
            if (polishedMotion != null && polishedMotion.frames != null && polishedMotion.frames.Count > minFrames)
                return true;
            if (rawMotion != null && rawMotion.frames != null && rawMotion.frames.Count > minFrames)
                return true;
            if (frames != null && frames.Count > minFrames)
                return true;
            return false;
        }

        /// <summary>
        /// Packages a KinematicRingBuffer history into an LSC v1.3 container.
        /// </summary>
        public static LeSoCoClip CreateFromBuffer(
            IReadOnlyList<KinematicRingBuffer.FrameData> buffer,
            ClipMetadata meta,
            IReadOnlyList<KinematicRingBuffer.FrameData> rawBuffer = null,
            List<KeyPoseData> poses = null,
            List<SpatialAnnotation> existingAnnotations = null)
        {
            LeSoCoClip clip = new LeSoCoClip
            {
                format = "LSC",
                formatVersion = "1.3",
                metadata = meta ?? new ClipMetadata()
            };

            if (string.IsNullOrEmpty(clip.metadata.dateRecorded))
            {
                clip.metadata.dateRecorded = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            }
            clip.metadata.dateModified = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            clip.metadata.appVersion = "LeSoCo_v4.0.0";

            float fps = clip.metadata.fps > 0 ? clip.metadata.fps : 60f;

            if (buffer != null && buffer.Count > 0)
            {
                clip.polishedMotion = LscMotionTrack.SerializeTrack(buffer, "polished", fps);
                clip.metadata.frameCount = buffer.Count;
                clip.metadata.durationSeconds = (float)buffer.Count / fps;

                // Maintain legacy frames list for backward compatibility
                foreach (var frameData in buffer)
                {
                    SerializableMotionFrame frame = new SerializableMotionFrame
                    {
                        timeStamp = frameData.timeStamp,
                        hipPosition = frameData.hipPosition != Vector3.zero ? frameData.hipPosition : frameData.rightHipPos,
                        rightFootPos = frameData.rightFootPos,
                        rightKneePos = frameData.rightKneePos
                    };

                    if (frameData.boneRotations != null)
                    {
                        foreach (var kvp in frameData.boneRotations)
                        {
                            frame.boneRotations.Add(new SerializableBoneRotation { bone = kvp.Key, rotation = kvp.Value });
                        }
                    }

                    clip.frames.Add(frame);
                }
            }

            if (rawBuffer != null && rawBuffer.Count > 0)
            {
                clip.rawMotion = LscMotionTrack.SerializeTrack(rawBuffer, "raw", fps);
            }
            else if (buffer != null && buffer.Count > 0)
            {
                // Fallback: raw motion mirrors polished motion if raw stream wasn't explicitly separated
                clip.rawMotion = LscMotionTrack.SerializeTrack(buffer, "raw", fps);
            }

            if (poses != null)
            {
                int count = Mathf.Min(poses.Count, MAX_KEY_POSES_PER_CLIP);
                for (int i = 0; i < count; i++)
                {
                    if (poses[i] != null) clip.keyPoses.Add(poses[i].Clone());
                }
            }

            if (existingAnnotations != null)
            {
                clip.annotations = new List<SpatialAnnotation>(existingAnnotations);
            }

            clip.metadata.hasRawMotion = clip.rawMotion != null && clip.rawMotion.frames != null && clip.rawMotion.frames.Count > 0;
            clip.metadata.hasPolishedMotion = clip.polishedMotion != null && clip.polishedMotion.frames != null && clip.polishedMotion.frames.Count > 0;
            clip.metadata.hasKeyPoses = clip.keyPoses != null && clip.keyPoses.Count > 0;
            clip.metadata.hasAnnotations = clip.annotations != null && clip.annotations.Count > 0;

            return clip;
        }

        /// <summary>
        /// Unpacks this clip into runtime FrameData objects for ReplayManager playback and jog scrubbing.
        /// </summary>
        public List<KinematicRingBuffer.FrameData> ToRuntimeFrames(bool useRaw = false)
        {
            EnsureV13Format();

            List<KinematicRingBuffer.FrameData> runtimeFrames = null;

            if (useRaw && rawMotion != null && rawMotion.frames != null && rawMotion.frames.Count > 0)
            {
                runtimeFrames = rawMotion.DeserializeTrack();
            }
            else if (polishedMotion != null && polishedMotion.frames != null && polishedMotion.frames.Count > 0)
            {
                runtimeFrames = polishedMotion.DeserializeTrack();
            }
            else
            {
                // Fallback for legacy v1.2 frames if tracks weren't generated
                runtimeFrames = new List<KinematicRingBuffer.FrameData>();
                if (frames != null)
                {
                    foreach (var frame in frames)
                    {
                        KinematicRingBuffer.FrameData runtimeFrame = new KinematicRingBuffer.FrameData
                        {
                            timeStamp = frame.timeStamp,
                            hipPosition = frame.hipPosition,
                            rightHipPos = frame.hipPosition,
                            rightFootPos = frame.rightFootPos,
                            rightKneePos = frame.rightKneePos
                        };

                        if (frame.boneRotations != null)
                        {
                            foreach (var boneData in frame.boneRotations)
                            {
                                runtimeFrame.boneRotations[boneData.bone] = boneData.rotation;
                            }
                        }

                        runtimeFrames.Add(runtimeFrame);
                    }
                }
            }

            if (runtimeFrames != null && runtimeFrames.Count > 0 && runtimeFrames.Count < 30)
            {
                float fps = (metadata != null && metadata.fps > 0f) ? metadata.fps : 60f;
                float dt = 1f / fps;
                var last = runtimeFrames[runtimeFrames.Count - 1];
                float baseTime = last.timeStamp;
                int needed = 30 - runtimeFrames.Count;
                for (int i = 1; i <= needed; i++)
                {
                    var padded = last.Clone();
                    padded.timeStamp = baseTime + i * dt;
                    runtimeFrames.Add(padded);
                }
            }

            return runtimeFrames;
        }

        /// <summary>
        /// Ensures legacy v1.2 clips are upgraded seamlessly to v1.3 structure upon load.
        /// </summary>
        public void EnsureV13Format()
        {
            if (formatVersion != "1.3" || polishedMotion == null || polishedMotion.frames == null || polishedMotion.frames.Count == 0)
            {
                if (frames != null && frames.Count > 0)
                {
                    List<KinematicRingBuffer.FrameData> runtimeFrames = new List<KinematicRingBuffer.FrameData>();
                    foreach (var f in frames)
                    {
                        var rf = new KinematicRingBuffer.FrameData
                        {
                            timeStamp = f.timeStamp,
                            hipPosition = f.hipPosition,
                            rightHipPos = f.hipPosition,
                            rightFootPos = f.rightFootPos,
                            rightKneePos = f.rightKneePos
                        };
                        if (f.boneRotations != null)
                        {
                            foreach (var br in f.boneRotations) rf.boneRotations[br.bone] = br.rotation;
                        }
                        runtimeFrames.Add(rf);
                    }

                    float fps = metadata != null && metadata.fps > 0 ? metadata.fps : 60f;
                    polishedMotion = LscMotionTrack.SerializeTrack(runtimeFrames, "polished", fps);
                    if (rawMotion == null || rawMotion.frames == null || rawMotion.frames.Count == 0)
                    {
                        rawMotion = LscMotionTrack.SerializeTrack(runtimeFrames, "raw", fps);
                    }
                }

                format = "LSC";
                formatVersion = "1.3";
                if (metadata != null)
                {
                    metadata.appVersion = "LeSoCo_v4.0.0";
                    metadata.hasRawMotion = rawMotion != null && rawMotion.frames != null && rawMotion.frames.Count > 0;
                    metadata.hasPolishedMotion = polishedMotion != null && polishedMotion.frames != null && polishedMotion.frames.Count > 0;
                    metadata.hasKeyPoses = keyPoses != null && keyPoses.Count > 0;
                    metadata.hasAnnotations = annotations != null && annotations.Count > 0;
                }
            }
        }

        public bool CanAddKeyPose(out string reason)
        {
            if (keyPoses != null && keyPoses.Count >= MAX_KEY_POSES_PER_CLIP)
            {
                reason = $"Maximum {MAX_KEY_POSES_PER_CLIP} key poses reached per clip.";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public KeyPoseData FindKeyPoseAtFrame(int frameIndex, int tolerance = 0)
        {
            if (keyPoses == null) return null;
            for (int i = 0; i < keyPoses.Count; i++)
            {
                if (keyPoses[i] != null && Mathf.Abs(keyPoses[i].frameIndex - frameIndex) <= tolerance)
                {
                    return keyPoses[i];
                }
            }
            return null;
        }

        public int GetAnnotationCountForPose(int poseID)
        {
            if (annotations == null) return 0;
            int count = 0;
            for (int i = 0; i < annotations.Count; i++)
            {
                if (annotations[i] != null && annotations[i].keyPoseID == poseID)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
