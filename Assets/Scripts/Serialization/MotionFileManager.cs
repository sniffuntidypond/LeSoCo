using System.Collections.Generic;
using System.IO;
using UnityEngine;
using LeSoCo.UI;

namespace LeSoCo.Serialization
{
    /// <summary>
    /// UI-facing controller that bridges standalone file import/export workflows with the active LeSoCo session.
    /// Non-technical users can use this to save their attempts or import reference clips from webinars/emails.
    /// </summary>
    public class MotionFileManager : MonoBehaviour
    {
        public static MotionFileManager Instance { get; private set; }

        [Header("Scene References")]
        public KinematicRingBuffer ringBuffer;
        public ReplayManager replayManager;

        [Header("Runtime State")]
        [SerializeField] private LeSoCoClip currentCoachStandard;
        [SerializeField] private LeSoCoClip currentTraineeAttempt;

        public LeSoCoClip CurrentCoachStandard => currentCoachStandard;
        public LeSoCoClip CurrentTraineeAttempt => currentTraineeAttempt;
        public string LoadedTraineeFilePath => loadedTraineeFilePath;
        public string LoadedCoachFilePath => loadedCoachFilePath;
        public bool HasUnsavedTraineeClip => currentTraineeAttempt != null && currentTraineeAttempt.HasMotionFrames(0) && string.IsNullOrEmpty(loadedTraineeFilePath);
        public bool HasUnsavedCoachClip => currentCoachStandard != null && currentCoachStandard.HasMotionFrames(0) && string.IsNullOrEmpty(loadedCoachFilePath);

        public void SetCurrentTraineeAttempt(LeSoCoClip clip)
        {
            currentTraineeAttempt = clip;
            loadedTraineeFilePath = null;
        }

        public void SetCurrentCoachStandard(LeSoCoClip clip)
        {
            currentCoachStandard = clip;
            loadedCoachFilePath = null;
        }

        /// <summary>
        /// Clears all loaded clips, active attempts, and file paths to reset the coaching session to a clean slate.
        /// </summary>
        public void ResetSession()
        {
            currentTraineeAttempt = null;
            currentCoachStandard = null;
            loadedTraineeFilePath = null;
            loadedCoachFilePath = null;
            LeSoCo.VideoEditor.VideoEditorController.ClearActiveSessionHandoff();
            LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearSessionHandoff();
            if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            if (replayManager != null) replayManager.ResetReplaySession();
        }

        /// <summary>
        /// Ensures an active clip attempt exists in memory so coach notes and annotations can always be recorded.
        /// </summary>
        public LeSoCoClip EnsureSessionAttempt()
        {
            if (currentTraineeAttempt == null)
            {
                currentTraineeAttempt = new LeSoCoClip
                {
                    metadata = new ClipMetadata
                    {
                        title = "Coach Session",
                        athleteName = "Coach",
                        isCoachStandard = false,
                        fps = 60,
                        durationSeconds = 10,
                        sensorCount = 12
                    },
                    annotations = new List<SpatialAnnotation>()
                };
            }
            else if (currentTraineeAttempt.annotations == null)
            {
                currentTraineeAttempt.annotations = new List<SpatialAnnotation>();
            }
            return currentTraineeAttempt;
        }

        public bool IsCoachTabActive()
        {
            var dash = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            if (dash != null)
            {
                return dash.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Coach;
            }
            if (replayManager == null)
            {
                replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }
            if (replayManager != null && currentCoachStandard != null && currentTraineeAttempt == null)
            {
                return replayManager.IsCoachModeActive();
            }
            return false;
        }

