using UnityEngine;
using System.Collections.Generic;

public class KinematicRingBuffer : MonoBehaviour
{
    [Header("Buffer Duration Settings")]
    [Tooltip("Selectable duration: 5s, 10s, 15s, 30s, or Custom up to 60s.")]
    public float bufferDurationSeconds = 10f;
    public float maxAllowedDurationSeconds = 60f;
    public float targetFPS = 60f;

    [Header("Buffer Settings")]
    public ReplayManager replayManager;
    public int maxFrames = 600; // Dynamically computed: targetFPS * bufferDurationSeconds
    public int overrunFrames = 90; // 60fps * 1.5 seconds (Follow-Through)
    public bool isArmed = false;
    private bool hasWoundUp = false;
    private Vector3 lastFootPos;

    [Header("Detection Thresholds")]
    public float kickVelocityThreshold = 8.0f; // Meters per second spike to trigger "Impact"

    [Header("IMU Smoothing")]
    [Tooltip("If a bone rotates more than this many degrees in 1 frame, it is considered a spike.")]
    public float spikeThreshold = 25f;

    [Header("References")]
    public Animator playerAnimator;

    // The core data structure for our Ring Buffer
    public class FrameData
    {
        public float timeStamp;
        public Vector3 hipPosition;
        public Vector3 hipVelocity;
        public Vector3 rightFootPos;
        public Vector3 rightKneePos;
        public Vector3 rightHipPos;
        public Vector3 leftFootPos;
        public Vector3 leftKneePos;
        public Vector3 leftHipPos;
        public Vector3 rightToesPos;
        public Vector3 leftToesPos;
        // In a full build, you would store all HumanBodyBones rotations here to rebuild the ghost mesh
        public Dictionary<HumanBodyBones, Quaternion> boneRotations = new Dictionary<HumanBodyBones, Quaternion>();

        public FrameData Clone()
        {
            FrameData clone = new FrameData();
            clone.timeStamp = this.timeStamp;
            clone.hipPosition = this.hipPosition;
            clone.hipVelocity = this.hipVelocity;
            clone.rightFootPos = this.rightFootPos;
            clone.rightKneePos = this.rightKneePos;
            clone.rightHipPos = this.rightHipPos;
            clone.leftFootPos = this.leftFootPos;
            clone.leftKneePos = this.leftKneePos;
            clone.leftHipPos = this.leftHipPos;
            clone.rightToesPos = this.rightToesPos;
            clone.leftToesPos = this.leftToesPos;
            foreach (var kvp in this.boneRotations)
            {
                clone.boneRotations.Add(kvp.Key, kvp.Value);
            }
            return clone;
        }
    }

    private List<FrameData> buffer = new List<FrameData>();
    public IReadOnlyList<FrameData> GetCurrentBuffer() => buffer;

    public List<FrameData> LastRawSnapshot { get; private set; } = new List<FrameData>();
    public List<FrameData> LastPolishedSnapshot { get; private set; } = new List<FrameData>();
    public List<LeSoCo.Serialization.KeyPoseData> autoKeyPoses { get; private set; } = new List<LeSoCo.Serialization.KeyPoseData>();

    public bool IsRecording { get; private set; } = true;
    public bool isManualRecording { get; private set; } = false;
    public bool isRecordingCoach { get; set; } = false;
    public bool isOverrunning = false;
    private int currentOverrunCount = 0;

    private int impactFrameIndex = -1;
    private float sampleTimer = 0f;

    private int savedVSyncCount = -1;
    private int savedTargetFrameRate = -1;
    private bool hasOverriddenAppFrameRate = false;

