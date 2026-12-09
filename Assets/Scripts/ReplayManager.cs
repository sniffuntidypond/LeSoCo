using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class ReplayManager : MonoBehaviour
{

    [Header("Timeline Sync (Automated)")]
    [Tooltip("Drag the professional animation clip here to auto-extract timestamps")]
    public AnimationClip currentCoachClip;
    private AnimationClip defaultCoachClip;

    // These are now hidden from the Inspector! The script handles them automatically.
    private float coachStartTime = 0.0f;
    private float coachWindUpTime = 0.0f;
    private float coachImpactTime = 0.0f;
    private float coachFollowThruTime = 0.0f;

    // We will store the student's frame boundaries here
    private int windUpFrame;
    private int impactFrame;


    [Header("Mocopi Overrides")]
    [Tooltip("Drag the Mocopi script attached to your 3D Avatar here (e.g. MocopiAvatar)")]
    public Behaviour mocopiAvatarScript;

    [Header("System References")]
    public KinematicRingBuffer dataBuffer;
    public GhostPoseVisualizer ghostVisualizer;
    public Animator playerAnimator;
    public KinematicAnnotator annotator;

    [Tooltip("Drag your MocopiSimpleReceiver component here so the script can disable it.")]
    public Behaviour mocopiReceiver;

    [Header("Playback Settings")]
    public float playbackSpeedMultiplier = 1.0f;
    public bool isPlaying = false;
    private float floatFrameIndex = 0f;

    [Header("Coach Replay Data")]
    public List<KinematicRingBuffer.FrameData> coachBuffer = new List<KinematicRingBuffer.FrameData>();
    private List<KinematicRingBuffer.FrameData> filteredCoachBuffer;
    private List<KinematicRingBuffer.FrameData> rawCoachBuffer;
    public List<KinematicRingBuffer.FrameData> FilteredCoachBuffer => filteredCoachBuffer;
    public List<KinematicRingBuffer.FrameData> RawCoachBuffer => rawCoachBuffer;

    public void SetCoachBuffer(List<KinematicRingBuffer.FrameData> frames, bool forceReviewUpdate = false, List<KinematicRingBuffer.FrameData> rawFrames = null)
    {
        if (frames == null || frames.Count == 0) return;
        filteredCoachBuffer = new List<KinematicRingBuffer.FrameData>(frames.Count);
        foreach (var f in frames) filteredCoachBuffer.Add(f.Clone());

        if (rawFrames != null && rawFrames.Count > 0)
        {
            rawCoachBuffer = new List<KinematicRingBuffer.FrameData>(rawFrames.Count);
            foreach (var f in rawFrames) rawCoachBuffer.Add(f.Clone());
        }
        else
        {
            rawCoachBuffer = new List<KinematicRingBuffer.FrameData>(filteredCoachBuffer.Count);
            foreach (var f in filteredCoachBuffer) rawCoachBuffer.Add(f.Clone());
        }

        coachBuffer = showingRawData ? rawCoachBuffer : filteredCoachBuffer;
        Debug.Log($"[ReplayManager] Coach buffer updated with {coachBuffer.Count} frames (Raw frames: {rawCoachBuffer?.Count}).");

        if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null)
        {
            ghostVisualizer.ghostAnimator.enabled = false;
        }

        var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance;
        bool hasTrainee = fileMgr != null && fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.frames != null && fileMgr.CurrentTraineeAttempt.frames.Count > 0;

        if (IsCoachModeActive())
        {
            minFrame = 0;
            maxFrame = Mathf.Max(1, coachBuffer.Count - 1);
            currentFrame = 0;
            floatFrameIndex = 0f;
            if (timelineSlider != null)
            {
                timelineSlider.minValue = minFrame;
                timelineSlider.maxValue = maxFrame;
                timelineSlider.interactable = maxFrame > minFrame;
                timelineSlider.SetValueWithoutNotify(0);
            }
            ScrubToFrame(0);
        }
        else if (reviewBuffer != null && reviewBuffer.Count > 0)
        {
            maxFrame = Mathf.Max(maxFrame, Mathf.Max(1, coachBuffer.Count - 1));
        }
    }

    [Header("Scrubber Data")]
    public bool isReviewMode = false;
    private List<KinematicRingBuffer.FrameData> reviewBuffer;
    private List<KinematicRingBuffer.FrameData> filteredBuffer;
    private List<KinematicRingBuffer.FrameData> rawBuffer;
    public List<KinematicRingBuffer.FrameData> ReviewBuffer => reviewBuffer;
    public List<KinematicRingBuffer.FrameData> FilteredBuffer => filteredBuffer;
    public List<KinematicRingBuffer.FrameData> RawBuffer => rawBuffer;
    public bool showingRawData = false;
    public bool hasPolishedTrack = false;
    public int minFrame, maxFrame, currentFrame;


    // This is called by the KinematicRingBuffer when it locks the data


    [Header("Timeline UI")]
    public UnityEngine.UI.Slider timelineSlider;
    public GameObject balloonPrefab;
    public Transform balloonContainer;
    private List<GameObject> activeBalloons = new List<GameObject>();


    // 1. SILENTLY PREPARE THE DATA (Called by the Buffer)
    public void PrepareReviewData(List<KinematicRingBuffer.FrameData> fullBuffer, List<KinematicRingBuffer.FrameData> rawBuf, int runUp, int windUp, int impact, int followThru)
    {
        filteredBuffer = new List<KinematicRingBuffer.FrameData>();
        if (fullBuffer != null)
        {
            foreach (var f in fullBuffer) filteredBuffer.Add(f.Clone());
        }

        rawBuffer = new List<KinematicRingBuffer.FrameData>();
        if (rawBuf != null && rawBuf.Count > 0)
        {
            foreach (var f in rawBuf) rawBuffer.Add(f.Clone());
        }
        else if (filteredBuffer.Count > 0)
        {
            foreach (var f in filteredBuffer) rawBuffer.Add(f.Clone());
        }

        reviewBuffer = showingRawData ? rawBuffer : filteredBuffer;
        hasPolishedTrack = fullBuffer != null && rawBuf != null && fullBuffer != rawBuf;
        minFrame = runUp;
        windUpFrame = windUp;       // <-- SAVE BLOCK 1 BOUNDARY
        impactFrame = impact;       // <-- SAVE BLOCK 2 BOUNDARY
        maxFrame = followThru;

        if (maxFrame <= minFrame)
        {
            minFrame = 0;
            maxFrame = Mathf.Max(1, filteredBuffer.Count - 1);
        }

        currentFrame = Mathf.Clamp(windUpFrame, minFrame, maxFrame);
        floatFrameIndex = currentFrame;
    }

    // 2. ENTER COACH MODE (Called when you click the Dashboard button)

    [Header("The Avatar Swap")]
    [Tooltip("The original avatar that streams Mocopi")]
    public GameObject liveAvatar;
    [Tooltip("The Animator of the duplicated dummy avatar (Filtered Data)")]
    public Animator replayAvatarAnimator;
    [Tooltip("The Animator of the raw data avatar (Hidden by default)")]
    public Animator rawReplayAvatar;


    [Header("Ghost Alignment")]
    [Tooltip("The empty GameObject that holds the Coach Ghost")]
    public Transform ghostContainer;

    [Tooltip("Add rotation to the container to match the player (e.g., Y = 180)")]
    public Vector3 coachRotationOffset = new Vector3(0, 180, 0);

    [Header("Avatar Orientation Correction")]
    [Tooltip("Pitch offset applied to Hips bone if needed (default Vector3.zero for upright mocopi playback)")]
    public Vector3 hipsRotationOffset = Vector3.zero;

    [Tooltip("Distance to pull the coach away in Side-by-Side mode")]
    public float sideBySideDistance = 1.2f;
    public bool isSideBySide = false;

    [Header("Mode State")]
    [Tooltip("When true (Coach Mode), the solid character model is shown. When false (Trainee Mode), the ghost character model is shown.")]
    public bool isCoachMode = true;
    private bool wasCoachModeLastFrame = true;
    private LeSoCo.UI.RecordingDashboardPanel cachedDashboard;
    private Vector3 solidHomePosition;
    private Quaternion solidHomeRotation = Quaternion.identity;
    private bool hasCapturedSolidHome = false;
    private bool replayAnimatorResolvedAsFallback = false;

    private bool HasSeparateReplayAvatar()
    {
        return replayAvatarAnimator != null && liveAvatar != null && replayAvatarAnimator.gameObject != liveAvatar;
    }

    private static readonly HumanBodyBones[] CachedHumanBones = BuildHumanBonesCache();

    private static HumanBodyBones[] BuildHumanBonesCache()
    {
        var values = (HumanBodyBones[])System.Enum.GetValues(typeof(HumanBodyBones));
        var list = new List<HumanBodyBones>(values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] != HumanBodyBones.LastBone)
            {
                list.Add(values[i]);
            }
        }
        return list.ToArray();
    }

    private void Awake()
    {
        if (defaultCoachClip == null && currentCoachClip != null)
        {
            defaultCoachClip = currentCoachClip;
        }

        // Guard: If legacy serialized scene has the 90-degree pitch offset that knocked avatars horizontal, reset it
        if (hipsRotationOffset == new Vector3(90f, 0f, 0f))
        {
            hipsRotationOffset = Vector3.zero;
        }

        EnsureAvatarReferences();
        SanitizeGhostContainer();
        wasCoachModeLastFrame = IsCoachModeActive();
        ApplyCharacterVisibility();
    }

    private void CaptureSolidHomeIfNeeded()
    {
        if (hasCapturedSolidHome) return;
        Transform solidRoot = GetSolidAvatarTransform();
        if (solidRoot != null)
        {
            solidHomePosition = solidRoot.position;
            solidHomeRotation = solidRoot.rotation;
            hasCapturedSolidHome = true;
        }
    }

    private Transform GetSolidAvatarTransform()
    {
        if (isReviewMode && replayAvatarAnimator != null) return replayAvatarAnimator.transform;
        if (liveAvatar != null) return liveAvatar.transform;
        if (replayAvatarAnimator != null) return replayAvatarAnimator.transform;
        if (playerAnimator != null) return playerAnimator.transform;
        return null;
    }

    public Animator GetActivePrimaryAnimator()
    {
        EnsureAvatarReferences();
        if (IsCoachModeActive())
        {
            if (isReviewMode && replayAvatarAnimator != null) return replayAvatarAnimator;
            return playerAnimator != null ? playerAnimator : replayAvatarAnimator;
        }

        if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null)
        {
            return ghostVisualizer.ghostAnimator;
        }
        return replayAvatarAnimator != null ? replayAvatarAnimator : playerAnimator;
    }

    public bool IsCoachModeActive()
    {
        if (cachedDashboard == null)
        {
            cachedDashboard = FindFirstObjectByType<LeSoCo.UI.RecordingDashboardPanel>(FindObjectsInactive.Include);
        }
        if (cachedDashboard != null)
        {
            isCoachMode = (cachedDashboard.currentTargetMode == LeSoCo.UI.RecordingDashboardPanel.RecordTargetMode.Coach);
            return isCoachMode;
        }
        if (dataBuffer != null && dataBuffer.isManualRecording)
        {
            return dataBuffer.isRecordingCoach;
        }
        return isCoachMode;
    }

    /// <summary>
    /// Ghost character model represents the Trainee and is visible whenever Trainee Mode is active.
    /// </summary>
    public bool ShouldShowGhost()
    {
        return !IsCoachModeActive();
    }

    /// <summary>
    /// Solid character model represents the Coach: visible in Coach Mode, or in Trainee Mode only when Side-by-Side Comparison is active.
    /// </summary>
    public bool ShouldShowSolidCharacter()
    {
        if (IsCoachModeActive()) return true;
        return isReviewMode && isSideBySide;
    }

    private bool IsProtectedNonGhostObject(GameObject obj)
    {
        if (obj == null) return true;
        if (obj == gameObject || transform.IsChildOf(obj.transform)) return true;
        if (liveAvatar != null && (obj == liveAvatar || liveAvatar.transform.IsChildOf(obj.transform))) return true;
        if (replayAvatarAnimator != null && (obj == replayAvatarAnimator.gameObject || replayAvatarAnimator.transform.IsChildOf(obj.transform))) return true;
        if (playerAnimator != null && (obj == playerAnimator.gameObject || playerAnimator.transform.IsChildOf(obj.transform))) return true;
        return false;
    }

    private bool IsAnyGhostObjectActive()
    {
        if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null)
        {
            GameObject animGO = ghostVisualizer.ghostAnimator.gameObject;
            if (!IsProtectedNonGhostObject(animGO))
            {
                bool containerOk = ghostContainer == null || IsProtectedNonGhostObject(ghostContainer.gameObject) || ghostContainer.gameObject.activeSelf;
                return animGO.activeSelf && containerOk;
            }
        }
        if (ghostContainer != null && !IsProtectedNonGhostObject(ghostContainer.gameObject) && ghostContainer.gameObject.activeSelf)
        {
            return true;
        }
        if (ghostVisualizer != null && !IsProtectedNonGhostObject(ghostVisualizer.gameObject) && ghostVisualizer.gameObject.activeSelf)
        {
            return true;
        }
        return false;
    }

    private bool IsSolidCharacterRenderersEnabled()
    {
        GameObject root = (isReviewMode && replayAvatarAnimator != null)
            ? replayAvatarAnimator.gameObject
            : (liveAvatar != null ? liveAvatar : (replayAvatarAnimator != null ? replayAvatarAnimator.gameObject : null));
        if (root == null) return true;
        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null) return smr.enabled;
        var mr = root.GetComponentInChildren<MeshRenderer>(true);
        if (mr != null && mr.GetComponentInParent<LeSoCo.UI.Annotation3DMarker>(true) == null) return mr.enabled;
        return true;
    }

    /// <summary>
    /// Shows or hides the solid Coach character meshes and surface hitboxes WITHOUT deactivating liveAvatar,
    /// keeping MocopiAvatar UDP streaming and KinematicRingBuffer bone sampling active at all times.
    /// </summary>
    public void SetSolidCharacterVisible(bool visible)
    {
        EnsureAvatarReferences();
        SetAvatarRenderersAndHitboxes(liveAvatar, visible);
        if (replayAvatarAnimator != null && replayAvatarAnimator.gameObject != liveAvatar)
        {
            SetAvatarRenderersAndHitboxes(replayAvatarAnimator.gameObject, visible);
        }
        if (!visible && rawReplayAvatar != null)
        {
            rawReplayAvatar.gameObject.SetActive(false);
        }
    }

    private void SetAvatarRenderersAndHitboxes(GameObject avatarRoot, bool visible)
    {
        if (avatarRoot == null) return;
        if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null && avatarRoot == ghostVisualizer.ghostAnimator.gameObject) return;
        if (ghostContainer != null && avatarRoot == ghostContainer.gameObject) return;

        var renderers = avatarRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            if (r.GetComponentInParent<LeSoCo.UI.Annotation3DMarker>(true) != null) continue;
            if (annotator != null && r == annotator.playerLineRenderer) continue;
            r.enabled = visible;
        }

        var surfaces = avatarRoot.GetComponentsInChildren<LeSoCo.UI.CharacterModelSurface>(true);
        for (int i = 0; i < surfaces.Length; i++)
        {
            if (surfaces[i] == null) continue;
            var col = surfaces[i].GetComponent<Collider>();
            if (col != null) col.enabled = visible;
        }
    }

    public void SetGhostVisible(bool visible)
    {
        SanitizeGhostContainer();

        if (!visible)
        {
            if (ghostVisualizer != null && !IsProtectedNonGhostObject(ghostVisualizer.gameObject))
            {
                ghostVisualizer.gameObject.SetActive(false);
            }
            if (ghostContainer != null && !IsProtectedNonGhostObject(ghostContainer.gameObject))
            {
                ghostContainer.gameObject.SetActive(false);
            }
            if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null && !IsProtectedNonGhostObject(ghostVisualizer.ghostAnimator.gameObject))
            {
                ghostVisualizer.ghostAnimator.gameObject.SetActive(false);
            }
            if (annotator != null)
            {
                annotator.HideComparisonOverlay();
            }
            return;
        }

        if (ghostVisualizer != null)
        {
            if (!IsProtectedNonGhostObject(ghostVisualizer.gameObject))
            {
                ghostVisualizer.gameObject.SetActive(true);
            }
            if (ghostContainer != null && !IsProtectedNonGhostObject(ghostContainer.gameObject))
            {
                ghostContainer.gameObject.SetActive(true);
            }
            if (ghostVisualizer.ghostAnimator != null && !IsProtectedNonGhostObject(ghostVisualizer.ghostAnimator.gameObject))
            {
                ghostVisualizer.ghostAnimator.gameObject.SetActive(true);
                ghostVisualizer.ghostAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                ghostVisualizer.ghostAnimator.enabled = false;
                LeSoCo.UI.CharacterHitboxHelper.EnsureCharacterColliders();
                SetAvatarCollidersEnabled(ghostVisualizer.ghostAnimator.gameObject, true);
            }
        }
    }

    private static void SetAvatarCollidersEnabled(GameObject avatarRoot, bool enabledState)
    {
        if (avatarRoot == null) return;
        var surfaces = avatarRoot.GetComponentsInChildren<LeSoCo.UI.CharacterModelSurface>(true);
        for (int i = 0; i < surfaces.Length; i++)
        {
            if (surfaces[i] == null) continue;
            var col = surfaces[i].GetComponent<Collider>();
            if (col != null) col.enabled = enabledState;
        }
    }

    public void ApplyCharacterVisibility()
    {
        EnsureAvatarReferences();
        CaptureSolidHomeIfNeeded();

        if (HasSeparateReplayAvatar())
        {
            if (isReviewMode)
            {
                if (liveAvatar.activeSelf) liveAvatar.SetActive(false);
                if (!replayAvatarAnimator.gameObject.activeSelf) replayAvatarAnimator.gameObject.SetActive(true);
                if (replayAvatarAnimator.enabled) replayAvatarAnimator.enabled = false;
            }
            else
            {
                if (replayAvatarAnimator.gameObject.activeSelf) replayAvatarAnimator.gameObject.SetActive(false);
                if (!liveAvatar.activeSelf) liveAvatar.SetActive(true);
            }
        }

        bool showSolid = ShouldShowSolidCharacter();
        bool showGhost = ShouldShowGhost();

        SetSolidCharacterVisible(showSolid);
        SetGhostVisible(showGhost);

        // Anchor solid avatar back to home position unless actively comparing side-by-side in Trainee review
        if (!(isReviewMode && !IsCoachModeActive() && isSideBySide))
        {
            ResetSolidToHomeTransform();
        }

        if (showGhost)
        {
            AlignGhost();
            if (!isReviewMode)
            {
                MirrorLivePoseToGhost();
            }
        }
    }

    private void ResetSolidToHomeTransform()
    {
        if (!hasCapturedSolidHome) return;
        if (liveAvatar != null)
        {
            liveAvatar.transform.position = solidHomePosition;
            liveAvatar.transform.rotation = solidHomeRotation;
        }
        if (replayAvatarAnimator != null && (liveAvatar == null || replayAvatarAnimator.gameObject != liveAvatar))
        {
            replayAvatarAnimator.transform.position = solidHomePosition;
            replayAvatarAnimator.transform.rotation = solidHomeRotation;
        }
    }

    /// <summary>
    /// Mirrors live Mocopi / idle bone transforms from the hidden live Animator onto the visible Ghost Trainee avatar.
    /// </summary>
    private void MirrorLivePoseToGhost()
    {
        if (ghostVisualizer == null || ghostVisualizer.ghostAnimator == null) return;
        Animator srcAnim = playerAnimator != null ? playerAnimator : replayAvatarAnimator;
        Animator dstAnim = ghostVisualizer.ghostAnimator;
        if (srcAnim == null || dstAnim == null || srcAnim == dstAnim) return;

        if (dstAnim.enabled) dstAnim.enabled = false;

        Transform srcHips = srcAnim.GetBoneTransform(HumanBodyBones.Hips);
        Transform dstHips = dstAnim.GetBoneTransform(HumanBodyBones.Hips);
        if (srcHips != null && dstHips != null)
        {
            dstHips.localPosition = srcHips.localPosition;
        }

        for (int i = 0; i < CachedHumanBones.Length; i++)
        {
            HumanBodyBones bone = CachedHumanBones[i];
            Transform sBone = srcAnim.GetBoneTransform(bone);
            Transform dBone = dstAnim.GetBoneTransform(bone);
            if (sBone != null && dBone != null)
            {
                dBone.localRotation = sBone.localRotation;
            }
        }

        if (dstHips != null)
        {
            EnforceGroundContact(dstAnim, dstHips);
        }
    }

    public void SetCoachMode(bool coachMode)
    {
        isCoachMode = coachMode;
        wasCoachModeLastFrame = coachMode;
        isSideBySide = false;

        ApplyCharacterVisibility();

        if (isReviewMode)
        {
            int activeCount = coachMode
                ? ((coachBuffer != null) ? coachBuffer.Count : 0)
                : ((reviewBuffer != null) ? reviewBuffer.Count : 0);

            if (activeCount > 0)
            {
                minFrame = 0;
                maxFrame = Mathf.Max(1, activeCount - 1);
                currentFrame = Mathf.Clamp(currentFrame, minFrame, maxFrame);
                floatFrameIndex = currentFrame;
                if (timelineSlider != null)
                {
                    timelineSlider.minValue = minFrame;
                    timelineSlider.maxValue = maxFrame;
                    timelineSlider.interactable = maxFrame > minFrame;
                    timelineSlider.SetValueWithoutNotify(currentFrame);
                }
                ScrubToFrame(currentFrame);
            }
            else
            {
                isPlaying = false;
                minFrame = 0;
                maxFrame = 0;
                currentFrame = 0;
                floatFrameIndex = 0f;
                if (timelineSlider != null)
                {
                    timelineSlider.minValue = 0;
                    timelineSlider.maxValue = 0;
                    timelineSlider.SetValueWithoutNotify(0);
                    timelineSlider.interactable = false;
                }
                ScrubToFrame(0);
            }
        }
    }

    private void SanitizeGhostContainer()
    {
        // CRITICAL GUARD: In scene YAML, ghostContainer may point to this core manager Transform,
        // which hosts ReplayManager, KinematicRingBuffer, and MotionFileManager.
        // Never allow ghostContainer to reference this.transform / this.gameObject!
        if (ghostContainer != null && (ghostContainer == transform || ghostContainer.gameObject == gameObject))
        {
            ghostContainer = null;
        }

        if (ghostContainer == null && ghostVisualizer != null)
        {
            if (ghostVisualizer.ghostAnimator != null && ghostVisualizer.ghostAnimator.gameObject != gameObject)
            {
                Transform animTransform = ghostVisualizer.ghostAnimator.transform;
                if (animTransform.parent != null && animTransform.parent != transform && animTransform.parent.gameObject != gameObject)
                {
                    ghostContainer = animTransform.parent;
                }
                else
                {
                    ghostContainer = animTransform;
                }
            }
            else if (ghostVisualizer.gameObject != gameObject)
            {
                ghostContainer = (ghostVisualizer.transform.parent != null && ghostVisualizer.transform.parent != transform && ghostVisualizer.transform.parent.gameObject != gameObject)
                    ? ghostVisualizer.transform.parent
                    : ghostVisualizer.transform;
            }
        }
    }

    public void EnsureAvatarReferences()
    {
        if (liveAvatar == null)
        {
            liveAvatar = FindSceneObject("Player_Live") ?? 
                         FindSceneObject("LiveAvatar") ?? 
                         FindSceneObject("PlayerAvatar") ?? 
                         FindSceneObject("Soccer_Player");
        }

        if (mocopiAvatarScript == null)
        {
            if (liveAvatar != null) mocopiAvatarScript = liveAvatar.GetComponentInChildren<Mocopi.Receiver.MocopiAvatar>(true);
            if (mocopiAvatarScript == null) mocopiAvatarScript = FindFirstObjectByType<Mocopi.Receiver.MocopiAvatar>(FindObjectsInactive.Include);
            if (liveAvatar == null && mocopiAvatarScript != null) liveAvatar = mocopiAvatarScript.gameObject;
        }

        if (replayAvatarAnimator == null || replayAnimatorResolvedAsFallback)
        {
            GameObject rep = FindSceneObject("Player_Replay") ??
                             FindSceneObject("FilteredReplayAvatar") ??
                             FindSceneObject("ReplayAvatar");
            if (rep != null)
            {
                Animator resolvedRepAnim = rep.GetComponent<Animator>() ?? rep.GetComponentInChildren<Animator>(true);
                if (resolvedRepAnim != null)
                {
                    replayAvatarAnimator = resolvedRepAnim;
                    replayAnimatorResolvedAsFallback = false;
                }
            }
            // Fallback: If no separate replay dummy exists, reuse live avatar's animator
            if (replayAvatarAnimator == null && liveAvatar != null)
            {
                replayAvatarAnimator = liveAvatar.GetComponent<Animator>() ?? liveAvatar.GetComponentInChildren<Animator>(true);
                replayAnimatorResolvedAsFallback = replayAvatarAnimator != null;
            }
        }

        if (playerAnimator == null)
        {
            if (liveAvatar != null) playerAnimator = liveAvatar.GetComponent<Animator>() ?? liveAvatar.GetComponentInChildren<Animator>(true);
            if (playerAnimator == null && mocopiAvatarScript != null) playerAnimator = mocopiAvatarScript.GetComponent<Animator>() ?? mocopiAvatarScript.GetComponentInChildren<Animator>(true);
            if (playerAnimator == null) playerAnimator = GetComponent<Animator>() ?? FindFirstObjectByType<Animator>();
        }

        if (rawReplayAvatar == null)
        {
            GameObject raw = FindSceneObject("RawReplayAvatar") ?? 
                             FindSceneObject("HiddenRawAvatar") ?? 
                             FindSceneObject("Player_Raw");
            if (raw != null)
            {
                rawReplayAvatar = raw.GetComponent<Animator>() ?? raw.GetComponentInChildren<Animator>(true);
            }
        }

        if (ghostVisualizer == null)
        {
            ghostVisualizer = FindFirstObjectByType<GhostPoseVisualizer>(FindObjectsInactive.Include);
        }
        SanitizeGhostContainer();

        if (mocopiReceiver == null)
        {
            mocopiReceiver = FindFirstObjectByType<Mocopi.Receiver.MocopiSimpleReceiver>(FindObjectsInactive.Include);
        }

        if (timelineSlider == null)
        {
            var ctrl = FindFirstObjectByType<LeSoCo.UI.ReplayControllerPanel>(FindObjectsInactive.Include);
            if (ctrl != null && ctrl.timelineSlider != null) timelineSlider = ctrl.timelineSlider;
        }

        if (playerAnimator != null) playerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (replayAvatarAnimator != null) replayAvatarAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null)
        {
            ghostVisualizer.ghostAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        CaptureSolidHomeIfNeeded();
    }

    private GameObject FindSceneObject(string name)
    {
        var ownScene = gameObject.scene;
        GameObject activeObj = GameObject.Find(name);
        if (activeObj != null && (!ownScene.IsValid() || activeObj.scene == ownScene))
        {
            return activeObj;
        }

        // Match scene objects with IsValid() instead of isLoaded so inactive dummies (e.g. Player_Replay)
        // are still found when Awake runs during SceneManager.LoadScene before isLoaded flips true.
        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        GameObject fallback = activeObj;
        for (int i = 0; i < allTransforms.Length; i++)
        {
            var t = allTransforms[i];
            if (t == null || t.gameObject.name != name) continue;
            var objScene = t.gameObject.scene;
            if (!objScene.IsValid()) continue;
            if (ownScene.IsValid() && objScene == ownScene)
            {
                return t.gameObject;
            }
            if (fallback == null)
            {
                fallback = t.gameObject;
            }
        }
        return fallback;
    }

    private void SetMocopiSkeletonUpdateLocked(bool locked)
    {
        if (mocopiReceiver != null)
        {
            if (!mocopiReceiver.gameObject.activeSelf) mocopiReceiver.gameObject.SetActive(true);
            if (!mocopiReceiver.enabled) mocopiReceiver.enabled = true;
        }

        if (mocopiAvatarScript != null)
        {
            if (!locked && !mocopiAvatarScript.gameObject.activeSelf)
            {
                mocopiAvatarScript.gameObject.SetActive(true);
            }

            if (mocopiAvatarScript is Mocopi.Receiver.MocopiAvatar primaryMocopi)
            {
                if (!primaryMocopi.enabled) primaryMocopi.enabled = true;
                primaryMocopi.IsLockSkeletonUpdate = locked;
            }
            else
            {
                mocopiAvatarScript.enabled = !locked;
            }
        }

        var avatars = Mocopi.Receiver.MocopiAvatar.Avatars;
        for (int i = 0; i < avatars.Count; i++)
        {
            var avatar = avatars[i];
            if (avatar == null) continue;
            if (!locked && !avatar.gameObject.activeSelf && !HasSeparateReplayAvatar())
            {
                avatar.gameObject.SetActive(true);
            }
            if (!avatar.enabled) avatar.enabled = true;
            avatar.IsLockSkeletonUpdate = locked;
        }
    }

    public bool HasPlayableMotion()
    {
        return HasPlayableMotion(IsCoachModeActive());
    }

    public bool HasPlayableMotion(bool isCoach)
    {
        var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance;
        if (isCoach)
        {
            if (coachBuffer != null && coachBuffer.Count > 0) return true;
            if (filteredCoachBuffer != null && filteredCoachBuffer.Count > 0) return true;
            if (fileMgr != null && fileMgr.CurrentCoachStandard != null && fileMgr.CurrentCoachStandard.HasMotionFrames(0))
                return true;
        }
        else
        {
            if (reviewBuffer != null && reviewBuffer.Count > 0) return true;
            if (filteredBuffer != null && filteredBuffer.Count > 0) return true;
            if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(0))
                return true;
        }
        return false;
    }

    public bool HasCoachData() => (coachBuffer != null && coachBuffer.Count > 0);
    public bool HasTraineeData() => (reviewBuffer != null && reviewBuffer.Count > 0);

    private static void PadShortRuntimeBuffer(List<KinematicRingBuffer.FrameData> list, int minTargetFrames = 30, float fps = 60f)
    {
        if (list == null || list.Count == 0 || list.Count >= minTargetFrames) return;
        float dt = 1f / Mathf.Max(1f, fps);
        var last = list[list.Count - 1];
        float baseTime = last.timeStamp;
        int needed = minTargetFrames - list.Count;
        for (int i = 1; i <= needed; i++)
        {
            var clone = last.Clone();
            clone.timeStamp = baseTime + i * dt;
            list.Add(clone);
        }
    }

    private void EnsureReviewBufferPopulated()
    {
        if (dataBuffer == null)
        {
            dataBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
        }
        float fps = (dataBuffer != null && dataBuffer.targetFPS > 0f) ? dataBuffer.targetFPS : 60f;

        if (reviewBuffer == null || reviewBuffer.Count == 0)
        {
            if (filteredBuffer != null && filteredBuffer.Count > 0)
            {
                reviewBuffer = showingRawData && rawBuffer != null && rawBuffer.Count > 0 ? rawBuffer : filteredBuffer;
            }
            else if (dataBuffer != null && dataBuffer.LastPolishedSnapshot != null && dataBuffer.LastPolishedSnapshot.Count > 0)
            {
                filteredBuffer = new List<KinematicRingBuffer.FrameData>(dataBuffer.LastPolishedSnapshot.Count);
                foreach (var f in dataBuffer.LastPolishedSnapshot) filteredBuffer.Add(f.Clone());

                rawBuffer = new List<KinematicRingBuffer.FrameData>();
                var rawSrc = (dataBuffer.LastRawSnapshot != null && dataBuffer.LastRawSnapshot.Count > 0)
                    ? dataBuffer.LastRawSnapshot
                    : dataBuffer.LastPolishedSnapshot;
                foreach (var f in rawSrc) rawBuffer.Add(f.Clone());

                reviewBuffer = showingRawData ? rawBuffer : filteredBuffer;
            }
            else
            {
                var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>(FindObjectsInactive.Include);
                if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(0))
                {
                    filteredBuffer = fileMgr.CurrentTraineeAttempt.ToRuntimeFrames(useRaw: false);
                    rawBuffer = fileMgr.CurrentTraineeAttempt.ToRuntimeFrames(useRaw: true);
                    reviewBuffer = showingRawData ? rawBuffer : filteredBuffer;
                }
            }
        }

        if (coachBuffer == null || coachBuffer.Count == 0)
        {
            var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>(FindObjectsInactive.Include);
            if (fileMgr != null && fileMgr.CurrentCoachStandard != null && fileMgr.CurrentCoachStandard.HasMotionFrames(0))
            {
                var cFiltered = fileMgr.CurrentCoachStandard.ToRuntimeFrames(useRaw: false);
                var cRaw = fileMgr.CurrentCoachStandard.ToRuntimeFrames(useRaw: true);
                SetCoachBuffer(cFiltered, false, cRaw);
            }
        }

        PadShortRuntimeBuffer(filteredBuffer, 30, fps);
        PadShortRuntimeBuffer(rawBuffer, 30, fps);
        PadShortRuntimeBuffer(filteredCoachBuffer, 30, fps);
        PadShortRuntimeBuffer(rawCoachBuffer, 30, fps);

        if (filteredCoachBuffer != null && filteredCoachBuffer.Count > 0)
        {
            coachBuffer = showingRawData && rawCoachBuffer != null && rawCoachBuffer.Count > 0 ? rawCoachBuffer : filteredCoachBuffer;
        }
        if (filteredBuffer != null && filteredBuffer.Count > 0)
        {
            reviewBuffer = showingRawData && rawBuffer != null && rawBuffer.Count > 0 ? rawBuffer : filteredBuffer;
        }

        int activeCount = (reviewBuffer != null && reviewBuffer.Count > 0)
            ? reviewBuffer.Count
            : (coachBuffer != null ? coachBuffer.Count : 0);

        if (activeCount > 0 && maxFrame <= minFrame)
        {
            minFrame = 0;
            maxFrame = Mathf.Max(1, activeCount - 1);
        }
    }

    public void StartManualReview()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!enabled) enabled = true;

        if (!HasPlayableMotion())
        {
            Debug.LogWarning("[ReplayManager] StartManualReview skipped: No motion frames available.");
            return;
        }

        EnsureAvatarReferences();
        EnsureReviewBufferPopulated();
        isReviewMode = true;

        // CRUCIAL: Lock live Mocopi skeleton updates during review so they do not overwrite playback bone poses,
        // WITHOUT disabling MocopiAvatar or MocopiSimpleReceiver so the UDP socket & skeleton definition stay hot!
        SetMocopiSkeletonUpdateLocked(true);
        Debug.Log("[ReplayManager] Locked MocopiAvatar skeleton updates during review mode.");

        // 1. THE GENIUS SWAP (Hide live feed if separate dummy exists, or prepare live avatar)
        if (replayAvatarAnimator != null && liveAvatar != null && replayAvatarAnimator.gameObject != liveAvatar)
        {
            liveAvatar.SetActive(false);
            replayAvatarAnimator.gameObject.SetActive(true);
            replayAvatarAnimator.enabled = false;
        }
        else if (liveAvatar != null)
        {
            liveAvatar.SetActive(true);
            if (playerAnimator != null) playerAnimator.enabled = false;
            if (replayAvatarAnimator != null) replayAvatarAnimator.enabled = false;
        }
        else if (replayAvatarAnimator != null)
        {
            replayAvatarAnimator.gameObject.SetActive(true);
            replayAvatarAnimator.enabled = false;
        }

        if (rawReplayAvatar != null)
        {
            rawReplayAvatar.gameObject.SetActive(showingRawData && ShouldShowSolidCharacter());
            rawReplayAvatar.enabled = false;
        }

        // Default to single-character view for the active mode (Solid in Coach Mode, Ghost in Trainee Mode).
        // User can toggle Side-by-Side Comparison explicitly via Compare button in Trainee Mode.
        isSideBySide = false;
        ApplyCharacterVisibility();

        currentFrame = minFrame;
        floatFrameIndex = minFrame;
        isPlaying = false;
        ScrubToFrame(minFrame);
    }

    public void ToggleRawDataView(bool showRaw)
    {
        showingRawData = showRaw;
        if (rawReplayAvatar != null) rawReplayAvatar.gameObject.SetActive(showRaw && ShouldShowSolidCharacter());

        // 1. Ensure rawBuffer exists as untouched baseline
        if (rawBuffer == null || rawBuffer.Count == 0)
        {
            var ringBuf = dataBuffer ?? GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>();
            if (ringBuf != null && ringBuf.LastRawSnapshot != null && ringBuf.LastRawSnapshot.Count > 0)
            {
                rawBuffer = new List<KinematicRingBuffer.FrameData>(ringBuf.LastRawSnapshot.Count);
                foreach (var f in ringBuf.LastRawSnapshot) rawBuffer.Add(f.Clone());
            }
            else
            {
                var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>();
                if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null)
                {
                    rawBuffer = fileMgr.CurrentTraineeAttempt.ToRuntimeFrames(useRaw: true);
                }
            }
        }

        // 2. Ensure filteredBuffer exists
        if (filteredBuffer == null || filteredBuffer.Count == 0)
        {
            var ringBuf = dataBuffer ?? GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>();
            if (ringBuf != null && ringBuf.LastPolishedSnapshot != null && ringBuf.LastPolishedSnapshot.Count > 0)
            {
                filteredBuffer = new List<KinematicRingBuffer.FrameData>(ringBuf.LastPolishedSnapshot.Count);
                foreach (var f in ringBuf.LastPolishedSnapshot) filteredBuffer.Add(f.Clone());
            }
            else if (rawBuffer != null && rawBuffer.Count > 0)
            {
                filteredBuffer = new List<KinematicRingBuffer.FrameData>(rawBuffer.Count);
                foreach (var f in rawBuffer) filteredBuffer.Add(f.Clone());
                if (ringBuf != null) ringBuf.BeautifyBuffer(filteredBuffer);
            }
        }

        // 3. Point active review buffer to raw or filtered
        if (showingRawData)
        {
            if (rawBuffer != null && rawBuffer.Count > 0)
            {
                reviewBuffer = rawBuffer;
            }
            else if (filteredBuffer != null)
            {
                reviewBuffer = filteredBuffer;
            }
        }
        else
        {
            if (filteredBuffer != null && filteredBuffer.Count > 0)
            {
                reviewBuffer = filteredBuffer;
            }
            else if (rawBuffer != null)
            {
                reviewBuffer = rawBuffer;
            }
        }

        if (filteredCoachBuffer != null && rawCoachBuffer != null)
        {
            coachBuffer = showingRawData ? rawCoachBuffer : filteredCoachBuffer;
        }

        var ctrl = FindFirstObjectByType<LeSoCo.UI.ReplayControllerPanel>();
        if (ctrl != null && ctrl.rawDataToggle != null && ctrl.rawDataToggle.isOn != showRaw)
        {
            ctrl.rawDataToggle.SetIsOnWithoutNotify(showRaw);
        }

        ScrubToFrame(currentFrame);
        Debug.Log($"[ReplayManager] Toggled view: ShowingRawData={showingRawData} (Trainee={reviewBuffer?.Count} frames, Coach={coachBuffer?.Count} frames)");
    }

    /// <summary>
    /// Applies IMU shock spike filtering and kinematic moving-window smoothing to create a polished motion track.
    /// Preserves the raw buffer permanently for comparison and QC.
    /// </summary>
    public int PolishCurrentMotion()
    {
        EnsureAvatarReferences();

        var ringBuf = dataBuffer ?? GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>();

        // 1. Ensure rawBuffer exists as the untouched baseline
        if (rawBuffer == null || rawBuffer.Count == 0)
        {
            if (ringBuf != null && ringBuf.LastRawSnapshot != null && ringBuf.LastRawSnapshot.Count > 0)
            {
                rawBuffer = new List<KinematicRingBuffer.FrameData>(ringBuf.LastRawSnapshot.Count);
                foreach (var f in ringBuf.LastRawSnapshot) rawBuffer.Add(f.Clone());
            }
            else
            {
                var source = (reviewBuffer != null && reviewBuffer.Count > 0) ? reviewBuffer : filteredBuffer;
                if (source != null && source.Count > 0)
                {
                    rawBuffer = new List<KinematicRingBuffer.FrameData>(source.Count);
                    foreach (var f in source) rawBuffer.Add(f.Clone());
                }
            }
        }

        if (rawBuffer == null || rawBuffer.Count == 0)
        {
            Debug.LogWarning("[ReplayManager] Polish called but no motion buffer is available to polish.");
            return 0;
        }

        // 2. Clone fresh frames from rawBuffer into filteredBuffer
        filteredBuffer = new List<KinematicRingBuffer.FrameData>(rawBuffer.Count);
        foreach (var f in rawBuffer) filteredBuffer.Add(f.Clone());

        // 3. Run the beautify / kinematic smoothing filter
        int smoothedCount = 0;
        if (ringBuf != null)
        {
            smoothedCount = ringBuf.BeautifyBuffer(filteredBuffer);
        }

        // 4. Also polish Coach buffers if present
        if (rawCoachBuffer != null && rawCoachBuffer.Count > 0)
        {
            filteredCoachBuffer = new List<KinematicRingBuffer.FrameData>(rawCoachBuffer.Count);
            foreach (var f in rawCoachBuffer) filteredCoachBuffer.Add(f.Clone());
            if (ringBuf != null) ringBuf.BeautifyBuffer(filteredCoachBuffer);
            coachBuffer = filteredCoachBuffer;
        }

        // 5. Update review state to polished
        showingRawData = false;
        reviewBuffer = filteredBuffer;
        if (rawReplayAvatar != null) rawReplayAvatar.gameObject.SetActive(false);
        hasPolishedTrack = true;

        // 6. Update loaded clip in MotionFileManager if present
        var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>();
        if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(0))
        {
            float fps = fileMgr.CurrentTraineeAttempt.metadata != null && fileMgr.CurrentTraineeAttempt.metadata.fps > 0 
                ? fileMgr.CurrentTraineeAttempt.metadata.fps 
                : 60f;
            fileMgr.CurrentTraineeAttempt.polishedMotion = LeSoCo.Serialization.LscMotionTrack.SerializeTrack(filteredBuffer, "polished", fps);
            fileMgr.CurrentTraineeAttempt.metadata.hasPolishedMotion = true;
            fileMgr.CurrentTraineeAttempt.metadata.polishNotes = $"Polished {smoothedCount} frames/spikes";
        }
        if (fileMgr != null && fileMgr.CurrentCoachStandard != null && filteredCoachBuffer != null && filteredCoachBuffer.Count > 0)
        {
            float fps = fileMgr.CurrentCoachStandard.metadata != null && fileMgr.CurrentCoachStandard.metadata.fps > 0
                ? fileMgr.CurrentCoachStandard.metadata.fps
                : 60f;
            fileMgr.CurrentCoachStandard.polishedMotion = LeSoCo.Serialization.LscMotionTrack.SerializeTrack(filteredCoachBuffer, "polished", fps);
            fileMgr.CurrentCoachStandard.metadata.hasPolishedMotion = true;
            fileMgr.CurrentCoachStandard.metadata.polishNotes = $"Polished {smoothedCount} frames/spikes";
        }

        // 7. Refresh avatar pose immediately at current frame
        ScrubToFrame(currentFrame);
        Debug.Log($"[ReplayManager] Motion polished successfully ({filteredBuffer.Count} frames, {smoothedCount} spikes/jitters smoothed). Showing Polished.");
        return smoothedCount;
    }

    /// <summary>
    /// Toggles between Polished motion view (_) and Raw sensor motion view (~).
    /// If no polished track exists yet, automatically generates it first and shows Polished (_).
    /// Clicking again switches to Raw sensor data (~).
    /// Returns true if showing polished, false if showing raw.
    /// </summary>
    public bool TogglePolishRawView()
    {
        EnsureAvatarReferences();
        if (filteredBuffer == null || filteredBuffer.Count == 0 || rawBuffer == null || rawBuffer.Count == 0 || !hasPolishedTrack)
        {
            PolishCurrentMotion();
            return !showingRawData; // returns true (showing polished)
        }

        // Toggle state
        ToggleRawDataView(!showingRawData);
        return !showingRawData;
    }


    public void ScrubToFrame(int frameIndex)
    {
        currentFrame = Mathf.Clamp(frameIndex, minFrame, Mathf.Max(minFrame, maxFrame));

        bool coachMode = IsCoachModeActive();
        Animator solidAnim = replayAvatarAnimator != null ? replayAvatarAnimator : playerAnimator;

        if (coachMode)
        {
            // COACH MODE: Solid character model shows Coach motion; Ghost character model stays hidden
            if (IsAnyGhostObjectActive())
            {
                SetGhostVisible(false);
            }
            if (!IsSolidCharacterRenderersEnabled())
            {
                SetSolidCharacterVisible(true);
            }
            ResetSolidToHomeTransform();

            var coachFrames = (coachBuffer != null && coachBuffer.Count > 0) ? coachBuffer : null;
            if (solidAnim != null && coachFrames != null && coachFrames.Count > 0)
            {
                if (solidAnim.enabled) solidAnim.enabled = false;
                int safeCoachIdx = Mathf.Clamp(currentFrame, 0, coachFrames.Count - 1);
                ApplyFrameToAvatar(coachFrames[safeCoachIdx], solidAnim);
            }
            else
            {
                // NO COACH MOTION LOADED - never apply trainee frames to the coach solid avatar
                if (solidAnim != null && !solidAnim.enabled)
                {
                    solidAnim.enabled = true;
                }
            }

            var rawFrames = (rawCoachBuffer != null && rawCoachBuffer.Count > 0) ? rawCoachBuffer : null;
            if (rawReplayAvatar != null && showingRawData && rawFrames != null && rawFrames.Count > 0)
            {
                int safeRawIdx = Mathf.Clamp(currentFrame, 0, rawFrames.Count - 1);
                ApplyFrameToAvatar(rawFrames[safeRawIdx], rawReplayAvatar);
            }
        }
        else
        {
            // TRAINEE MODE: Ghost character model shows Trainee motion; Solid character model is hidden unless comparing Side-by-Side
            var traineeFrames = (reviewBuffer != null && reviewBuffer.Count > 0) ? reviewBuffer : null;
            bool hasTraineeData = (traineeFrames != null && traineeFrames.Count > 0);

            if (hasTraineeData)
            {
                if (!IsAnyGhostObjectActive())
                {
                    SetGhostVisible(true);
                }

                if (ghostVisualizer != null && ghostVisualizer.ghostAnimator != null)
                {
                    if (ghostVisualizer.ghostAnimator.enabled) ghostVisualizer.ghostAnimator.enabled = false;
                    int safeTraineeIdx = Mathf.Clamp(currentFrame, 0, traineeFrames.Count - 1);
                    ApplyFrameToAvatar(traineeFrames[safeTraineeIdx], ghostVisualizer.ghostAnimator);
                }
            }
            else
            {
                // NO TRAINEE MOTION LOADED - ghost stays hidden; never apply coach frames to trainee ghost
                if (IsAnyGhostObjectActive())
                {
                    SetGhostVisible(false);
                }
            }

            if (isSideBySide)
            {
                if (!IsSolidCharacterRenderersEnabled())
                {
                    SetSolidCharacterVisible(true);
                }

                // Pose Solid Coach character with Coach benchmark alongside the Ghost Trainee
                if (solidAnim != null)
                {
                    if (coachBuffer != null && coachBuffer.Count > 0)
                    {
                        if (solidAnim.enabled) solidAnim.enabled = false;
                        int totalFrames = Mathf.Max(1, maxFrame - minFrame);
                        float progress = Mathf.Clamp01((float)(currentFrame - minFrame) / totalFrames);
                        int coachIdx = Mathf.Clamp(Mathf.RoundToInt(progress * (coachBuffer.Count - 1)), 0, coachBuffer.Count - 1);
                        ApplyFrameToAvatar(coachBuffer[coachIdx], solidAnim);
                    }
                    else if (currentCoachClip != null)
                    {
                        if (solidAnim.enabled) solidAnim.enabled = false;
                        float syncTime = GetSynchronizedCoachTime(currentFrame);
                        currentCoachClip.SampleAnimation(solidAnim.gameObject, syncTime);
                    }
                }

                AlignGhost();

                // Update Annotator joint comparison only when both skeletons are visible side-by-side
                if (solidAnim != null && ghostVisualizer != null && ghostVisualizer.ghostAnimator != null && annotator != null)
                {
                    Transform pHip = ghostVisualizer.ghostAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    Transform pKnee = ghostVisualizer.ghostAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    Transform pAnkle = ghostVisualizer.ghostAnimator.GetBoneTransform(HumanBodyBones.RightFoot);

                    Transform cHip = solidAnim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    Transform cKnee = solidAnim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    Transform cAnkle = solidAnim.GetBoneTransform(HumanBodyBones.RightFoot);

                    if (pHip != null && pKnee != null && pAnkle != null && cHip != null && cKnee != null && cAnkle != null)
                    {
                        float playerAngle = Vector3.Angle(pHip.position - pKnee.position, pAnkle.position - pKnee.position);
                        float coachAngle = Vector3.Angle(cHip.position - cKnee.position, cAnkle.position - cKnee.position);
                        annotator.FocusOnJoint(pHip, pKnee, pAnkle, coachAngle, playerAngle);
                    }
                }
            }
            else
            {
                if (IsSolidCharacterRenderersEnabled())
                {
                    SetSolidCharacterVisible(false);
                }
                if (annotator != null)
                {
                    annotator.HideComparisonOverlay();
                }
                AlignGhost();
            }
        }

        // 4. Live-update Motion Analytics (Shoulder Orientation & Arm Elevation)
        if (LeSoCo.PoseAssess.CoachMetricsAnalyzer.Instance != null)
        {
            LeSoCo.PoseAssess.CoachMetricsAnalyzer.Instance.CalculateMetrics();
        }

        if (timelineSlider != null) timelineSlider.SetValueWithoutNotify(currentFrame);
    }


    public void ExtractEventsFromClip()
    {
        if (currentCoachClip == null)
        {
            Debug.LogWarning("No Coach Clip assigned! Cannot extract events.");
            return;
        }

        coachStartTime = 0.0f;
        coachFollowThruTime = currentCoachClip.length;

        foreach (AnimationEvent animEvent in currentCoachClip.events)
        {
            // We convert everything to lowercase to make it 100% typo-proof!
            string funcName = animEvent.functionName.ToLower();
            string typedText = animEvent.stringParameter.ToLower();

            // 1. Look for START
            if (funcName.Contains("start") || typedText.Contains("start"))
            {
                coachStartTime = animEvent.time;
            }
            // 2. Look for WIND-UP
            else if (funcName.Contains("windup") || funcName.Contains("wind-up") || typedText.Contains("windup"))
            {
                coachWindUpTime = animEvent.time;
            }
            // 3. Look for IMPACT
            else if (funcName.Contains("impact") || typedText.Contains("impact"))
            {
                coachImpactTime = animEvent.time;
            }
            // 4. Look for FOLO-THRU
            else if (funcName.Contains("folo-thru") || funcName.Contains("followthru") || typedText.Contains("folo-thru"))
            {
                coachFollowThruTime = animEvent.time;
            }
        }

        Debug.Log($"Extraction Success -> Start: {coachStartTime}, WindUp: {coachWindUpTime}, Impact: {coachImpactTime}, Folo-Thru: {coachFollowThruTime}");
    }


    public void ExitReviewMode()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!enabled) enabled = true;

        isReviewMode = false;
        isPlaying = false;
        isSideBySide = false;

        if (annotator != null) annotator.ResetView();

        EnsureAvatarReferences();
        ResetSolidToHomeTransform();

        // 3. REVERSE THE SWAP FIRST (Hide replay puppets, restore live avatar hierarchy)
        if (replayAvatarAnimator != null && liveAvatar != null && replayAvatarAnimator.gameObject != liveAvatar)
        {
            replayAvatarAnimator.gameObject.SetActive(false);
            Transform t = liveAvatar.transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t = t.parent;
            }
        }
        else if (liveAvatar != null)
        {
            Transform t = liveAvatar.transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t = t.parent;
            }
        }

        // Re-enable Mocopi receiver and unlock MocopiAvatar so live tracking streams immediately
        SetMocopiSkeletonUpdateLocked(false);
        Debug.Log("[ReplayManager] Unlocked and re-enabled MocopiAvatar upon exiting review.");

        if (playerAnimator != null)
        {
            if (!playerAnimator.enabled) playerAnimator.enabled = true;
            playerAnimator.speed = 1f;
        }
        if (replayAvatarAnimator != null && !replayAvatarAnimator.enabled) replayAvatarAnimator.enabled = true;
        if (rawReplayAvatar != null) rawReplayAvatar.gameObject.SetActive(false);

        if (dataBuffer == null) dataBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
        if (dataBuffer != null)
        {
            if (!dataBuffer.gameObject.activeSelf) dataBuffer.gameObject.SetActive(true);
            if (!dataBuffer.enabled) dataBuffer.enabled = true;
            dataBuffer.ResetBuffer();
        }

        ApplyCharacterVisibility();
    }

    /// <summary>
    /// Completely resets ReplayManager state, buffers, timeline bounds, and avatars for a brand-new coaching session.
    /// </summary>
    public void ResetReplaySession()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!enabled) enabled = true;

        ExitReviewMode();

        isPlaying = false;
        playbackSpeedMultiplier = 1.0f;
        isSideBySide = false;
        showingRawData = false;
        hasPolishedTrack = false;

        reviewBuffer?.Clear();
        filteredBuffer?.Clear();
        rawBuffer?.Clear();
        coachBuffer?.Clear();
        filteredCoachBuffer?.Clear();
        rawCoachBuffer?.Clear();

        if (activeBalloons != null)
        {
            for (int i = 0; i < activeBalloons.Count; i++)
            {
                if (activeBalloons[i] != null)
                {
                    activeBalloons[i].SetActive(false);
                    Destroy(activeBalloons[i]);
                }
            }
            activeBalloons.Clear();
        }

        minFrame = 0;
        maxFrame = 0;
        currentFrame = 0;
        floatFrameIndex = 0f;
        windUpFrame = 0;
        impactFrame = 0;

        if (defaultCoachClip != null)
        {
            currentCoachClip = defaultCoachClip;
            ExtractEventsFromClip();
        }

        if (timelineSlider != null)
        {
            timelineSlider.minValue = 0;
            timelineSlider.maxValue = 1;
            timelineSlider.SetValueWithoutNotify(0);
            timelineSlider.interactable = false;
        }
    }


    // Update for Dummy to align with & offset the replay player
    // 1. The Smart Aligner


    public void AlignGhost()
    {
        if (!ShouldShowGhost()) return;

        EnsureAvatarReferences();
        CaptureSolidHomeIfNeeded();
        SanitizeGhostContainer();
        Transform solidTransform = GetSolidAvatarTransform();
        if (ghostVisualizer == null || ghostContainer == null || ghostContainer == transform || ghostContainer.gameObject == gameObject) return;

        Vector3 homePos = hasCapturedSolidHome ? solidHomePosition : (solidTransform != null ? solidTransform.position : Vector3.zero);
        Quaternion homeRot = hasCapturedSolidHome ? solidHomeRotation : (solidTransform != null ? solidTransform.rotation : Quaternion.identity);

        // Keep the Ghost Trainee anchored at center stage so single/compare toggles never displace Trainee strokes
        ghostContainer.position = homePos;
        ghostContainer.rotation = homeRot;

        if (ghostVisualizer.gameObject != gameObject && ghostVisualizer.transform != ghostContainer && ghostVisualizer.transform.IsChildOf(ghostContainer))
        {
            ghostVisualizer.transform.localPosition = Vector3.zero;
            ghostVisualizer.transform.localRotation = Quaternion.identity;
        }
        if (ghostVisualizer.ghostAnimator != null && ghostVisualizer.ghostAnimator.transform != ghostContainer && ghostVisualizer.ghostAnimator.transform.IsChildOf(ghostContainer))
        {
            ghostVisualizer.ghostAnimator.transform.localPosition = Vector3.zero;
            ghostVisualizer.ghostAnimator.transform.localRotation = Quaternion.identity;
        }

        // When comparing Side-by-Side in Trainee review mode, place the Solid Coach character beside the Ghost Trainee
        if (isReviewMode && !IsCoachModeActive() && isSideBySide && solidTransform != null)
        {
            Vector3 camRight = (Camera.main != null) ? Camera.main.transform.right : Vector3.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.0001f) camRight.Normalize();
            else camRight = Vector3.right;

            solidTransform.position = homePos + camRight * sideBySideDistance;
            solidTransform.rotation = homeRot;

            Animator solidAnim = replayAvatarAnimator != null ? replayAvatarAnimator : playerAnimator;
            Transform coachHips = solidAnim != null ? solidAnim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Animator ghostAnim = ghostVisualizer.ghostAnimator != null ? ghostVisualizer.ghostAnimator : ghostContainer.GetComponentInChildren<Animator>();
            Transform traineeHips = ghostAnim != null ? ghostAnim.GetBoneTransform(HumanBodyBones.Hips) : null;

            if (coachHips != null && traineeHips != null)
            {
                Vector3 tForwardFlat = Vector3.ProjectOnPlane(traineeHips.forward, Vector3.up).normalized;
                Vector3 cForwardFlat = Vector3.ProjectOnPlane(coachHips.forward, Vector3.up).normalized;

                if (tForwardFlat.sqrMagnitude > 0.001f && cForwardFlat.sqrMagnitude > 0.001f)
                {
                    float angleDifference = Vector3.SignedAngle(cForwardFlat, tForwardFlat, Vector3.up);
                    solidTransform.Rotate(0f, angleDifference, 0f, Space.World);
                }
            }
        }
        else
        {
            ResetSolidToHomeTransform();
        }
    }


    // 2. The Toggle Switch
    public void ToggleSideBySideView()
    {
        if (IsCoachModeActive())
        {
            isSideBySide = false;
            ApplyCharacterVisibility();
            return;
        }
        isSideBySide = !isSideBySide;
        ApplyCharacterVisibility();
        if (isReviewMode)
        {
            ScrubToFrame(currentFrame);
        }
    }


    private void ApplyFrameToAvatar(KinematicRingBuffer.FrameData frame, Animator anim)
    {
        if (frame == null || anim == null) return;

        Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        if (hips != null && frame.hipPosition != Vector3.zero)
        {
            hips.localPosition = frame.hipPosition;
        }

        foreach (KeyValuePair<HumanBodyBones, Quaternion> boneData in frame.boneRotations)
        {
            Transform bone = anim.GetBoneTransform(boneData.Key);
            if (bone != null)
            {
                if (boneData.Key == HumanBodyBones.Hips && hipsRotationOffset != Vector3.zero)
                {
                    bone.localRotation = Quaternion.Euler(hipsRotationOffset) * boneData.Value;
                }
                else
                {
                    bone.localRotation = boneData.Value;
                }
            }
        }

        // If in POLISHED mode (not showing raw), enforce ground contact floor protection:
        // Any part of the body (feet, toes, heels) that penetrates below ground level (Y = 0) is elevated
        // so the foot stays firmly and cleanly on top of the turf with zero clipping!
        if (!showingRawData && hips != null)
        {
            EnforceGroundContact(anim, hips);
        }
    }

    private void EnforceGroundContact(Animator anim, Transform hips)
    {
        Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

        float groundLevel = 0f;
        float footHeightOffset = 0.08f; // Ankle joint to sole bottom (calibrated for humanoid rig)
        float toeHeightOffset = 0.025f; // Toe base to sole bottom

        float lowestContact = float.MaxValue;
        if (lFoot != null) lowestContact = Mathf.Min(lowestContact, lFoot.position.y - footHeightOffset);
        if (rFoot != null) lowestContact = Mathf.Min(lowestContact, rFoot.position.y - footHeightOffset);
        if (lToes != null) lowestContact = Mathf.Min(lowestContact, lToes.position.y - toeHeightOffset);
        if (rToes != null) lowestContact = Mathf.Min(lowestContact, rToes.position.y - toeHeightOffset);

        if (lowestContact < groundLevel)
        {
            float penetration = groundLevel - lowestContact;
            hips.position += Vector3.up * penetration;
        }
    }


    private float GetSynchronizedCoachTime(int studentFrame)
    {
        // BLOCK 1: Start to Wind-Up
        if (studentFrame <= windUpFrame)
        {
            // Find out our percentage (0.0 to 1.0) through this specific block
            float percentage = Mathf.InverseLerp(minFrame, windUpFrame, studentFrame);
            // Apply that exact same percentage to the Coach's block
            return Mathf.Lerp(coachStartTime, coachWindUpTime, percentage);
        }
        // BLOCK 2: Wind-Up to Impact
        else if (studentFrame <= impactFrame)
        {
            float percentage = Mathf.InverseLerp(windUpFrame, impactFrame, studentFrame);
            return Mathf.Lerp(coachWindUpTime, coachImpactTime, percentage);
        }
        // BLOCK 3: Impact to Follow-Through
        else
        {
            float percentage = Mathf.InverseLerp(impactFrame, maxFrame, studentFrame);
            return Mathf.Lerp(coachImpactTime, coachFollowThruTime, percentage);
        }
    }



    private void Start()
    {
        if (defaultCoachClip == null && currentCoachClip != null)
        {
            defaultCoachClip = currentCoachClip;
        }
        EnsureAvatarReferences();
        SanitizeGhostContainer();
        if (dataBuffer == null) dataBuffer = GetComponent<KinematicRingBuffer>() ?? FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
        if (ghostVisualizer == null) ghostVisualizer = FindFirstObjectByType<GhostPoseVisualizer>(FindObjectsInactive.Include);
        if (annotator == null) annotator = FindFirstObjectByType<KinematicAnnotator>(FindObjectsInactive.Include);
        ExtractEventsFromClip();

        wasCoachModeLastFrame = IsCoachModeActive();
        ApplyCharacterVisibility();
    }


    private void Update()
    {
        bool coachModeNow = IsCoachModeActive();
        if (coachModeNow != wasCoachModeLastFrame)
        {
            SetCoachMode(coachModeNow);
        }
        else
        {
            bool wantGhost = ShouldShowGhost();
            bool wantSolid = ShouldShowSolidCharacter();
            bool avatarSwapDrifted = HasSeparateReplayAvatar() &&
                (isReviewMode ? (liveAvatar.activeSelf || !replayAvatarAnimator.gameObject.activeSelf)
                              : (replayAvatarAnimator.gameObject.activeSelf || !liveAvatar.activeSelf));
            if (avatarSwapDrifted || IsAnyGhostObjectActive() != wantGhost || IsSolidCharacterRenderersEnabled() != wantSolid)
            {
                ApplyCharacterVisibility();
            }
        }

        if (isReviewMode)
        {
            SetMocopiSkeletonUpdateLocked(true);
            Animator solidAnim = replayAvatarAnimator != null ? replayAvatarAnimator : playerAnimator;
            if (solidAnim != null && HasPlayableMotion(coachModeNow) && solidAnim.enabled)
            {
                solidAnim.enabled = false;
            }
        }

        if (ShouldShowGhost() && isReviewMode && isSideBySide)
        {
            AlignGhost();
        }

        int activeBufCount = coachModeNow
            ? ((coachBuffer != null) ? coachBuffer.Count : 0)
            : ((reviewBuffer != null) ? reviewBuffer.Count : 0);

        if (isReviewMode && isPlaying && activeBufCount > 0)
        {
            if (maxFrame <= minFrame)
            {
                minFrame = 0;
                maxFrame = Mathf.Max(1, activeBufCount - 1);
            }

            float targetFps = GetActivePlaybackFPS();
            floatFrameIndex += (Time.deltaTime * targetFps) * playbackSpeedMultiplier;

            if (maxFrame > minFrame)
            {
                if (floatFrameIndex > maxFrame) 
                {
                    floatFrameIndex = minFrame; // Loop back to start
                }
                else if (floatFrameIndex < minFrame)
                {
                    floatFrameIndex = maxFrame; // Loop backwards
                }
            }
            else
            {
                floatFrameIndex = minFrame;
            }

            int newIntFrame = Mathf.Clamp(Mathf.RoundToInt(floatFrameIndex), minFrame, Mathf.Max(minFrame, maxFrame));
            if (newIntFrame != currentFrame)
            {
                ScrubToFrame(newIntFrame);
            }
        }
    }

    /// <summary>
    /// Returns the native FPS of the currently active clip (Trainee or Coach), falling back to dataBuffer.targetFPS or 60 FPS.
    /// </summary>
    public float GetActivePlaybackFPS()
    {
        var fileMgr = LeSoCo.Serialization.MotionFileManager.Instance ?? FindFirstObjectByType<LeSoCo.Serialization.MotionFileManager>(FindObjectsInactive.Include);
        if (fileMgr != null)
        {
            bool coachModeNow = IsCoachModeActive();
            var activeClip = coachModeNow ? fileMgr.CurrentCoachStandard : fileMgr.CurrentTraineeAttempt;
            if (activeClip != null && activeClip.metadata != null && activeClip.metadata.fps > 0f)
            {
                return activeClip.metadata.fps;
            }
        }
        return (dataBuffer != null && dataBuffer.targetFPS > 0f) ? dataBuffer.targetFPS : 60f;
    }

    public void TogglePlay()
    {
        if (!isReviewMode)
        {
            StartManualReview();
        }

        if (!isPlaying)
        {
            Play();
        }
        else
        {
            Pause();
        }
    }

    public void Play()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!enabled) enabled = true;

        EnsureReviewBufferPopulated();

        bool coachModeNow = IsCoachModeActive();
        int activeCount = coachModeNow
            ? ((coachBuffer != null) ? coachBuffer.Count : 0)
            : ((reviewBuffer != null) ? reviewBuffer.Count : 0);

        if (activeCount <= 0 || !HasPlayableMotion(coachModeNow))
        {
            isPlaying = false;
            Debug.LogWarning($"[ReplayManager] Play ignored: No motion frames recorded or loaded for {(coachModeNow ? "Coach" : "Trainee")} mode.");
            return;
        }

        if (!isReviewMode)
        {
            StartManualReview();
        }

        if (maxFrame <= minFrame)
        {
            minFrame = 0;
            maxFrame = Mathf.Max(1, activeCount - 1);
        }

        if (maxFrame > minFrame && floatFrameIndex >= maxFrame)
        {
            floatFrameIndex = minFrame;
            currentFrame = minFrame;
        }

        ScrubToFrame(currentFrame);
        isPlaying = true;

        if (Mathf.Approximately(playbackSpeedMultiplier, 0f))
        {
            playbackSpeedMultiplier = 1.0f;
        }

        Debug.Log($"[ReplayManager] Play: isPlaying=true, floatFrameIndex={floatFrameIndex}, currentFrame={currentFrame}, range=[{minFrame},{maxFrame}], speed={playbackSpeedMultiplier}");
    }

    public void Pause()
    {
        isPlaying = false;
        Debug.Log($"[ReplayManager] Pause: isPlaying=false, currentFrame={currentFrame}");
    }

    public void ForceScrub(float frame)
    {
        isPlaying = false;
        floatFrameIndex = frame;
        ScrubToFrame(Mathf.RoundToInt(frame));
    }


    private void LateUpdate()
    {
        // This guarantees our rotation and live pose mirroring get the absolute final say, every single frame!
        if (ShouldShowGhost())
        {
            AlignGhost();
            if (!isReviewMode)
            {
                MirrorLivePoseToGhost();
            }
        }
    }


}