        public LeSoCoClip GetActiveModeClip(bool ensureExists = false)
        {
            var dash = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            if (dash != null)
            {
                bool isCoach = dash.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Coach;
                if (isCoach)
                {
                    if (currentCoachStandard != null)
                    {
                        if (currentCoachStandard.annotations == null)
                            currentCoachStandard.annotations = new List<SpatialAnnotation>();
                        return currentCoachStandard;
                    }
                    if (!ensureExists) return null;
                    currentCoachStandard = new LeSoCoClip
                    {
                        metadata = new ClipMetadata
                        {
                            title = "Coach_Benchmark",
                            athleteName = "Coach",
                            isCoachStandard = true,
                            fps = 60,
                            durationSeconds = 10,
                            sensorCount = 12
                        },
                        annotations = new List<SpatialAnnotation>()
                    };
                    return currentCoachStandard;
                }

                return ensureExists ? EnsureSessionAttempt() : currentTraineeAttempt;
            }

            if (replayManager != null && replayManager.IsCoachModeActive() && currentCoachStandard != null && currentTraineeAttempt == null)
            {
                if (currentCoachStandard.annotations == null)
                    currentCoachStandard.annotations = new List<SpatialAnnotation>();
                return currentCoachStandard;
            }

            if (currentTraineeAttempt != null)
            {
                if (currentTraineeAttempt.annotations == null)
                    currentTraineeAttempt.annotations = new List<SpatialAnnotation>();
                return currentTraineeAttempt;
            }

            if (currentCoachStandard != null)
            {
                if (currentCoachStandard.annotations == null)
                    currentCoachStandard.annotations = new List<SpatialAnnotation>();
                return currentCoachStandard;
            }

            return ensureExists ? EnsureSessionAttempt() : null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Instance.ringBuffer == null && this.ringBuffer != null)
                {
                    Instance = this;
                }
                else
                {
                    Destroy(this);
                    return;
                }
            }
            else
            {
                Instance = this;
            }