    private bool IsReplayOrGhostAnimator(Animator anim)
    {
        if (anim == null) return true;
        if (replayManager != null)
        {
            if (replayManager.ghostVisualizer != null && anim == replayManager.ghostVisualizer.ghostAnimator)
                return true;
            if (replayManager.rawReplayAvatar != null && anim == replayManager.rawReplayAvatar)
                return true;
            if (replayManager.replayAvatarAnimator != null &&
                replayManager.liveAvatar != null &&
                replayManager.replayAvatarAnimator.gameObject != replayManager.liveAvatar &&
                anim == replayManager.replayAvatarAnimator)
            {
                return true;
            }
        }
        string goName = anim.gameObject.name;
        if (goName.IndexOf("Ghost", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            goName.IndexOf("Replay", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            goName.IndexOf("Dummy", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }
        return false;
    }

    private static GameObject FindLoadedSceneObject(string name)
    {
        GameObject activeObj = GameObject.Find(name);
        if (activeObj != null) return activeObj;

        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            var t = allTransforms[i];
            if (t != null && t.gameObject.name == name && t.gameObject.scene.isLoaded)
            {
                return t.gameObject;
            }
        }
        return null;
    }

    public Animator ResolveLivePlayerAnimator()
    {
        // 1. Highest priority: Animator attached to MocopiAvatar (the live sensor-driven character)
        var mocopi = FindFirstObjectByType<Mocopi.Receiver.MocopiAvatar>(FindObjectsInactive.Include);
        if (mocopi != null)
        {
            var anim = mocopi.GetComponent<Animator>() ?? mocopi.GetComponentInChildren<Animator>(true);
            if (anim != null && !IsReplayOrGhostAnimator(anim)) return anim;
        }

        // 2. ReplayManager's configured liveAvatar
        if (replayManager != null && replayManager.liveAvatar != null)
        {
            var anim = replayManager.liveAvatar.GetComponent<Animator>() ?? replayManager.liveAvatar.GetComponentInChildren<Animator>(true);
            if (anim != null && !IsReplayOrGhostAnimator(anim)) return anim;
        }

        // 3. Named live player GameObjects (including temporarily inactive objects during avatar swaps)
        var liveGO = FindLoadedSceneObject("Player_Live") ??
                     FindLoadedSceneObject("Soccer_Player") ??
                     FindLoadedSceneObject("LiveAvatar");
        if (liveGO != null)
        {
            var anim = liveGO.GetComponent<Animator>() ?? liveGO.GetComponentInChildren<Animator>(true);
            if (anim != null && !IsReplayOrGhostAnimator(anim)) return anim;
        }

        // 4. Any humanoid Animator in the scene that is not a ghost or replay dummy
        var allAnimators = FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allAnimators.Length; i++)
        {
            var candidate = allAnimators[i];
            if (candidate != null && candidate.isHuman && !IsReplayOrGhostAnimator(candidate))
            {
                return candidate;
            }
        }

        return GetComponent<Animator>() ?? FindFirstObjectByType<Animator>();
    }

    void Awake()
    {
        if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
    }

    void Start()
    {
        if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
        if (playerAnimator == null || IsReplayOrGhostAnimator(playerAnimator)) playerAnimator = ResolveLivePlayerAnimator();
        if (playerAnimator != null && playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot) != null)
        {
            lastFootPos = playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot).position;
        }
        SetTargetFPS(targetFPS);
    }

    void OnDisable()
    {
        RestoreRecordingFrameRateOverride();
    }

    void OnDestroy()
    {
        RestoreRecordingFrameRateOverride();
    }

    /// <summary>
    /// Sets the recording sampling frame rate (e.g. 60 or 120 FPS) and updates buffer capacity and overrun window.
    /// </summary>
    public void SetTargetFPS(float fps)
    {
        targetFPS = Mathf.Clamp(fps, 30f, 240f);
        overrunFrames = Mathf.RoundToInt(1.5f * targetFPS);
        sampleTimer = 0f;
        SetBufferDuration(bufferDurationSeconds);
    }

    private void ApplyRecordingFrameRateOverride()
    {
        if (targetFPS > 60f)
        {
            if (!hasOverriddenAppFrameRate)
            {
                savedVSyncCount = QualitySettings.vSyncCount;
                savedTargetFrameRate = Application.targetFrameRate;
                hasOverriddenAppFrameRate = true;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.RoundToInt(targetFPS);
        }
        else
        {
            RestoreRecordingFrameRateOverride();
        }
    }

    private void RestoreRecordingFrameRateOverride()
    {
        if (!hasOverriddenAppFrameRate) return;
        QualitySettings.vSyncCount = savedVSyncCount;
        Application.targetFrameRate = savedTargetFrameRate;
        hasOverriddenAppFrameRate = false;
    }

    /// <summary>
    /// Dynamically adjusts the rolling ring buffer capacity (e.g. 5s, 10s, 15s, 30s, 60s max).
    /// </summary>
    public void SetBufferDuration(float seconds)
    {
        bufferDurationSeconds = Mathf.Clamp(seconds, 1f, maxAllowedDurationSeconds);
        maxFrames = Mathf.RoundToInt(bufferDurationSeconds * targetFPS);
        overrunFrames = Mathf.RoundToInt(1.5f * targetFPS);
        Debug.Log($"[LeSoCo Buffer] Duration updated to {bufferDurationSeconds}s ({maxFrames} frames @ {targetFPS} FPS).");

        // Trim buffer if we shrank capacity below current size
        while (buffer.Count > maxFrames)
        {
            buffer.RemoveAt(0);
            if (impactFrameIndex > 0) impactFrameIndex--;
        }
    }

    /// <summary>
    /// Samples the live humanoid skeleton pose immediately and appends it to the active buffer.
    /// </summary>
    public FrameData SampleCurrentFrame()
    {
        if (playerAnimator == null || !playerAnimator.gameObject.activeInHierarchy || IsReplayOrGhostAnimator(playerAnimator))
        {
            playerAnimator = ResolveLivePlayerAnimator();
        }

        // Capture current frame data
        FrameData newFrame = new FrameData();
        newFrame.timeStamp = Time.time;

        if (playerAnimator != null)
        {
            Transform hips = playerAnimator.GetBoneTransform(HumanBodyBones.Hips);
            Transform rFoot = playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform rKnee = playerAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rHip = playerAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rToes = playerAnimator.GetBoneTransform(HumanBodyBones.RightToes);

            Transform lFoot = playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform lKnee = playerAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform lHip = playerAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform lToes = playerAnimator.GetBoneTransform(HumanBodyBones.LeftToes);

            if (hips != null) newFrame.hipPosition = hips.localPosition;
            if (buffer.Count > 0)
            {
                FrameData prev = buffer[buffer.Count - 1];
                float dt = newFrame.timeStamp - prev.timeStamp;
                if (dt > 0.0001f)
                {
                    newFrame.hipVelocity = (newFrame.hipPosition - prev.hipPosition) / dt;
                }
            }
            if (rFoot != null) newFrame.rightFootPos = rFoot.position;
            if (rKnee != null) newFrame.rightKneePos = rKnee.position;
            if (rHip != null) newFrame.rightHipPos = rHip.position;
            if (rToes != null) newFrame.rightToesPos = rToes.position;

            if (lFoot != null) newFrame.leftFootPos = lFoot.position;
            if (lKnee != null) newFrame.leftKneePos = lKnee.position;
            if (lHip != null) newFrame.leftHipPos = lHip.position;
            if (lToes != null) newFrame.leftToesPos = lToes.position;

            // Capture all available bone rotations for 12-sensor Mocopi Pro reconstruction
            foreach (HumanBodyBones bone in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (bone == HumanBodyBones.LastBone) continue;
                Transform boneTransform = playerAnimator.GetBoneTransform(bone);
                if (boneTransform != null)
                {
                    newFrame.boneRotations[bone] = boneTransform.localRotation;
                }
            }
        }

        buffer.Add(newFrame);
        return newFrame;
    }

    void LateUpdate()
    {
        if (!IsRecording) return;

        // Rate-meter sampling to exact targetFPS (default 60 FPS) in LateUpdate, after Mocopi & Animator have evaluated
        float interval = 1f / Mathf.Max(10f, targetFPS);
        sampleTimer += Time.deltaTime;
        if (sampleTimer < interval)
        {
            return;
        }
        sampleTimer -= interval;
        if (sampleTimer > interval * 2f)
        {
            sampleTimer = 0f; // Prevent catch-up bursts after background pauses
        }

        SampleCurrentFrame();

        if (!isManualRecording)
        {
            if (!isOverrunning)
            {
                CheckForKickImpact();
            }
            else
            {
                HandleOverrun();
            }

            // Maintain the rolling window based on dynamic maxFrames
            if (buffer.Count > maxFrames)
            {
                buffer.RemoveAt(0);
                if (impactFrameIndex > 0) impactFrameIndex--;
            }
        }
        else
        {
            // Safety cap for continuous manual recording (up to 5 mins at targetFPS)
            int manualMaxFrames = Mathf.RoundToInt(300f * Mathf.Max(30f, targetFPS));
            if (buffer.Count > manualMaxFrames)
            {
                buffer.RemoveAt(0);
            }
        }
    }

    private void CheckForKickImpact()
    {
        if (!isArmed || playerAnimator == null) return;

        Transform hips = playerAnimator.GetBoneTransform(HumanBodyBones.Hips);
        Transform lFoot = playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rFoot = playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot);

        if (hips == null || lFoot == null || rFoot == null) return;

        // --- Calculate Foot Speed to filter out slow shuffles ---
        float distanceMoved = Vector3.Distance(rFoot.position, lastFootPos);
        float currentVelocity = distanceMoved / Time.deltaTime;
        lastFootPos = rFoot.position;

        Vector3 hipForward = hips.forward;
        Vector3 toLeftFoot = lFoot.position - hips.position;
        Vector3 toRightFoot = rFoot.position - hips.position;

        float leftFootZ = Vector3.Dot(toLeftFoot, hipForward);
        float rightFootZ = Vector3.Dot(toRightFoot, hipForward);

        // STEP 1: Detect the Wind-Up 
        if (!hasWoundUp && rightFootZ < -0.30f)
        {
            hasWoundUp = true;
            Debug.Log("?? Wind-Up Detected! Waiting for the strike...");
        }

        // STEP 2: Detect Impact (Plane Crossed AND Moving Fast)
        if (hasWoundUp && rightFootZ > (leftFootZ + 0.05f))
        {
            // The Speed Gate: Must be moving faster than 4.5 m/s
            if (currentVelocity > 4.5f)
            {
                Debug.Log($"? KICK DETECTED! Speed: {currentVelocity:F2} m/s. Starting Overrun.");
                impactFrameIndex = buffer.Count - 1;
                isOverrunning = true;
                hasWoundUp = false; // Reset
            }
            else if (rightFootZ > (leftFootZ + 0.3f))
            {
                Debug.Log("?? Walk step detected. Ignoring and resetting.");
                hasWoundUp = false; // Reset the trap
            }
        }
    }

    private void HandleOverrun()
    {
        currentOverrunCount++;

        // Once we capture 1.5 seconds past the kick, lock the buffer and analyze
        if (currentOverrunCount >= overrunFrames)
        {
            IsRecording = false; // Lock buffer
            isArmed = false;     // Tell the system to disarm so the UI shows the yellow button!

            Debug.Log("?? Buffer Locked. Processing Kinematic Snapshots...");
            ExtractSnapshots();
        }
    }

    private void ExtractSnapshots()
    {
        if (buffer.Count == 0) return;

        // 1. Follow-Through is simply the last frame of the overrun
        FrameData followThroughFrame = buffer[buffer.Count - 1];

        // 2. Impact is the exact frame we pinned during the velocity spike
        int validImpactIndex = Mathf.Clamp(impactFrameIndex, 0, buffer.Count - 1);
        FrameData impactFrame = buffer[validImpactIndex];

        // 3. Smart WindUp Detection (Read backward from Impact to find Max Knee Bend)
        int windUpIndex = FindWindUpIndex(validImpactIndex);
        FrameData windUpFrame = buffer[windUpIndex];

        // 4. RunUp (Look backward 1.0 second from the WindUp frame)
        int runUpIndex = Mathf.Max(0, windUpIndex - 60);
        FrameData runUpFrame = buffer[runUpIndex];

        Debug.Log("[OK] Snapshots Extracted Successfully!");

        // Create a deep copy of the raw buffer for debugging/comparison
        List<FrameData> rawBuffer = new List<FrameData>(buffer.Count);
        foreach (var frame in buffer)
        {
            rawBuffer.Add(frame.Clone());
        }

        LastRawSnapshot = new List<FrameData>(rawBuffer);

        BeautifyBuffer(buffer);
        List<FrameData> polishedBuffer = new List<FrameData>(buffer.Count);
        foreach (var frame in buffer)
        {
            polishedBuffer.Add(frame.Clone());
        }
        LastPolishedSnapshot = polishedBuffer;

        // Auto-extract initial 4 key poses for LSC v1.3
        autoKeyPoses.Clear();
        float fps = targetFPS > 0 ? targetFPS : 60f;
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 1,
            name = "Run-Up",
            description = "Approach and initial step",
            stageType = LeSoCo.Serialization.KeyPoseStageType.RunUp.ToString(),
            frameIndex = runUpIndex,
            timeStamp = (float)runUpIndex / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = runUpIndex
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 2,
            name = "Wind-Up",
            description = "Max knee bend before acceleration",
            stageType = LeSoCo.Serialization.KeyPoseStageType.WindUp.ToString(),
            frameIndex = windUpIndex,
            timeStamp = (float)windUpIndex / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = windUpIndex
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 3,
            name = "Impact",
            description = "Ball contact instant",
            stageType = LeSoCo.Serialization.KeyPoseStageType.Impact.ToString(),
            frameIndex = validImpactIndex,
            timeStamp = (float)validImpactIndex / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = validImpactIndex
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 4,
            name = "Follow-Through",
            description = "Deceleration and landing balance",
            stageType = LeSoCo.Serialization.KeyPoseStageType.FollowThrough.ToString(),
            frameIndex = buffer.Count - 1,
            timeStamp = (float)(buffer.Count - 1) / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = buffer.Count - 1
        });

        // Pass the indexes to the Replay Manager to HOLD the data (Do not play yet!)
        if (replayManager != null)
        {
            replayManager.PrepareReviewData(buffer, rawBuffer, runUpIndex, windUpIndex, validImpactIndex, buffer.Count - 1);
        }

        var fileManager = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>();
        if (fileManager != null)
        {
            var meta = new LeSoCo.Serialization.ClipMetadata
            {
                title = $"Kick_{System.DateTime.Now:HHmmss}",
                athleteName = "Athlete",
                isCoachStandard = false,
                fps = targetFPS,
                durationSeconds = (float)buffer.Count / targetFPS,
                sensorCount = 12,
                appVersion = "LeSoCo_v4.0.0"
            };
            var clip = LeSoCo.Serialization.LeSoCoClip.CreateFromBuffer(buffer, meta, rawBuffer, autoKeyPoses);
            fileManager.SetCurrentTraineeAttempt(clip);
            LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
        }

        var replayPanel = FindFirstObjectByType<LeSoCo.UI.ReplayControllerPanel>();
        if (replayPanel != null)
        {
            replayPanel.RebuildTimelineMarkers();
            replayPanel.UpdateLoadedStatusBar();
        }

        LeSoCo.UI.SaveReminderPrompt.Show(false, buffer.Count, (float)buffer.Count / fps);
    }

    private int FindWindUpIndex(int impactIndex)
    {
        int bestIndex = impactIndex;
        float tightestKneeAngle = 180f; // Start straight

        int searchLimit = Mathf.Max(0, impactIndex - 60);

        for (int i = impactIndex; i >= searchLimit; i--)
        {
            FrameData frame = buffer[i];

            Vector3 thighVector = frame.rightKneePos - frame.rightHipPos;
            Vector3 calfVector = frame.rightFootPos - frame.rightKneePos;

            float currentAngle = Vector3.Angle(thighVector, calfVector);

            if (currentAngle < tightestKneeAngle)
            {
                tightestKneeAngle = currentAngle;
                bestIndex = i;
            }
        }

        Debug.Log($"Found WindUp. Tightest Knee Angle was: {tightestKneeAngle} degrees.");
        return bestIndex;
    }

    public int BeautifyBuffer(List<FrameData> targetBuffer)
    {
        if (targetBuffer == null || targetBuffer.Count < 3) return 0;

        int eventsFixed = 0;

        // Comprehensive humanoid bone list for full Mocopi skeleton filtering
        HumanBodyBones[] bonesToFilter = new HumanBodyBones[] { 
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
        };

        // -------------------------------------------------------------------------------------------------
        // PASS 1: Outlier & Shock Spike Suppression
        // Detects unphysical sensor jolts (> 14 deg/frame at 60 FPS = 840 deg/s) caused by impact or packet loss
        // -------------------------------------------------------------------------------------------------
        float activeFps = targetFPS > 0f ? targetFPS : 60f;
        float fpsScale = 60f / activeFps;
        float shockThreshold = Mathf.Min(spikeThreshold * fpsScale, 14f * fpsScale);
        int maxTurbulenceWindow = Mathf.Max(10, Mathf.RoundToInt(10f * (activeFps / 60f)));
        float settledThreshold = 8f * fpsScale;

        foreach (HumanBodyBones bone in bonesToFilter)
        {
            for (int i = 1; i < targetBuffer.Count - 1; i++)
            {
                if (!targetBuffer[i - 1].boneRotations.ContainsKey(bone) ||
                    !targetBuffer[i].boneRotations.ContainsKey(bone))
                    continue;

                Quaternion prevRot = targetBuffer[i - 1].boneRotations[bone];
                Quaternion currRot = targetBuffer[i].boneRotations[bone];

                float angleDelta = Quaternion.Angle(prevRot, currRot);

                if (angleDelta > shockThreshold)
                {
                    int settledFrameIndex = -1;

                    // Look ahead within turbulence window to find when sensor oscillation subsides
                    for (int j = i + 1; j < targetBuffer.Count && j < i + maxTurbulenceWindow; j++)
                    {
                        if (!targetBuffer[j].boneRotations.ContainsKey(bone) || !targetBuffer[j - 1].boneRotations.ContainsKey(bone)) continue;

                        float futureDelta = Quaternion.Angle(targetBuffer[j - 1].boneRotations[bone], targetBuffer[j].boneRotations[bone]);
                        if (futureDelta < settledThreshold)
                        {
                            settledFrameIndex = j;
                            break;
                        }
                    }

                    if (settledFrameIndex != -1)
                    {
                        Quaternion startValidRot = targetBuffer[i - 1].boneRotations[bone];
                        Quaternion endValidRot = targetBuffer[settledFrameIndex].boneRotations[bone];
                        int framesToFix = settledFrameIndex - (i - 1);

                        for (int k = i; k < settledFrameIndex; k++)
                        {
                            float t = (float)(k - (i - 1)) / framesToFix;
                            t = Mathf.SmoothStep(0f, 1f, t);
                            targetBuffer[k].boneRotations[bone] = Quaternion.Slerp(startValidRot, endValidRot, t);
                        }

                        i = settledFrameIndex - 1; // Advance loop to settled frame
                        eventsFixed++;
                    }
                    else
                    {
                        if (targetBuffer[i + 1].boneRotations.ContainsKey(bone))
                        {
                            targetBuffer[i].boneRotations[bone] = Quaternion.Slerp(
                                targetBuffer[i - 1].boneRotations[bone],
                                targetBuffer[i + 1].boneRotations[bone],
                                0.5f);
                            eventsFixed++;
                        }
                    }
                }
            }
        }

        // -------------------------------------------------------------------------------------------------
        // PASS 2: Zero-Phase 5-Point Gaussian Kinematic Smoothing
        // Eliminates high-frequency IMU tremor, foot strike ripple, and bone wobble without phase lag.
        // -------------------------------------------------------------------------------------------------
        int count = targetBuffer.Count;
        if (count >= 5)
        {
            // Run 2 symmetrical passes for buttery smooth cinematic motion
            for (int pass = 0; pass < 2; pass++)
            {
                // Create snapshot of current pass state to read from (guarantees zero-phase symmetry)
                List<FrameData> snapshot = new List<FrameData>(count);
                for (int f = 0; f < count; f++)
                {
                    snapshot.Add(targetBuffer[f].Clone());
                }

                // 5-point interior frames
                for (int i = 2; i < count - 2; i++)
                {
                    var f_prev2 = snapshot[i - 2];
                    var f_prev1 = snapshot[i - 1];
                    var f_curr  = snapshot[i];
                    var f_next1 = snapshot[i + 1];
                    var f_next2 = snapshot[i + 2];

                    foreach (HumanBodyBones bone in bonesToFilter)
                    {
                        if (f_curr.boneRotations.ContainsKey(bone) &&
                            f_prev1.boneRotations.ContainsKey(bone) &&
                            f_next1.boneRotations.ContainsKey(bone) &&
                            f_prev2.boneRotations.ContainsKey(bone) &&
                            f_next2.boneRotations.ContainsKey(bone))
                        {
                            Quaternion q_p2 = f_prev2.boneRotations[bone];
                            Quaternion q_p1 = f_prev1.boneRotations[bone];
                            Quaternion q_c  = f_curr.boneRotations[bone];
                            Quaternion q_n1 = f_next1.boneRotations[bone];
                            Quaternion q_n2 = f_next2.boneRotations[bone];

                            // Gaussian weights: [0.06, 0.24, 0.40, 0.24, 0.06]
                            Quaternion inner = Quaternion.Slerp(q_p1, q_n1, 0.5f);
                            Quaternion outer = Quaternion.Slerp(q_p2, q_n2, 0.5f);
                            Quaternion wings = Quaternion.Slerp(inner, outer, 0.20f);
                            targetBuffer[i].boneRotations[bone] = Quaternion.Slerp(q_c, wings, 0.60f);
                        }
                    }

                    // Smooth root translation (hip position)
                    if (f_curr.hipPosition != Vector3.zero && f_prev1.hipPosition != Vector3.zero && f_next1.hipPosition != Vector3.zero)
                    {
                        Vector3 innerPos = (f_prev1.hipPosition + f_next1.hipPosition) * 0.5f;
                        Vector3 outerPos = (f_prev2.hipPosition + f_next2.hipPosition) * 0.5f;
                        targetBuffer[i].hipPosition = f_curr.hipPosition * 0.40f + innerPos * 0.48f + outerPos * 0.12f;
                    }

                    // Smooth leg kinematic anchors
                    if (f_curr.rightFootPos != Vector3.zero && f_prev1.rightFootPos != Vector3.zero && f_next1.rightFootPos != Vector3.zero)
                    {
                        targetBuffer[i].rightFootPos = f_curr.rightFootPos * 0.40f + (f_prev1.rightFootPos + f_next1.rightFootPos) * 0.24f + (f_prev2.rightFootPos + f_next2.rightFootPos) * 0.06f;
                    }
                    if (f_curr.rightKneePos != Vector3.zero && f_prev1.rightKneePos != Vector3.zero && f_next1.rightKneePos != Vector3.zero)
                    {
                        targetBuffer[i].rightKneePos = f_curr.rightKneePos * 0.40f + (f_prev1.rightKneePos + f_next1.rightKneePos) * 0.24f + (f_prev2.rightKneePos + f_next2.rightKneePos) * 0.06f;
                    }
                    if (f_curr.rightHipPos != Vector3.zero && f_prev1.rightHipPos != Vector3.zero && f_next1.rightHipPos != Vector3.zero)
                    {
                        targetBuffer[i].rightHipPos = f_curr.rightHipPos * 0.40f + (f_prev1.rightHipPos + f_next1.rightHipPos) * 0.24f + (f_prev2.rightHipPos + f_next2.rightHipPos) * 0.06f;
                    }
                }

                // 3-point boundary frames: index 1 and index count - 2
                int[] edgeIndices = new int[] { 1, count - 2 };
                foreach (int e in edgeIndices)
                {
                    var f_p = snapshot[e - 1];
                    var f_c = snapshot[e];
                    var f_n = snapshot[e + 1];

                    foreach (HumanBodyBones bone in bonesToFilter)
                    {
                        if (f_c.boneRotations.ContainsKey(bone) && f_p.boneRotations.ContainsKey(bone) && f_n.boneRotations.ContainsKey(bone))
                        {
                            Quaternion mid = Quaternion.Slerp(f_p.boneRotations[bone], f_n.boneRotations[bone], 0.5f);
                            targetBuffer[e].boneRotations[bone] = Quaternion.Slerp(f_c.boneRotations[bone], mid, 0.5f);
                        }
                    }

                    if (f_c.hipPosition != Vector3.zero && f_p.hipPosition != Vector3.zero && f_n.hipPosition != Vector3.zero)
                    {
                        targetBuffer[e].hipPosition = f_c.hipPosition * 0.50f + (f_p.hipPosition + f_n.hipPosition) * 0.25f;
                    }
                }
            }
        }
        else
        {
            // Fallback for short clips (3-4 frames): simple 3-point moving average
            for (int i = 1; i < count - 1; i++)
            {
                var prev = targetBuffer[i - 1];
                var curr = targetBuffer[i];
                var next = targetBuffer[i + 1];

                foreach (HumanBodyBones bone in bonesToFilter)
                {
                    if (curr.boneRotations.ContainsKey(bone) && prev.boneRotations.ContainsKey(bone) && next.boneRotations.ContainsKey(bone))
                    {
                        Quaternion mid = Quaternion.Slerp(prev.boneRotations[bone], next.boneRotations[bone], 0.5f);
                        curr.boneRotations[bone] = Quaternion.Slerp(curr.boneRotations[bone], mid, 0.5f);
                    }
                }
                if (curr.hipPosition != Vector3.zero && prev.hipPosition != Vector3.zero && next.hipPosition != Vector3.zero)
                {
                    curr.hipPosition = curr.hipPosition * 0.50f + (prev.hipPosition + next.hipPosition) * 0.25f;
                }
            }
        }

        // -------------------------------------------------------------------------------------------------
        // PASS 3: Ground Plane Penetration Clamping & Foot Floor Adaptation
        // Resolves any foot, toe, or heel clipping below the pitch ground plane (Y = 0f)
        // -------------------------------------------------------------------------------------------------
        float groundElevation = 0f;
        float footHeightOffset = 0.08f; // Ankle joint to sole bottom (calibrated for humanoid rig)
        float toeHeightOffset = 0.025f; // Toe base to sole bottom

        for (int i = 0; i < count; i++)
        {
            var frame = targetBuffer[i];
            float lowestContact = float.MaxValue;

            if (frame.leftFootPos != Vector3.zero)
                lowestContact = Mathf.Min(lowestContact, frame.leftFootPos.y - footHeightOffset);
            if (frame.rightFootPos != Vector3.zero)
                lowestContact = Mathf.Min(lowestContact, frame.rightFootPos.y - footHeightOffset);
            if (frame.leftToesPos != Vector3.zero)
                lowestContact = Mathf.Min(lowestContact, frame.leftToesPos.y - toeHeightOffset);
            if (frame.rightToesPos != Vector3.zero)
                lowestContact = Mathf.Min(lowestContact, frame.rightToesPos.y - toeHeightOffset);

            // If any contact point penetrated underground, lift the root pelvis and contact points
            if (lowestContact < groundElevation)
            {
                float penetration = groundElevation - lowestContact;
                frame.hipPosition.y += penetration;
                if (frame.leftFootPos != Vector3.zero) frame.leftFootPos.y += penetration;
                if (frame.rightFootPos != Vector3.zero) frame.rightFootPos.y += penetration;
                if (frame.leftToesPos != Vector3.zero) frame.leftToesPos.y += penetration;
                if (frame.rightToesPos != Vector3.zero) frame.rightToesPos.y += penetration;
            }
        }

        // Smooth hip vertical elevation trajectory across transitions so ground adaptation is seamless
        for (int i = 1; i < count - 1; i++)
        {
            float prevY = targetBuffer[i - 1].hipPosition.y;
            float currY = targetBuffer[i].hipPosition.y;
            float nextY = targetBuffer[i + 1].hipPosition.y;
            targetBuffer[i].hipPosition.y = Mathf.Max(currY, currY * 0.5f + (prevY + nextY) * 0.25f);
        }

        Debug.Log($"[KinematicRingBuffer] BeautifyBuffer complete: Fixed {eventsFixed} shock spikes, applied 5-point zero-phase Gaussian smoothing and ground contact floor clamping on {count} frames.");
        return eventsFixed;
    }

    public void ResetBuffer()
    {
        StopAllCoroutines();
        buffer.Clear();
        LastRawSnapshot?.Clear();
        LastPolishedSnapshot?.Clear();
        autoKeyPoses?.Clear();
        sampleTimer = 0f;
        isManualRecording = false;
        isRecordingCoach = false;
        isArmed = false;
        hasWoundUp = false;
        isOverrunning = false;
        currentOverrunCount = 0;
        impactFrameIndex = -1;
        IsRecording = true;
    }

    public void StartRecordingUI(bool isCoach = false)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!enabled) enabled = true;

        if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
        if (replayManager != null)
        {
            if (!replayManager.gameObject.activeSelf) replayManager.gameObject.SetActive(true);
            if (!replayManager.enabled) replayManager.enabled = true;
            replayManager.EnsureAvatarReferences();

            if (replayManager.isReviewMode)
            {
                replayManager.ExitReviewMode();
            }
            if (replayManager.replayAvatarAnimator != null &&
                replayManager.liveAvatar != null &&
                replayManager.replayAvatarAnimator.gameObject != replayManager.liveAvatar)
            {
                replayManager.replayAvatarAnimator.gameObject.SetActive(false);
            }
            if (replayManager.rawReplayAvatar != null)
            {
                replayManager.rawReplayAvatar.gameObject.SetActive(false);
            }
            if (replayManager.liveAvatar != null)
            {
                Transform t = replayManager.liveAvatar.transform;
                while (t != null)
                {
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                    t = t.parent;
                }
            }
            if (replayManager.mocopiReceiver != null)
            {
                if (!replayManager.mocopiReceiver.gameObject.activeSelf) replayManager.mocopiReceiver.gameObject.SetActive(true);
                if (!replayManager.mocopiReceiver.enabled) replayManager.mocopiReceiver.enabled = true;
            }
            if (replayManager.mocopiAvatarScript != null)
            {
                if (!replayManager.mocopiAvatarScript.gameObject.activeSelf) replayManager.mocopiAvatarScript.gameObject.SetActive(true);
                if (replayManager.mocopiAvatarScript is Mocopi.Receiver.MocopiAvatar mocopi)
                {
                    mocopi.IsLockSkeletonUpdate = false;
                }
                if (!replayManager.mocopiAvatarScript.enabled)
                {
                    replayManager.mocopiAvatarScript.enabled = true;
                }
            }
        }

        // Also directly unlock any MocopiAvatar & MocopiSimpleReceiver in the scene
        var directReceiver = FindFirstObjectByType<Mocopi.Receiver.MocopiSimpleReceiver>(FindObjectsInactive.Include);
        if (directReceiver != null)
        {
            if (!directReceiver.gameObject.activeSelf) directReceiver.gameObject.SetActive(true);
            if (!directReceiver.enabled) directReceiver.enabled = true;
        }
        var directMocopi = FindFirstObjectByType<Mocopi.Receiver.MocopiAvatar>(FindObjectsInactive.Include);
        if (directMocopi != null)
        {
            Transform mt = directMocopi.transform;
            while (mt != null)
            {
                if (!mt.gameObject.activeSelf) mt.gameObject.SetActive(true);
                mt = mt.parent;
            }
            directMocopi.IsLockSkeletonUpdate = false;
            if (!directMocopi.enabled) directMocopi.enabled = true;
        }

        var allMocopiAvatars = Mocopi.Receiver.MocopiAvatar.Avatars;
        for (int i = 0; i < allMocopiAvatars.Count; i++)
        {
            var avatar = allMocopiAvatars[i];
            if (avatar == null) continue;
            avatar.IsLockSkeletonUpdate = false;
            if (!avatar.enabled) avatar.enabled = true;
        }

        playerAnimator = ResolveLivePlayerAnimator();
        if (playerAnimator != null)
        {
            Transform t = playerAnimator.transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t = t.parent;
            }
            if (!playerAnimator.enabled) playerAnimator.enabled = true;
            playerAnimator.speed = 1f;
        }

        buffer.Clear();
        LastRawSnapshot?.Clear();
        LastPolishedSnapshot?.Clear();
        autoKeyPoses?.Clear();
        sampleTimer = 0f;
        isRecordingCoach = isCoach;
        isManualRecording = true;
        IsRecording = true;
        isArmed = false;
        isOverrunning = false;
        currentOverrunCount = 0;
        impactFrameIndex = -1;
        hasWoundUp = false;

        if (replayManager != null)
        {
            replayManager.SetCoachMode(isCoach);
        }

        ApplyRecordingFrameRateOverride();

        // Immediately capture Frame 0 so recording begins with valid motion data on press
        SampleCurrentFrame();

        Debug.Log($"[RingBuffer] Manual Recording Started @ {targetFPS:F0} FPS (Target: {(isRecordingCoach ? "Coach Standard" : "Trainee Attempt")}, Animator: {(playerAnimator != null ? playerAnimator.gameObject.name : "None")}). Initial frame sampled.");
    }

    public void StopRecordingUI(bool? isCoachOverride = null)
    {
        bool asCoach = isCoachOverride.HasValue ? isCoachOverride.Value : isRecordingCoach;
        IsRecording = false;
        isManualRecording = false;
        isOverrunning = false;
        currentOverrunCount = 0;
        RestoreRecordingFrameRateOverride();

        if (buffer.Count == 0)
        {
            SampleCurrentFrame();
        }

        if (buffer.Count == 0)
        {
            Debug.LogWarning("[RingBuffer] Stop called but buffer has 0 frames!");
            return;
        }

        float fps = targetFPS > 0 ? targetFPS : 60f;

        // Pad ultra-short recordings (< 0.5s) up to 0.5s of frames so playback and timeline scrubbing always have a smooth range
        int minFrames = Mathf.Max(30, Mathf.RoundToInt(0.5f * fps));
        if (buffer.Count < minFrames)
        {
            float dt = 1f / fps;
            var last = buffer[buffer.Count - 1];
            float baseTime = last.timeStamp;
            int needed = minFrames - buffer.Count;
            for (int p = 1; p <= needed; p++)
            {
                var padded = last.Clone();
                padded.timeStamp = baseTime + p * dt;
                buffer.Add(padded);
            }
        }

        Debug.Log($"[RingBuffer] Manual Recording Stopped ({buffer.Count} frames, Target: {(asCoach ? "Coach" : "Trainee")}). Processing for review...");

        // Clone raw buffer before smoothing
        List<FrameData> rawSnapshot = new List<FrameData>(buffer.Count);
        for (int i = 0; i < buffer.Count; i++)
        {
            rawSnapshot.Add(buffer[i].Clone());
        }

        LastRawSnapshot = new List<FrameData>(rawSnapshot);

        // Filter and smooth sensor spikes
        BeautifyBuffer(buffer);
        List<FrameData> polishedBuffer = new List<FrameData>(buffer.Count);
        for (int i = 0; i < buffer.Count; i++)
        {
            polishedBuffer.Add(buffer[i].Clone());
        }
        LastPolishedSnapshot = polishedBuffer;

        // Calculate distinct phase keyframes across the clip
        int count = buffer.Count;
        int runUp = 0;
        int windUp = Mathf.Clamp(count / 4, Mathf.Min(1, count - 1), Mathf.Max(0, count - 1));
        int impact = Mathf.Clamp(count / 2, Mathf.Min(windUp + 1, count - 1), Mathf.Max(0, count - 1));
        int followThru = Mathf.Max(0, count - 1);

        if (impactFrameIndex >= 0 && impactFrameIndex < count)
        {
            impact = Mathf.Clamp(impactFrameIndex, 0, count - 1);
            windUp = Mathf.Clamp(FindWindUpIndex(impact), 0, impact);
            runUp = Mathf.Clamp(windUp - (int)(fps * 1.0f), 0, windUp);
        }

        // Generate auto key poses
        autoKeyPoses.Clear();
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 1,
            name = "Run-Up",
            description = "Approach and initial step",
            stageType = LeSoCo.Serialization.KeyPoseStageType.RunUp.ToString(),
            frameIndex = runUp,
            timeStamp = (float)runUp / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = runUp
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 2,
            name = "Wind-Up",
            description = "Max knee bend before acceleration",
            stageType = LeSoCo.Serialization.KeyPoseStageType.WindUp.ToString(),
            frameIndex = windUp,
            timeStamp = (float)windUp / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = windUp
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 3,
            name = "Impact",
            description = "Ball contact instant",
            stageType = LeSoCo.Serialization.KeyPoseStageType.Impact.ToString(),
            frameIndex = impact,
            timeStamp = (float)impact / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = impact
        });
        autoKeyPoses.Add(new LeSoCo.Serialization.KeyPoseData
        {
            poseID = 4,
            name = "Follow-Through",
            description = "Deceleration and landing balance",
            stageType = LeSoCo.Serialization.KeyPoseStageType.FollowThrough.ToString(),
            frameIndex = followThru,
            timeStamp = (float)followThru / fps,
            autoDetected = true,
            confirmedByCoach = false,
            coachReferenceFrame = followThru
        });

        if (replayManager == null) replayManager = GetComponent<ReplayManager>() ?? FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
        var fileManager = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>(FindObjectsInactive.Include);

        if (asCoach)
        {
            if (fileManager != null)
            {
                var meta = new LeSoCo.Serialization.ClipMetadata
                {
                    title = $"Coach_{System.DateTime.Now:HHmmss}",
                    athleteName = "Coach",
                    isCoachStandard = true,
                    fps = fps,
                    durationSeconds = (float)buffer.Count / fps,
                    sensorCount = 12,
                    appVersion = "LeSoCo_v4.0.0"
                };
                var clip = LeSoCo.Serialization.LeSoCoClip.CreateFromBuffer(buffer, meta, rawSnapshot, autoKeyPoses);
                fileManager.SetCurrentCoachStandard(clip);
            }

            if (replayManager != null)
            {
                replayManager.SetCoachBuffer(buffer, false, rawSnapshot);
                replayManager.StartManualReview();
            }
        }
        else
        {
            if (fileManager != null)
            {
                var meta = new LeSoCo.Serialization.ClipMetadata
                {
                    title = $"Attempt_{System.DateTime.Now:HHmmss}",
                    athleteName = "Athlete",
                    isCoachStandard = false,
                    fps = fps,
                    durationSeconds = (float)buffer.Count / fps,
                    sensorCount = 12,
                    appVersion = "LeSoCo_v4.0.0"
                };
                var clip = LeSoCo.Serialization.LeSoCoClip.CreateFromBuffer(buffer, meta, rawSnapshot, autoKeyPoses);
                fileManager.SetCurrentTraineeAttempt(clip);
            }

            if (replayManager != null)
            {
                replayManager.PrepareReviewData(buffer, rawSnapshot, runUp, windUp, impact, followThru);
                replayManager.StartManualReview();
            }
        }

        var replayPanel = FindFirstObjectByType<LeSoCo.UI.ReplayControllerPanel>(FindObjectsInactive.Include);
        if (replayPanel != null)
        {
            replayPanel.RefreshAnnotationNavigation();
            replayPanel.RebuildTimelineMarkers();
            replayPanel.UpdateLoadedStatusBar();
        }
    }

    /// <summary>
    /// Adds a manual key pose (up to 5 max per clip) from the JVC jog wheel scrubber or UI controls.
    /// </summary>
    public LeSoCo.Serialization.KeyPoseData AddManualPose(int frameIndex, string name = "", string description = "", LeSoCo.Serialization.KeyPoseStageType stage = LeSoCo.Serialization.KeyPoseStageType.Custom)
    {
        var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>();
        var clip = fileMgr != null ? fileMgr.EnsureSessionAttempt() : null;

        int currentPoseCount = (clip != null && clip.keyPoses != null) ? clip.keyPoses.Count : autoKeyPoses.Count;
        if (currentPoseCount >= LeSoCo.Serialization.LeSoCoClip.MAX_KEY_POSES_PER_CLIP)
        {
            Debug.LogWarning($"[KinematicRingBuffer] Cannot add pose: Maximum {LeSoCo.Serialization.LeSoCoClip.MAX_KEY_POSES_PER_CLIP} key poses reached.");
            return null;
        }

        int targetFrame = Mathf.Clamp(frameIndex, 0, buffer.Count > 0 ? buffer.Count - 1 : frameIndex);
        float timeStamp = (targetFPS > 0f) ? ((float)targetFrame / targetFPS) : ((float)targetFrame / 60f);

        var newPose = new LeSoCo.Serialization.KeyPoseData
        {
            poseID = currentPoseCount + 1,
            name = string.IsNullOrEmpty(name) ? $"Pose #{currentPoseCount + 1}" : name,
            description = string.IsNullOrEmpty(description) ? $"Manual pose tagged at frame {targetFrame}" : description,
            stageType = stage.ToString(),
            frameIndex = targetFrame,
            timeStamp = timeStamp,
            autoDetected = false,
            confirmedByCoach = true,
            coachReferenceFrame = targetFrame
        };

        if (clip != null)
        {
            if (clip.keyPoses == null) clip.keyPoses = new List<LeSoCo.Serialization.KeyPoseData>();
            clip.keyPoses.Add(newPose);
        }
        autoKeyPoses.Add(newPose);

        Debug.Log($"[KinematicRingBuffer] Added manual key pose '{newPose.name}' at frame {targetFrame}.");
        return newPose;
    }

    /// <summary>
    /// Polishes motion data while permanently preserving the raw snapshot.
    /// </summary>
    public int PolishLastSnapshot()
    {
        int count = 0;
        if (LastPolishedSnapshot != null && LastPolishedSnapshot.Count > 0)
        {
            count = BeautifyBuffer(LastPolishedSnapshot);
            Debug.Log($"[KinematicRingBuffer] Polished last snapshot ({LastPolishedSnapshot.Count} frames, {count} spikes fixed) while preserving raw motion.");
        }
        else if (buffer.Count > 0)
        {
            count = BeautifyBuffer(buffer);
            Debug.Log($"[KinematicRingBuffer] Polished active buffer ({buffer.Count} frames, {count} spikes fixed).");
        }
        return count;
    }

    public void ArmSystemForKick()
    {
        StartCoroutine(ArmingRoutine());
    }

    private System.Collections.IEnumerator ArmingRoutine()
    {
        Debug.Log("? Calibrating MoCap Stream. Please hold still for 3 seconds...");
        isArmed = false;

        yield return new WaitForSeconds(3.0f);

        buffer.Clear();
        isArmed = true;
        hasWoundUp = false;
        Debug.Log("?? SYSTEM ARMED. Perform your kick whenever you are ready!");
    }
}
