# `.lsc` (LeSoCo Motion Clip) Format — Deep Technical Walkthrough

The **`.lsc`** container is LeSoCo's native JSON-based motion capture format (`format: "LSC"`, `formatVersion: "1.3"`). Unlike standard animation exports (such as FBX or BVH) that only store skeletal transforms, `.lsc` packages **dual-track IMU motion streams** (`rawMotion` and `polishedMotion`), **trial and session metadata**, **up to 5 key pose snapshots**, **3D spatial-temporal coaching annotations**, and a **legacy v1.2 frame list** into a single local-first file.

All `.lsc` serialization lives in [`Assets/Scripts/Serialization/`](../Assets/Scripts/Serialization/), built around `UnityEngine.JsonUtility` with a custom compact ASCII track encoding (`LscMotionTrack`) for high-frequency skeletal frames.

---

## 1. End-to-End Lifecycle & Data Flow

```mermaid
flowchart LR
    A["Sony Mocopi UDP / Animator<br/>(LateUpdate @ 60 FPS)"] --> B["KinematicRingBuffer<br/>(FrameData ring buffer)"]
    B -->|Clone| B1["LastRawSnapshot"]
    B -->|BeautifyBuffer| B2["LastPolishedSnapshot"]
    B1 --> C["LeSoCoClip.CreateFromBuffer"]
    B2 --> C
    C --> D["MotionSerializer.SaveClipToFile<br/>(EnsureV13Format + JsonUtility.ToJson)"]
    D --> E[".lsc JSON File on Disk"]
    E --> F["MotionSerializer.LoadClipFromFile<br/>(JsonUtility.FromJson + EnsureV13Format)"]
    F --> G["LeSoCoClip.ToRuntimeFrames(useRaw)"]
    G --> H["MotionFileManager.LoadClipInstance<br/>(ReplayManager & Jog-Shuttle)"]
```