            if (ringBuffer == null) ringBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
            if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
        }

        private void Start()
        {
            if (ringBuffer == null) ringBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
            if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// Exports the current live buffer (or active session attempt) to an explicit file path on disk.
        /// </summary>
        public bool ExportClipToPath(string destinationFilePath, string clipTitle, string athleteName, bool isCoachStandard, TrialSaveMetadata trialMetadata = null)
        {
            if (string.IsNullOrEmpty(destinationFilePath))
            {
                Debug.LogError("[MotionFileManager] Cannot export: Destination file path is null or empty.");
                return false;
            }

            if (ringBuffer == null) ringBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
            if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);

            string resolvedTitle = string.IsNullOrEmpty(clipTitle) ? Path.GetFileNameWithoutExtension(destinationFilePath) : clipTitle;
            string resolvedAthlete = string.IsNullOrEmpty(athleteName) ? (isCoachStandard ? "Coach" : "Athlete") : athleteName;
            LeSoCoClip clip = null;

            if (isCoachStandard && currentCoachStandard != null && currentCoachStandard.HasMotionFrames(0))
            {
                clip = currentCoachStandard;
                clip.metadata.title = resolvedTitle;
                clip.metadata.athleteName = resolvedAthlete;
                clip.metadata.isCoachStandard = true;
                clip.metadata.dateModified = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                if (currentTraineeAttempt != null && !currentTraineeAttempt.HasMotionFrames(0) &&
                    currentTraineeAttempt.annotations != null && currentTraineeAttempt.annotations.Count > 0)
                {
                    clip.annotations = new List<SpatialAnnotation>(currentTraineeAttempt.annotations);
                }
                else if ((clip.annotations == null || clip.annotations.Count == 0) &&
                    currentTraineeAttempt != null && currentTraineeAttempt.annotations != null && currentTraineeAttempt.annotations.Count > 0)
                {
                    clip.annotations = new List<SpatialAnnotation>(currentTraineeAttempt.annotations);
                }
                clip.EnsureV13Format();
            }
            else if (!isCoachStandard && currentTraineeAttempt != null && currentTraineeAttempt.HasMotionFrames(0))
            {
                clip = currentTraineeAttempt;
                clip.metadata.title = resolvedTitle;
                clip.metadata.athleteName = resolvedAthlete;
                clip.metadata.isCoachStandard = false;
                clip.metadata.dateModified = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                clip.EnsureV13Format();
            }
            else
            {
                IReadOnlyList<KinematicRingBuffer.FrameData> bufferData = null;
                if (ringBuffer != null)
                {
                    if (ringBuffer.LastPolishedSnapshot != null && ringBuffer.LastPolishedSnapshot.Count > 0)
                    {
                        bufferData = ringBuffer.LastPolishedSnapshot;
                    }
                    else if ((!ringBuffer.IsRecording || ringBuffer.isManualRecording) &&
                             ringBuffer.GetCurrentBuffer() != null &&
                             ringBuffer.GetCurrentBuffer().Count > 0)
                    {
                        bufferData = ringBuffer.GetCurrentBuffer();
                    }
                }

                // Fallback if the user recorded in one mode (e.g. Coach) and switched the target pill (e.g. Trainee) before manually saving
                LeSoCoClip oppositeClip = isCoachStandard ? currentTraineeAttempt : currentCoachStandard;
                if ((bufferData == null || bufferData.Count == 0) && oppositeClip != null && oppositeClip.HasMotionFrames(0))
                {
                    bufferData = oppositeClip.ToRuntimeFrames(useRaw: false);
                }

                if (bufferData != null && bufferData.Count > 0)
                {
                    float fps = ringBuffer != null && ringBuffer.targetFPS > 0 ? ringBuffer.targetFPS : 60f;
                    float actualDuration = (float)bufferData.Count / fps;
                    ClipMetadata meta = new ClipMetadata
                    {
                        title = resolvedTitle,
                        athleteName = resolvedAthlete,
                        isCoachStandard = isCoachStandard,
                        fps = fps,
                        durationSeconds = actualDuration,
                        sensorCount = 12,
                        appVersion = "LeSoCo_v1.3.10"
                    };

                    var rawData = (ringBuffer != null && ringBuffer.LastRawSnapshot != null && ringBuffer.LastRawSnapshot.Count > 0)
                        ? ringBuffer.LastRawSnapshot
                        : (replayManager != null ? replayManager.RawBuffer : null);

                    var keyPoses = (currentTraineeAttempt != null && currentTraineeAttempt.keyPoses != null && currentTraineeAttempt.keyPoses.Count > 0)
                        ? currentTraineeAttempt.keyPoses
                        : (ringBuffer != null ? ringBuffer.autoKeyPoses : null);

                    var annos = (currentTraineeAttempt != null && currentTraineeAttempt.annotations != null)
                        ? currentTraineeAttempt.annotations
                        : null;

                    clip = LeSoCoClip.CreateFromBuffer(bufferData, meta, rawData, keyPoses, annos);
                }
                else
                {
                    Debug.LogWarning("[MotionFileManager] Buffer is empty and no active attempt frames found! Nothing to export.");
                    return false;
                }
            }

            if (clip != null && clip.metadata != null && trialMetadata != null)
            {
                clip.metadata.trialMetadata = trialMetadata.Clone();
            }

            bool success = MotionSerializer.SaveClipToFile(clip, destinationFilePath);

            if (success)
            {
                if (isCoachStandard)
                {
                    currentCoachStandard = clip;
                    loadedCoachFilePath = destinationFilePath;
                }
                else
                {
                    currentTraineeAttempt = clip;
                    loadedTraineeFilePath = destinationFilePath;
                }

                var ctrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (ctrl != null)
                {
                    ctrl.UpdateLoadedStatusBar();
                }
            }

            return success;
        }


        /// <summary>
        /// Exports the current live buffer in memory to a default timestamped `.lsc` file in the recordings directory.
        /// </summary>
        public bool ExportCurrentBuffer(string clipTitle, string athleteName, bool isCoachStandard)
        {
            return ExportCurrentBuffer(clipTitle, athleteName, isCoachStandard, out _);
        }

        /// <summary>
        /// Exports the current live buffer in memory to a default timestamped `.lsc` file in the recordings directory,
        /// and outputs the absolute file path where it was saved.
        /// </summary>
        public bool ExportCurrentBuffer(string clipTitle, string athleteName, bool isCoachStandard, out string savedFilePath)
        {
            string safeTitle = string.IsNullOrEmpty(clipTitle) ? "Untitled Clip" : clipTitle;
            string safeAthlete = string.IsNullOrEmpty(athleteName) ? (isCoachStandard ? "Coach" : "Athlete") : athleteName;

            string safeFileName = $"{safeAthlete}_{safeTitle}_{System.DateTime.Now:yyyyMMdd_HHmmss}.lsc";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                safeFileName = safeFileName.Replace(c, '_');
            }

            string fullPath = Path.Combine(MotionSerializer.GetDefaultDirectory(), safeFileName);
            savedFilePath = fullPath;
            return ExportClipToPath(fullPath, safeTitle, safeAthlete, isCoachStandard);
        }

        /// <summary>
        /// Exports the active buffer or attempt to disk and presents the MotionSavedPrompt confirmation dialog.
        /// </summary>
        public bool ExportAndPrompt(string destinationFilePath, string clipTitle, string athleteName, bool isCoachStandard)
        {
            bool success = ExportClipToPath(destinationFilePath, clipTitle, athleteName, isCoachStandard);
            if (success)
            {
                var clip = isCoachStandard ? currentCoachStandard : currentTraineeAttempt;
                int frames = clip != null && clip.metadata != null ? clip.metadata.frameCount : 0;
                float dur = clip != null && clip.metadata != null ? clip.metadata.durationSeconds : 0f;
                MotionSavedPrompt.Show(destinationFilePath, isCoachStandard, frames, dur);
            }
            return success;
        }

        /// <summary>
        /// Exports the current live buffer in memory to a default timestamped .lsc file in the recordings directory,
        /// and displays the MotionSavedPrompt confirmation dialog.
        /// </summary>
        public bool ExportCurrentBufferAndPrompt(string clipTitle, string athleteName, bool isCoachStandard)
        {
            bool success = ExportCurrentBuffer(clipTitle, athleteName, isCoachStandard, out string savedFilePath);
            if (success)
            {
                var clip = isCoachStandard ? currentCoachStandard : currentTraineeAttempt;
                int frames = clip != null && clip.metadata != null ? clip.metadata.frameCount : 0;
                float dur = clip != null && clip.metadata != null ? clip.metadata.durationSeconds : 0f;
                MotionSavedPrompt.Show(savedFilePath, isCoachStandard, frames, dur);
            }
            return success;
        }

        /// <summary>
        /// Imports an `.lsc` clip from a specific file path and feeds it into the Replay Manager.
        /// Trainee motion clips are strictly routed to the Trainee tab and coach clips to the Coach tab.
        /// </summary>
        public bool ImportClip(string filePath, bool setAsCoachStandard)
        {
            LeSoCoClip clip = MotionSerializer.LoadClipFromFile(filePath);
            if (clip == null) return false;

            bool isCoach = setAsCoachStandard;
            if (clip.metadata != null)
            {
                if (clip.metadata.isCoachStandard)
                {
                    isCoach = true;
                }
                else if (!string.IsNullOrEmpty(clip.metadata.athleteName) &&
                         string.Equals(clip.metadata.athleteName, "Coach", System.StringComparison.OrdinalIgnoreCase))
                {
                    isCoach = true;
                }
                else if (setAsCoachStandard && !clip.metadata.isCoachStandard &&
                         !string.IsNullOrEmpty(clip.metadata.athleteName) &&
                         !string.Equals(clip.metadata.athleteName, "Coach", System.StringComparison.OrdinalIgnoreCase))
                {
                    isCoach = false;
                }
            }

            return LoadClipInstance(clip, filePath, isCoach);
        }

        /// <summary>
        /// Loads an existing in-memory LeSoCoClip instance directly into the session (Coach standard or Trainee attempt),
        /// unpacking runtime frames into ReplayManager and restoring annotations and timeline markers.
        /// Trainee motion data remains strictly on the Trainee tab and Coach data strictly on the Coach tab.
        /// </summary>
        public bool LoadClipInstance(LeSoCoClip clip, string filePath, bool setAsCoachStandard)
        {
            if (clip == null) return false;

            if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);

            if (setAsCoachStandard)
            {
                currentCoachStandard = clip;
                loadedCoachFilePath = filePath;
                if (clip.metadata != null) clip.metadata.isCoachStandard = true;
                Debug.Log($"[MotionFileManager] Set '{clip.metadata?.title}' strictly as the Coach Standard benchmark.");

                List<KinematicRingBuffer.FrameData> runtimeFrames = null;
                // Unpack strictly into Coach buffer of ReplayManager - never pollute trainee attempt or reviewBuffer
                if (replayManager != null)
                {
                    runtimeFrames = clip.ToRuntimeFrames(useRaw: false);
                    var rawFrames = clip.ToRuntimeFrames(useRaw: true);
                    replayManager.SetCoachBuffer(runtimeFrames, false, rawFrames);
                    replayManager.StartManualReview();
                }
                else if (clip.HasMotionFrames(0))
                {
                    runtimeFrames = clip.ToRuntimeFrames(useRaw: false);
                }

                Animator coachAnim = CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachClip: true);
                CharacterHitboxHelper.ResolveAndAttachClipAnnotations(clip, coachAnim, runtimeFrames, replayManager);

                var am = FindFirstObjectByType<AnnotationManager>(FindObjectsInactive.Include);
                if (am == null && clip.annotations != null && clip.annotations.Count > 0 &&
                    FindFirstObjectByType<AnnotationToolboxPanel>(FindObjectsInactive.Include) != null)
                {
                    am = AnnotationManager.Instance;
                }
                if (am != null)
                {
                    var dash = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
                    if (dash != null) am.RefreshMarkersForActiveMode();
                    else am.LoadAnnotationsFromClip(clip, true);
                }

                var ctrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (ctrl != null)
                {
                    ctrl.RefreshAnnotationNavigation();
                    ctrl.RebuildTimelineMarkers();
                    ctrl.UpdateLoadedStatusBar();
                }
            }
            else
            {
                currentTraineeAttempt = clip;
                loadedTraineeFilePath = filePath; // Store the path for overwriting
                if (clip.metadata != null) clip.metadata.isCoachStandard = false;
                Debug.Log($"[MotionFileManager] Set '{clip.metadata?.title}' strictly as the Trainee Attempt.");

                List<KinematicRingBuffer.FrameData> runtimeFrames = null;
                // Unpack into ReplayManager if available
                if (replayManager != null)
                {
                    runtimeFrames = clip.ToRuntimeFrames(useRaw: false);
                    var rawFrames = clip.ToRuntimeFrames(useRaw: true);

                    int total = runtimeFrames != null ? runtimeFrames.Count : 0;
                    int runUp = 0;
                    int windUp = total / 4;
                    int impact = total / 2;
                    int followThru = Mathf.Max(0, total - 1);

                    if (clip.keyPoses != null && clip.keyPoses.Count > 0)
                    {
                        var wuPose = clip.keyPoses.Find(p => p.stageType == KeyPoseStageType.WindUp.ToString());
                        var impPose = clip.keyPoses.Find(p => p.stageType == KeyPoseStageType.Impact.ToString());

                        if (wuPose != null) windUp = Mathf.Clamp(wuPose.frameIndex, 0, followThru);
                        if (impPose != null) impact = Mathf.Clamp(impPose.frameIndex, 0, followThru);
                    }

                    // Load full clip frame span [0..total-1] into ReplayManager so all annotations and poses are reachable
                    replayManager.PrepareReviewData(runtimeFrames, rawFrames, runUp, windUp, impact, followThru);
                    if (clip.metadata != null && clip.metadata.hasPolishedMotion && clip.polishedMotion != null && clip.polishedMotion.frames.Count > 0)
                    {
                        replayManager.hasPolishedTrack = true;
                    }
                    replayManager.StartManualReview();
                }
                else if (clip.HasMotionFrames(0))
                {
                    runtimeFrames = clip.ToRuntimeFrames(useRaw: false);
                }

                Animator traineeAnim = CharacterHitboxHelper.ResolveAnimatorForClip(replayManager, isCoachClip: false);
                CharacterHitboxHelper.ResolveAndAttachClipAnnotations(clip, traineeAnim, runtimeFrames, replayManager);

                var am = FindFirstObjectByType<AnnotationManager>(FindObjectsInactive.Include);
                if (am == null && clip.annotations != null && clip.annotations.Count > 0 &&
                    FindFirstObjectByType<AnnotationToolboxPanel>(FindObjectsInactive.Include) != null)
                {
                    am = AnnotationManager.Instance;
                }
                if (am != null)
                {
                    var dash = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
                    if (dash != null) am.RefreshMarkersForActiveMode();
                    else am.LoadAnnotationsFromClip(clip, false);
                }

                var ctrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (ctrl != null)
                {
                    ctrl.RefreshAnnotationNavigation();
                    ctrl.RebuildTimelineMarkers();
                    ctrl.UpdateLoadedStatusBar();
                }
            }

            return true;
        }

        /// <summary>
        /// Returns a list of all `.lsc` files in the default LeSoCo recordings folder.
        /// Ideal for populating UI dropdowns or standalone OS load menus.
        /// </summary>
        private string loadedTraineeFilePath;
        private string loadedCoachFilePath;

        public bool OverwriteCurrentTraineeAttempt()
        {
            if (currentTraineeAttempt == null || string.IsNullOrEmpty(loadedTraineeFilePath))
            {
                Debug.LogWarning("[MotionFileManager] No Trainee Attempt loaded to overwrite.");
                return false;
            }

            bool success = MotionSerializer.SaveClipToFile(currentTraineeAttempt, loadedTraineeFilePath);
            if (success)
            {
                Debug.Log($"[MotionFileManager] Successfully updated and saved annotations to {loadedTraineeFilePath}");
            }
            return success;
        }

        public bool OverwriteCurrentCoachStandard()
        {
            if (currentCoachStandard == null || string.IsNullOrEmpty(loadedCoachFilePath))
            {
                return false;
            }

            if (currentTraineeAttempt != null && !currentTraineeAttempt.HasMotionFrames(0) &&
                currentTraineeAttempt.annotations != null)
            {
                currentCoachStandard.annotations = new List<SpatialAnnotation>(currentTraineeAttempt.annotations);
            }

            bool success = MotionSerializer.SaveClipToFile(currentCoachStandard, loadedCoachFilePath);
            if (success)
            {
                Debug.Log($"[MotionFileManager] Successfully updated and saved Coach annotations to {loadedCoachFilePath}");
            }
            return success;
        }
        public List<string> GetAvailableRecordingPaths()
        {
            List<string> results = new List<string>();
            HashSet<string> seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            string defaultDir = MotionSerializer.GetDefaultDirectory();
            if (Directory.Exists(defaultDir))
            {
                foreach (string f in Directory.GetFiles(defaultDir, $"*{MotionSerializer.FILE_EXTENSION}"))
                {
                    if (seen.Add(f)) results.Add(f);
                }
            }

            // Also check persistentDataPath if different, so no existing recordings are ever lost
            string persistentDir = Path.Combine(Application.persistentDataPath, MotionSerializer.DIRECTORY_NAME);
            if (!string.Equals(persistentDir, defaultDir, System.StringComparison.OrdinalIgnoreCase) && Directory.Exists(persistentDir))
            {
                foreach (string f in Directory.GetFiles(persistentDir, $"*{MotionSerializer.FILE_EXTENSION}"))
                {
                    if (seen.Add(f)) results.Add(f);
                }
            }

            // Sort newest first
            results.Sort((a, b) =>
            {
                var timeA = File.GetLastWriteTimeUtc(a);
                var timeB = File.GetLastWriteTimeUtc(b);
                return timeB.CompareTo(timeA);
            });

            return results;
        }
    }
}

