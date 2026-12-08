# `.lsc` (LeSoCo Motion Clip) Format Walkthrough

The **`.lsc`** container is LeSoCo's native JSON-based motion capture format (`format: "LSC"`, `formatVersion: "1.3"`). Unlike standard animation exports (such as FBX or BVH) that only store skeletal transforms, `.lsc` packages **raw and filtered IMU motion tracks**, **trial and session metadata**, **key poses**, and **3D spatial annotations** into a single local-first file.

---

## 1. High-Level Lifecycle

```mermaid
flowchart LR
    A[Sony Mocopi UDP Stream] --> B[KinematicRingBuffer]
    B --> C[LeSoCoClip.CreateFromBuffer]
    C --> D[MotionSerializer.SaveClipToFile]
    D --> E[".lsc JSON File on Disk"]
    E --> F[MotionSerializer.LoadClipFromFile]
    F --> G[LeSoCoClip.ToRuntimeFrames]
    G --> H[ReplayManager & Jog-Shuttle]
```

1. **Live Capture**: Incoming Sony Mocopi sensor data is buffered in `KinematicRingBuffer` (`KinematicRingBuffer.FrameData`).
2. **Packaging**: `LeSoCoClip.CreateFromBuffer(...)` packages the buffer into a `LeSoCoClip` object with `rawMotion`, `polishedMotion`, `keyPoses`, `annotations`, and `metadata`.
3. **Serialization**: `MotionSerializer.SaveClipToFile(...)` calls `clip.EnsureV13Format()`, serializes the clip via `UnityEngine.JsonUtility.ToJson(clip, prettyPrint)`, and writes it to disk with the `.lsc` extension.
4. **Deserialization & Upgrade**: `MotionSerializer.LoadClipFromFile(...)` reads the JSON, reconstructs `LeSoCoClip`, and runs `EnsureV13Format()` to automatically upgrade legacy v1.2 clips.
5. **Playback**: `clip.ToRuntimeFrames(useRaw)` unpacks either `rawMotion` or `polishedMotion` (falling back to legacy `frames` if needed) into `KinematicRingBuffer.FrameData` for playback and scrubbing.

---

## 2. Default Storage Location

`MotionSerializer.GetDefaultDirectory()` resolves the recording directory in this order:
1. `<User Documents>/LeSoCo_Recordings`
2. Fallback: `<Application.persistentDataPath>/LeSoCo_Recordings`

---

## 3. `.lsc` v1.3 Container Structure

Every `.lsc` file serializes a [`LeSoCoClip`](../Assets/Scripts/Serialization/LeSoCoClip.cs) root object:

| Field | Type | Purpose |
| :--- | :--- | :--- |
| `format` | `string` | Container identifier (`"LSC"`). |
| `formatVersion` | `string` | Schema version (`"1.3"`). |
| `metadata` | `ClipMetadata` | Clip, athlete/coach, sensor, and trial metadata. |
| `rawMotion` | `LscMotionTrack` | Unfiltered/raw motion track preserved for QC and diagnostics. |
| `polishedMotion` | `LscMotionTrack` | Filtered/smoothed motion track used for standard playback. |
| `keyPoses` | `List<KeyPoseData>` | Up to 5 key pose snapshots (`MAX_KEY_POSES_PER_CLIP = 5`). |
| `annotations` | `List<SpatialAnnotation>` | 3D spatial markers and diagnostic notes pinned to the clip. |
| `frames` | `List<SerializableMotionFrame>` | Legacy v1.2 frame list kept for backward compatibility. |

---

## 4. Metadata & Trial Naming (`ClipMetadata` & `TrialSaveMetadata`)

`ClipMetadata` stores session-level properties such as:
- `title`, `athleteName`, `coachName`, `isCoachStandard`, `referenceCoachClip`
- `dateRecorded`, `dateModified`, `appVersion` (e.g. `LeSoCo_v1.3.10`)
- `fps` (default `60`), `durationSeconds`, `frameCount`
- `sensorMode` (`"mocopi_Professional_12"`), `sensorCount` (`12`), `skeleton` (`"UnityHumanoid"`), `avatarName`
- Track flags: `hasRawMotion`, `hasPolishedMotion`, `hasKeyPoses`, `hasAnnotations`

It also embeds `trialMetadata` (`TrialSaveMetadata`), which supports structured naming via `BuildFormattedTrialName()`:
```text
PK_{participant}_{session}_{block}_{foot}_{target}_{trial}_v{schema}
Example: PK_EXP01_S01_NAT_R_UR_T03_v1.0
```
`TrialSaveMetadata` also records capture context, outcome, event timestamps, sensor/firmware IDs, QC flags (`qcSlippage`, `qcDrift`, `qcDisconnect`, `qcDroppedFrame`, `qcSync`), and traceability hashes (`rawBvhHash`, `videoFilenameHash`).

---

## 5. Dual-Track Motion & Backward Compatibility

- **Dual Tracks**: When `CreateFromBuffer` runs, `polishedMotion` is serialized from the main buffer and `rawMotion` is serialized from `rawBuffer` (or mirrors the main buffer if `rawBuffer` is omitted).
- **Selecting a Track**: Calling `ToRuntimeFrames(useRaw: true)` loads `rawMotion` for raw telemetry inspection; `ToRuntimeFrames(useRaw: false)` loads `polishedMotion` for smooth replay.
- **Legacy v1.2 Support**: Older `.lsc` files that only contain `frames` (`List<SerializableMotionFrame>` with `timeStamp`, `hipPosition`, `rightFootPos`, `rightKneePos`, and `boneRotations`) are still readable and automatically upgraded by `EnsureV13Format()`.