1. **Live Capture (`KinematicRingBuffer.cs`)**: In `LateUpdate()`, `KinematicRingBuffer` rate-meters sampling to `targetFPS` (default `60f`) after Mocopi and Unity's `Animator` have evaluated ([`KinematicRingBuffer.cs#L319-L334`](../Assets/Scripts/KinematicRingBuffer.cs#L319-L334)). Each `FrameData` records `hips.localPosition`, `hipVelocity`, world-space foot/knee/hip/toe anchor positions, and `boneTransform.localRotation` for every valid `HumanBodyBones` enum entry ([`KinematicRingBuffer.cs#L283-L312`](../Assets/Scripts/KinematicRingBuffer.cs#L283-L312)).
2. **Dual-Snapshot Split (`KinematicRingBuffer.cs`)**: When a kick/capture snapshot is extracted, `KinematicRingBuffer` deep-clones the raw stream into `LastRawSnapshot`, runs `BeautifyBuffer(buffer)` to smooth IMU spikes, and clones the result into `LastPolishedSnapshot` alongside up to 4 auto-detected `autoKeyPoses` ([`KinematicRingBuffer.cs#L451-L480`](../Assets/Scripts/KinematicRingBuffer.cs#L451-L480)).
3. **Packaging (`LeSoCoClip.CreateFromBuffer`)**: Packages `polishedMotion`, `rawMotion`, `keyPoses`, `annotations`, `metadata`, and legacy `frames` into a `LeSoCoClip` ([`LeSoCoClip.cs#L226-L308`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L226-L308)).
4. **Disk Write (`MotionSerializer.SaveClipToFile`)**: Appends `.lsc` if missing, calls `clip.EnsureV13Format()`, serializes with `JsonUtility.ToJson(clip, prettyPrint)`, and writes UTF-8 text via `File.WriteAllText` ([`MotionSerializer.cs#L63-L98`](../Assets/Scripts/Serialization/MotionSerializer.cs#L63-L98)).
5. **Disk Read & Auto-Upgrade (`MotionSerializer.LoadClipFromFile`)**: Reads the JSON, deserializes with `JsonUtility.FromJson<LeSoCoClip>(json)`, and runs `clip.EnsureV13Format()` to upgrade any legacy v1.2 clip on the fly ([`MotionSerializer.cs#L104-L130`](../Assets/Scripts/Serialization/MotionSerializer.cs#L104-L130)).
6. **Playback Unpacking (`LeSoCoClip.ToRuntimeFrames`)**: Decodes either `rawMotion` or `polishedMotion` (falling back to legacy `frames`) into `List<KinematicRingBuffer.FrameData>` and routes them into `ReplayManager` via `MotionFileManager.LoadClipInstance` ([`LeSoCoClip.cs#L313-L373`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L313-L373), [`MotionFileManager.cs#L426-L545`](../Assets/Scripts/Serialization/MotionFileManager.cs#L426-L545)).

---

## 2. Root Container Schema (`LeSoCoClip`)

Every `.lsc` file serializes a [`LeSoCoClip`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L175-L192) root object:

```csharp
// Assets/Scripts/Serialization/LeSoCoClip.cs (lines 176-191)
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
```

### Frame Count & Motion Presence Resolution
Because a clip may originate from v1.3 (`polishedMotion`/`rawMotion`) or legacy v1.2 (`frames`), `LeSoCoClip.frameCount` ([`LeSoCoClip.cs#L196-L206`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L196-L206)) resolves in priority order:
1. `metadata.frameCount` (if `> 0`)
2. `polishedMotion.frames.Count`
3. `rawMotion.frames.Count`
4. `frames.Count`

Similarly, `HasMotionFrames(int minFrames = 1)` ([`LeSoCoClip.cs#L212-L221`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L212-L221)) checks `polishedMotion.frames.Count > minFrames`, then `rawMotion.frames.Count > minFrames`, then `frames.Count > minFrames`.

---

## 3. Deep Analysis: `LscMotionTrack` ASCII Frame Encoding

In v1.2, every frame was a nested JSON object (`SerializableMotionFrame`) containing a `List<SerializableBoneRotation>` of `{ bone, rotation }` structs. At 60 FPS across 16+ bones, verbose JSON objects bloat file size and `JsonUtility` parse time.

In v1.3, [`LscMotionTrack`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L14-L22) solves this by storing each frame as a single **pipe-delimited ASCII line** inside a `List<string> frames`:

```csharp
// Assets/Scripts/Serialization/LscMotionTrack.cs (lines 14-22)
[System.Serializable]
public class LscMotionTrack
{
    public string trackType = "raw"; // "raw" or "polished"
    public string space = "local";
    public float fps = 60.0f;
    public int frameCount = 0;
    public string frameLayout = "frame time | rFoot.xyz rKnee.xyz rHip.xyz | [bone pos.xyz rot.xyzw] ...";
    public List<string> boneOrder = new List<string>();
    public List<string> frames = new List<string>();
```

### 3.1 Deterministic `boneOrder` Construction
Rather than repeating bone names on every frame, `LscMotionTrack.SerializeTrack` ([`LscMotionTrack.cs#L47-L98`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L47-L98)) writes a single header list `boneOrder` once per track:
1. It seeds `presentBones` with the 16-bone `DefaultBoneSequence` ([`LscMotionTrack.cs#L24-L42`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L24-L42)):
   `Hips`, `Spine`, `Chest`, `UpperChest`, `Neck`, `Head`, `LeftUpperArm`, `LeftLowerArm`, `RightUpperArm`, `RightLowerArm`, `LeftUpperLeg`, `LeftLowerLeg`, `LeftFoot`, `RightUpperLeg`, `RightLowerLeg`, `RightFoot`.
2. It scans every frame's `boneRotations` dictionary (`LscMotionTrack.cs#L70-L80`) and adds any additional captured `HumanBodyBones` (e.g., toes, shoulders, hands).
3. It emits `DefaultBoneSequence` first in fixed order, followed by any extra bones in `presentBones` (explicitly excluding `HumanBodyBones.LastBone`, `LscMotionTrack.cs#L91-L98`).

### 3.2 Exact Per-Frame Wire Grammar
Each string in `frames` has **3 pipe-separated (`|`) sections**, formatted with `CultureInfo.InvariantCulture` so decimal points are always `.` regardless of OS locale:

```text
<frameIdx> <timeStamp:F5> | <rFoot.x:F3> <rFoot.y:F3> <rFoot.z:F3> <rKnee.x:F3> <rKnee.y:F3> <rKnee.z:F3> <rHip.x:F3> <rHip.y:F3> <rHip.z:F3> | <bone0.px:F3> <bone0.py:F3> <bone0.pz:F3> <bone0.rx:F5> <bone0.ry:F5> <bone0.rz:F5> <bone0.rw:F5> ...
```

| Section | Contents | Precision | Exact Serialization Code |
| :--- | :--- | :--- | :--- |
| **Section 0** | Frame index `i` and `frame.timeStamp` | `int`, `F5` | [`LscMotionTrack.cs#L106-L108`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L106-L108) |
| **Section 1** | 9 floats: `rightFootPos`, `rightKneePos`, `rightHipPos` (falls back to `hipPosition` if `Vector3.zero`) | `F3` (mm-level) | [`LscMotionTrack.cs#L110-L123`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L110-L123) |
| **Section 2** | `7 * boneOrder.Count` floats: per bone `pos.xyz` (`F3`) + `rot.xyzw` (`F5`) | `F3` pos, `F5` quat | [`LscMotionTrack.cs#L126-L143`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L126-L143) |

Notice the optimization in Section 2 at [`LscMotionTrack.cs#L128-L134`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L128-L134):
```csharp
HumanBodyBones bone = orderedBones[b];
Vector3 pos = (bone == HumanBodyBones.Hips) ? frame.hipPosition : Vector3.zero;
Quaternion rot = Quaternion.identity;
if (frame.boneRotations != null && frame.boneRotations.TryGetValue(bone, out var r))
{
    rot = r;
}
```
Only `HumanBodyBones.Hips` carries a non-zero local translation (`frame.hipPosition`); all child bones emit `0.000 0.000 0.000` for position and store their `localRotation` quaternion at 5 decimal places (`F5`).

### 3.3 Deserialization & Defensive Guards (`DeserializeTrack`)
[`LscMotionTrack.DeserializeTrack()`](../Assets/Scripts/Serialization/LscMotionTrack.cs#L154-L257) reverses the encoding with several defensive fallbacks:
- **Unknown Bone Sentinel**: Each `boneOrder[i]` is parsed via `Enum.TryParse<HumanBodyBones>(boneOrder[i], true, out var boneEnum)`; unrecognized names map to `HumanBodyBones.LastBone` (`LscMotionTrack.cs#L165-L172`) and are skipped during bone unpacking (`LscMotionTrack.cs#L230`).
- **Timestamp Fallback**: If Section 0 lacks a parseable float, `frame.timeStamp` is synthesized as `(fps > 0f) ? ((float)i / fps) : ((float)i / 60f)` (`LscMotionTrack.cs#L191-L198`).
- **Anchor & Hip Assignment**: Section 1 populates `rightFootPos`, `rightKneePos`, `rightHipPos`, and initializes `frame.hipPosition = frame.rightHipPos` (`LscMotionTrack.cs#L214-L218`). When Section 2 later encounters `HumanBodyBones.Hips`, it overwrites `frame.hipPosition` with the local hip position `(px, py, pz)` and only sets `frame.rightHipPos` if it was `Vector3.zero` (`LscMotionTrack.cs#L246-L250`).
- **Zero-Quaternion Guard**: Hand-edited or corrupted `(0, 0, 0, 0)` quaternions are normalized to `Quaternion.identity` (`LscMotionTrack.cs#L241-L242`):
  ```csharp
  Quaternion rot = new Quaternion(rx, ry, rz, rw);
  if (rot == new Quaternion(0, 0, 0, 0)) rot = Quaternion.identity;
  ```

---

## 4. Dual-Track Packaging, Legacy Upgrade & Playback Padding

### 4.1 `CreateFromBuffer` Track Population
When [`LeSoCoClip.CreateFromBuffer`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L226-L308) builds a clip:
- `polishedMotion` is serialized from `buffer` (`"polished"`, `LeSoCoClip.cs#L251`), and `metadata.frameCount` / `metadata.durationSeconds` are computed from `buffer.Count` and `fps` (`LscMotionTrack` / `LeSoCoClip.cs#L252-L253`).
- The legacy `clip.frames` (`List<SerializableMotionFrame>`) is **still populated** from `buffer` (`LeSoCoClip.cs#L256-L275`) so older readers can still inspect `.lsc` files.
- `rawMotion` is serialized from `rawBuffer` if provided; otherwise it **mirrors `buffer`** as a `"raw"` track (`LeSoCoClip.cs#L278-L286`).
- `keyPoses` is capped at `MAX_KEY_POSES_PER_CLIP` (`5`) via `Mathf.Min(poses.Count, MAX_KEY_POSES_PER_CLIP)` and deep-cloned (`LeSoCoClip.cs#L288-L295`).
- Boolean flags `hasRawMotion`, `hasPolishedMotion`, `hasKeyPoses`, and `hasAnnotations` are synchronized on `clip.metadata` (`LeSoCoClip.cs#L302-L305`).

### 4.2 Automatic v1.2 -> v1.3 Upgrade (`EnsureV13Format`)
Both `SaveClipToFile` and `LoadClipFromFile` invoke [`LeSoCoClip.EnsureV13Format()`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L378-L421):
```csharp
// Assets/Scripts/Serialization/LeSoCoClip.cs (lines 380-419)
if (formatVersion != "1.3" || polishedMotion == null || polishedMotion.frames == null || polishedMotion.frames.Count == 0)
{
    if (frames != null && frames.Count > 0)
    {
        // Reconstructs KinematicRingBuffer.FrameData from legacy `frames`
        ...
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
```
Any legacy v1.2 file containing only `frames` is transparently converted in memory to `LscMotionTrack` tracks (`polishedMotion` and `rawMotion`), and re-saving writes out full v1.3 JSON.

### 4.3 Track Selection & 30-Frame Minimum Padding (`ToRuntimeFrames`)
[`LeSoCoClip.ToRuntimeFrames(bool useRaw = false)`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L313-L373) selects:
1. `rawMotion.DeserializeTrack()` if `useRaw == true` and `rawMotion.frames.Count > 0`
2. `polishedMotion.DeserializeTrack()` if `polishedMotion.frames.Count > 0`
3. Legacy `frames` fallback (`LeSoCoClip.cs#L329-L354`)

If the resulting list has `1..29` frames, `ToRuntimeFrames` pads it to **30 frames** by cloning the final frame and advancing `timeStamp` by `dt = 1f / fps` (`LeSoCoClip.cs#L357-L370`), ensuring the replay scrubber and stage windows always have a valid minimum span.

---

## 5. Key Poses & 3D Spatial-Temporal Annotations

### 5.1 Key Poses (`KeyPoseData`)
[`KeyPoseData`](../Assets/Scripts/Serialization/KeyPoseData.cs#L21-L100) marks up to 5 critical kick/swing phases per clip (`LeSoCoClip.MAX_KEY_POSES_PER_CLIP = 5`), mapped via `KeyPoseStageType`:
- `RunUp` (`"R"` — `"The Run-Up"`)
- `WindUp` / `Preparation` (`"P"` — `"The Preparation"`)
- `Impact` / `BallContact` (`"K"` — `"Ball Contact / Kick"`)
- `FollowThrough` (`"F"` — `"The Follow-Through"`)
- `Custom` (`"C"` — `"Key Pose"`)

Each entry stores `poseID`, `name`, `description`, `stageType`, `frameIndex`, `timeStamp`, `autoDetected`, `confirmedByCoach`, and `coachReferenceFrame` (`-1` if unlinked). Note that `id` and `Id` are C# property aliases for `poseID` (`KeyPoseData.cs#L35-L45`) and are not serialized separately by `JsonUtility`.

### 5.2 Spatial-Temporal Annotations (`SpatialAnnotation`)
[`SpatialAnnotation`](../Assets/Scripts/Serialization/SpatialAnnotation.cs#L92-L184) locks coaching notes, 3D camera viewpoints, bone-attached markers, and 2D/3D ink strokes to a specific frame (`frameIndex`, `timeStamp`) and optional `keyPoseID`:
- **3D Camera Perspective** (`SpatialAnnotation.cs#L101-L108`): `cameraPosition`, `cameraRotation`, `fieldOfView` (`60f`), `cameraFocusPoint`, `hasCustomCameraView`, `cameraPivotOffset`, `cameraOrbitDistance`.
- **Body Part Attachment** (`SpatialAnnotation.cs#L110-L115`): `hasBoneAttachment`, `attachedBoneName` (validated via `TryGetAttachedBone(out HumanBodyBones)` at `SpatialAnnotation.cs#L132-L142`), `boneLocalPosition`, `boneLocalNormal`, `bodyPartName`.
- **Visual Ink Elements** (`SpatialAnnotation.cs#L38-L86`): `List<AnnotationElement>` supporting `AnnotationElementType` (`Freehand`, `LineArrow`, `Star`, `Circle`, `Rectangle`, `Text`), `color`, `thickness`, `center`, `size`, `rotation`, `textContent`, `duration`, and `List<StrokePoint>` (`position`, `timeOffset` for gradual stroke replay).

---

## 6. Metadata & Structured Trial Naming (`ClipMetadata` & `TrialSaveMetadata`)

[`ClipMetadata`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L126-L150) stores clip-level properties (`title`, `athleteName`, `coachName`, `isCoachStandard`, `referenceCoachClip`, `dateRecorded`, `dateModified`, `fps`, `durationSeconds`, `frameCount`, `sensorMode = "mocopi_Professional_12"`, `sensorCount = 12`, `skeleton = "UnityHumanoid"`, `avatarName = "Standard_Soccer_Player"`, `appVersion = "LeSoCo_v4.0.0"`, track presence booleans, and `polishNotes`).

It also embeds [`TrialSaveMetadata`](../Assets/Scripts/Serialization/LeSoCoClip.cs#L10-L124), which captures experimental/clinical context:
- **Identity & Session**: `participantPseudonym`, `expertiseCriterion`, `consentVersion`, `sessionId`, `sessionDateTime`, `venueSurface`, `operatorIds`, `weather`, `ballId`.
- **Trial & Outcome**: `trialId`, `natVarBlock`, `variationExtreme`, `repetition`, `kickingFoot`, `approachSide`, `startMarkerCoordinates`, `intendedZone`, `actualZoneCoordinates`, `outcomeResult`.
- **Event Timestamps**: `runUpTimestamp`, `preparationTimestamp`, `contactTimestamp`, `kickEndTimestamp`, `followThroughTimestamp`, `annotatorAndConfidence`.
- **Capture, QC & Traceability**: `sensorIdsLocations`, `receiverIds`, `appFirmwareVersion`, `calibrationId`, `exportedFrameTime`, `qcSlippage`, `qcDrift`, `qcDisconnect`, `qcDroppedFrame`, `qcSync`, `qcRetakeExclusionReason`, `rawBvhHash`, `videoFilenameHash`, `metadataVersion`, `preprocessingCommitModelVersion`.

`BuildFormattedTrialName()` (`LeSoCoClip.cs#L74-L98`) assembles non-empty tokens prefixed with `"PK"` and joined by `"_"`, sanitizing spaces and `Path.GetInvalidFileNameChars()` to `'_'` via `SanitizeToken()` (`LeSoCoClip.cs#L109-L118`).

---

## 7. Storage, Discovery & Coach/Trainee Routing

### 7.1 Default Directory Resolution (`MotionSerializer.GetDefaultDirectory`)
[`MotionSerializer.GetDefaultDirectory()`](../Assets/Scripts/Serialization/MotionSerializer.cs#L19-L58) resolves and creates `LeSoCo_Recordings`:
1. Primary: `<Environment.SpecialFolder.MyDocuments>/LeSoCo_Recordings`
2. Fallback (if Documents is inaccessible): `<Application.persistentDataPath>/LeSoCo_Recordings`

When enumerating clips, [`MotionFileManager.GetAvailableRecordingPaths()`](../Assets/Scripts/Serialization/MotionFileManager.cs#L590-L623) scans **both** directories for `*.lsc` files, deduplicates paths case-insensitively, and sorts newest-first by `File.GetLastWriteTimeUtc`.

### 7.2 Coach vs. Trainee Session Routing (`MotionFileManager.ImportClip`)
[`MotionFileManager.ImportClip(string filePath, bool setAsCoachStandard)`](../Assets/Scripts/Serialization/MotionFileManager.cs#L393-L419) enforces strict tab isolation based on `clip.metadata`:
- If `clip.metadata.isCoachStandard == true` OR `athleteName` equals `"Coach"` (case-insensitive), it routes to the **Coach** tab (`setAsCoachStandard = true` -> `replayManager.SetCoachBuffer(runtimeFrames, false, rawFrames)`).
- If `setAsCoachStandard` was requested for a clip whose `isCoachStandard == false` and `athleteName` is non-empty and not `"Coach"`, it overrides `isCoach = false` and routes to the **Trainee** tab (`replayManager.PrepareReviewData(runtimeFrames, rawFrames, runUp, windUp, impact, followThru)`).
- During `LoadClipInstance` (`MotionFileManager.cs#L497-L504`), if `clip.keyPoses` contains `WindUp` or `Impact` entries, their `frameIndex` values override the default `total / 4` and `total / 2` stage markers in `ReplayManager`.
