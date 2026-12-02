using UnityEngine;
using System.Collections.Generic;
using LeSoCo.Serialization;

namespace LeSoCo.UI
{
    public struct BodySurfaceAttachment
    {
        public bool isValid;
        public HumanBodyBones boneType;
        public Transform boneTransform;
        public Vector3 surfaceWorldPoint;
        public Vector3 surfaceWorldNormal;
        public Vector3 boneLocalPosition;
        public Vector3 boneLocalNormal;
        public string bodyPartName;
        public float distanceToQueryPoint;
    }

    /// <summary>
    /// Ensures humanoid character models have accurate 3D physics hitboxes/colliders
    /// on their bones so Sketchfab-style raycasts and note pinning work on the character model surface.
    /// </summary>
    public static class CharacterHitboxHelper
    {
        private static readonly HashSet<int> configuredAnimators = new HashSet<int>();

        /// <summary>
        /// Scans the scene and builds bone colliders on all active character model avatars.
        /// </summary>
        public static void EnsureCharacterColliders()
        {
            List<Animator> animators = new List<Animator>();

            ReplayManager replayMgr = Object.FindFirstObjectByType<ReplayManager>();
            if (replayMgr != null)
            {
                if (replayMgr.replayAvatarAnimator != null && !animators.Contains(replayMgr.replayAvatarAnimator))
                    animators.Add(replayMgr.replayAvatarAnimator);

                if (replayMgr.rawReplayAvatar != null && !animators.Contains(replayMgr.rawReplayAvatar))
                    animators.Add(replayMgr.rawReplayAvatar);

                if (replayMgr.liveAvatar != null)
                {
                    Animator liveAnim = replayMgr.liveAvatar.GetComponent<Animator>();
                    if (liveAnim != null && !animators.Contains(liveAnim))
                        animators.Add(liveAnim);
                }

                if (replayMgr.playerAnimator != null && !animators.Contains(replayMgr.playerAnimator))
                    animators.Add(replayMgr.playerAnimator);

                if (replayMgr.ghostVisualizer != null && replayMgr.ghostVisualizer.ghostAnimator != null && !animators.Contains(replayMgr.ghostVisualizer.ghostAnimator))
                    animators.Add(replayMgr.ghostVisualizer.ghostAnimator);
            }

            // Fallback: search for any animators in scene (including inactive avatars that may be toggled on)
            var allAnimators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var a in allAnimators)
            {
                if (a != null && a.isHuman && !animators.Contains(a))
                {
                    animators.Add(a);
                }
            }

            foreach (var anim in animators)
            {
                if (anim == null) continue;
                SetupAnimatorColliders(anim);
            }
        }

        private static void SetupAnimatorColliders(Animator anim)
        {
            if (anim == null || !anim.isHuman) return;

            int id = anim.GetInstanceID();
            Transform lfCheck = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (configuredAnimators.Contains(id) && (lfCheck == null || lfCheck.Find("FootHitbox") != null))
            {
                return;
            }
            configuredAnimators.Add(id);

            bool avatarVisible = IsAnimatorRendered(anim);

            // 1. Torso & Head
            SetupBoneSphere(anim, HumanBodyBones.Head, 0.13f, new Vector3(0f, 0.08f, 0.02f), "Head");
            SetupBoneCapsule(anim, HumanBodyBones.Neck, HumanBodyBones.Head, 0.07f, "Neck");
            SetupBoneCapsule(anim, HumanBodyBones.Spine, HumanBodyBones.Chest, 0.14f, "Spine");
            SetupBoneCapsule(anim, HumanBodyBones.Chest, HumanBodyBones.Neck, 0.16f, "Chest");
            SetupBoneSphere(anim, HumanBodyBones.Hips, 0.16f, Vector3.zero, "Hips");

            // 2. Arms
            SetupLimbCapsule(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.065f, "Left Upper Arm");
            SetupLimbCapsule(anim, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.055f, "Left Forearm");
            SetupBoneSphere(anim, HumanBodyBones.LeftHand, 0.06f, Vector3.zero, "Left Hand");

            SetupLimbCapsule(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.065f, "Right Upper Arm");
            SetupLimbCapsule(anim, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.055f, "Right Forearm");
            SetupBoneSphere(anim, HumanBodyBones.RightHand, 0.06f, Vector3.zero, "Right Hand");

            // 3. Legs & Feet (oriented dynamically from ankle -> toe & shin vectors to support CC4 and all Humanoid rigs)
            SetupLimbCapsule(anim, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.085f, "Left Thigh");
            SetupLimbCapsule(anim, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.07f, "Left Shin");
            SetupFootAndToeHitboxes(anim, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.LeftLowerLeg, "Left Foot");

            SetupLimbCapsule(anim, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.085f, "Right Thigh");
            SetupLimbCapsule(anim, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.07f, "Right Shin");
            SetupFootAndToeHitboxes(anim, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, HumanBodyBones.RightLowerLeg, "Right Foot");

            // Sync collider enabled state with current renderer visibility of this avatar
            var surfaces = anim.GetComponentsInChildren<CharacterModelSurface>(true);
            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] == null) continue;
                var col = surfaces[i].GetComponent<Collider>();
                if (col != null) col.enabled = avatarVisible;
            }
        }

        private static void SetupBoneSphere(Animator anim, HumanBodyBones bone, float radius, Vector3 centerOffset, string partName)
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t == null) return;

            Collider existing = t.GetComponent<Collider>();
            if (existing == null)
            {
                SphereCollider sc = t.gameObject.AddComponent<SphereCollider>();
                sc.radius = radius;
                sc.center = centerOffset;
            }

            EnsureSurfaceTag(t.gameObject, anim, bone, partName);
        }

        private static void SetupBoneCapsule(Animator anim, HumanBodyBones bone, HumanBodyBones childBone, float radius, string partName)
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t == null) return;

            Collider existing = t.GetComponent<Collider>();
            if (existing == null)
            {
                Transform ct = anim.GetBoneTransform(childBone);
                float height = (ct != null) ? Vector3.Distance(t.position, ct.position) : radius * 3f;
                CapsuleCollider cap = t.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = radius;
                cap.height = Mathf.Max(height, radius * 2f);
                cap.direction = 1; // Y-axis
                cap.center = new Vector3(0, height * 0.5f, 0);
            }

            EnsureSurfaceTag(t.gameObject, anim, bone, partName);
        }

        private static void SetupLimbCapsule(Animator anim, HumanBodyBones bone, HumanBodyBones childBone, float radius, string partName)
        {
            Transform parentT = anim.GetBoneTransform(bone);
            Transform childT = anim.GetBoneTransform(childBone);
            if (parentT == null) return;

            Transform existingHitbox = parentT.Find("LimbHitbox");
            if (existingHitbox != null) return;

            GameObject hbGO = new GameObject("LimbHitbox");
            hbGO.transform.SetParent(parentT, false);
            hbGO.transform.localPosition = Vector3.zero;

            float length = 0.35f;
            if (childT != null)
            {
                Vector3 childLocalPos = parentT.InverseTransformPoint(childT.position);
                length = childLocalPos.magnitude;
                if (length > 0.01f)
                {
                    hbGO.transform.localRotation = Quaternion.FromToRotation(Vector3.up, childLocalPos);
                }
            }

            CapsuleCollider cap = hbGO.AddComponent<CapsuleCollider>();
            cap.direction = 1; // Y-axis aligned
            cap.radius = radius;
            cap.height = Mathf.Max(length, radius * 2f);
            cap.center = new Vector3(0f, length * 0.5f, 0f);

            EnsureSurfaceTag(hbGO, anim, bone, partName);
        }

        private static void SetupFootAndToeHitboxes(
            Animator anim,
            HumanBodyBones footBone,
            HumanBodyBones toeBone,
            HumanBodyBones lowerLegBone,
            string partName)
        {
            Transform footT = anim.GetBoneTransform(footBone);
            if (footT == null) return;

            // Remove any legacy misoriented direct BoxCollider on the foot bone itself
            BoxCollider legacyFootBox = footT.GetComponent<BoxCollider>();
            if (legacyFootBox != null)
            {
                if (Application.isPlaying) Object.Destroy(legacyFootBox);
                else Object.DestroyImmediate(legacyFootBox);
            }

            Transform toeT = ResolveToeTransform(anim, footT, toeBone);
            Transform lowerLegT = anim.GetBoneTransform(lowerLegBone) ?? footT.parent;

            // Compute anatomical foot directions in world space so bone axis conventions (e.g. CC4 +Y forward vs +Z forward) never misalign the hitbox
            float ankleToToeDist = 0.135f;
            Vector3 footForwardWorld;
            if (toeT != null && Vector3.Distance(footT.position, toeT.position) > 0.03f)
            {
                Vector3 ankleToToe = toeT.position - footT.position;
                ankleToToeDist = ankleToToe.magnitude;
                footForwardWorld = ankleToToe / ankleToToeDist;
            }
            else
            {
                footForwardWorld = Vector3.ProjectOnPlane(anim.transform.forward, anim.transform.up);
                if (footForwardWorld.sqrMagnitude < 0.001f) footForwardWorld = anim.transform.forward;
                footForwardWorld.Normalize();
            }

            Vector3 shinUpWorld = (lowerLegT != null && Vector3.Distance(lowerLegT.position, footT.position) > 0.03f)
                ? (lowerLegT.position - footT.position).normalized
                : anim.transform.up;

            Vector3 footRightWorld = Vector3.Cross(shinUpWorld, footForwardWorld);
            if (footRightWorld.sqrMagnitude < 0.001f)
            {
                footRightWorld = Vector3.Cross(anim.transform.up, footForwardWorld);
                if (footRightWorld.sqrMagnitude < 0.001f) footRightWorld = anim.transform.right;
            }
            footRightWorld.Normalize();

            Vector3 footUpWorld = Vector3.Cross(footForwardWorld, footRightWorld).normalized;
            Quaternion footHitboxRotation = Quaternion.LookRotation(footForwardWorld, footUpWorld);

            // 1. Main FootHitbox covering heel, ankle, midfoot, instep, sole, and boot tip
            Transform existingFootHb = footT.Find("FootHitbox");
            GameObject footHbGO = existingFootHb != null ? existingFootHb.gameObject : new GameObject("FootHitbox");
            footHbGO.transform.SetParent(footT, false);
            footHbGO.transform.position = footT.position;
            footHbGO.transform.rotation = footHitboxRotation;
            footHbGO.transform.localScale = Vector3.one;

            BoxCollider footBox = footHbGO.GetComponent<BoxCollider>();
            if (footBox == null) footBox = footHbGO.AddComponent<BoxCollider>();

            float heelExtend = 0.065f;
            float toeTipExtend = 0.095f;
            float totalLength = heelExtend + ankleToToeDist + toeTipExtend;
            float zCenter = (ankleToToeDist + toeTipExtend - heelExtend) * 0.5f;

            footBox.size = new Vector3(0.135f, 0.115f, totalLength);
            footBox.center = new Vector3(0f, -0.005f, zCenter);

            EnsureSurfaceTag(footHbGO, anim, footBone, partName);
            EnsureSurfaceTag(footT.gameObject, anim, footBone, partName);

            // 2. Dedicated ToeHitbox on the toe bone so flexed toes / boot tips remain clickable in every kick pose
            if (toeT != null)
            {
                Transform existingToeHb = toeT.Find("ToeHitbox");
                GameObject toeHbGO = existingToeHb != null ? existingToeHb.gameObject : new GameObject("ToeHitbox");
                toeHbGO.transform.SetParent(toeT, false);
                toeHbGO.transform.position = toeT.position;
                toeHbGO.transform.rotation = footHitboxRotation;
                toeHbGO.transform.localScale = Vector3.one;

                CapsuleCollider toeCap = toeHbGO.GetComponent<CapsuleCollider>();
                if (toeCap == null) toeCap = toeHbGO.AddComponent<CapsuleCollider>();
                toeCap.direction = 2; // Z-axis (forward along toes)
                toeCap.radius = 0.062f;
                toeCap.height = 0.145f;
                toeCap.center = new Vector3(0f, 0f, 0.035f);

                HumanBodyBones taggedBone = (anim.GetBoneTransform(toeBone) != null) ? toeBone : footBone;
                EnsureSurfaceTag(toeHbGO, anim, taggedBone, partName);
            }
        }

        private static Transform ResolveToeTransform(Animator anim, Transform footT, HumanBodyBones toeBone)
        {
            Transform toeT = anim.GetBoneTransform(toeBone);
            if (toeT != null && Vector3.Distance(footT.position, toeT.position) > 0.03f)
            {
                return toeT;
            }

            Transform bestChild = null;
            float bestScore = 0f;
            for (int i = 0; i < footT.childCount; i++)
            {
                Transform child = footT.GetChild(i);
                if (child == null) continue;
                string n = child.name;
                if (n.IndexOf("Hitbox", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("ShareBone", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                float dist = Vector3.Distance(footT.position, child.position);
                if (dist < 0.03f) continue;

                float score = dist + (n.IndexOf("Toe", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 10f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestChild = child;
                }
            }
            return bestChild ?? toeT;
        }

        private static bool IsAnimatorRendered(Animator anim)
        {
            if (anim == null || !anim.gameObject.activeInHierarchy) return false;
            var renderers = anim.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0) return true; // Support headless/test rigs without mesh renderers
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.GetComponentInParent<Annotation3DMarker>(true) != null) continue;
                if (r.enabled) return true;
            }
            return false;
        }

        private static void EnsureSurfaceTag(GameObject go, Animator anim, HumanBodyBones bone, string partName)
        {
            CharacterModelSurface cms = go.GetComponent<CharacterModelSurface>();
            if (cms == null) cms = go.AddComponent<CharacterModelSurface>();
            cms.rootAnimator = anim;
            cms.boneType = bone;
            cms.bodyPartName = partName;
        }

        /// <summary>
        /// Raycasts strictly against character model surfaces. Returns true only if the ray hits a visible character model.
        /// </summary>
        public static bool RaycastCharacter(Ray ray, out RaycastHit hit, float maxDistance = 60f)
        {
            hit = default;

            // Sync collider poses immediately in case ReplayManager scrubbed/paused bones while Physics.autoSyncTransforms is false
            Physics.SyncTransforms();

            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance);
            if (hits == null || hits.Length == 0) return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                // Ignore existing 3D annotation pin spheres so placing multiple pins close together always hits the character surface
                if (h.collider.GetComponentInParent<Annotation3DMarker>() != null) continue;
                CharacterModelSurface cms = h.collider.GetComponentInParent<CharacterModelSurface>();
                if (cms != null && (cms.rootAnimator == null || IsAnimatorRendered(cms.rootAnimator)))
                {
                    hit = h;
                    return true;
                }
            }

            return false;
        }

        private static readonly HumanBodyBones[] TrackedHumanBones = new HumanBodyBones[]
        {
            HumanBodyBones.Head, HumanBodyBones.Neck, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
        };

        /// <summary>
        /// Resolves the target humanoid Animator for a Coach clip or Trainee clip.
        /// </summary>
        public static Animator ResolveAnimatorForClip(ReplayManager replayMgr, bool isCoachClip)
        {
            if (replayMgr == null)
            {
                replayMgr = Object.FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }

            if (replayMgr != null)
            {
                replayMgr.EnsureAvatarReferences();

                if (isCoachClip)
                {
                    if (replayMgr.showingRawData &&
                        replayMgr.rawReplayAvatar != null &&
                        replayMgr.rawReplayAvatar.gameObject.activeInHierarchy &&
                        replayMgr.rawReplayAvatar.isHuman)
                    {
                        return replayMgr.rawReplayAvatar;
                    }

                    if (replayMgr.replayAvatarAnimator != null && replayMgr.replayAvatarAnimator.isHuman)
                    {
                        return replayMgr.replayAvatarAnimator;
                    }
                    if (replayMgr.playerAnimator != null && replayMgr.playerAnimator.isHuman)
                    {
                        return replayMgr.playerAnimator;
                    }
                    if (replayMgr.liveAvatar != null)
                    {
                        var liveAnim = replayMgr.liveAvatar.GetComponent<Animator>() ?? replayMgr.liveAvatar.GetComponentInChildren<Animator>(true);
                        if (liveAnim != null && liveAnim.isHuman) return liveAnim;
                    }
                }
                else
                {
                    if (replayMgr.ghostVisualizer != null &&
                        replayMgr.ghostVisualizer.ghostAnimator != null &&
                        replayMgr.ghostVisualizer.ghostAnimator.isHuman)
                    {
                        return replayMgr.ghostVisualizer.ghostAnimator;
                    }

                    Animator activePrimary = replayMgr.GetActivePrimaryAnimator();
                    if (activePrimary != null && activePrimary.isHuman)
                    {
                        return activePrimary;
                    }
                }
            }

            var allAnims = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allAnims.Length; i++)
            {
                if (allAnims[i] != null && allAnims[i].isHuman)
                {
                    return allAnims[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Finds the nearest bone transform on the character model to a given 3D world position.
        /// </summary>
        public static Transform FindNearestBone(Vector3 worldPos, float maxDistance = float.MaxValue)
        {
            ReplayManager replayMgr = Object.FindFirstObjectByType<ReplayManager>();
            Animator anim = (replayMgr != null)
                ? replayMgr.GetActivePrimaryAnimator()
                : Object.FindFirstObjectByType<Animator>();

            return FindNearestBoneOnAnimator(anim, worldPos, out _, maxDistance);
        }

        public static Transform FindNearestBoneOnAnimator(
            Animator anim,
            Vector3 worldPos,
            out HumanBodyBones matchedBone,
            float maxDistance = float.MaxValue)
        {
            matchedBone = HumanBodyBones.LastBone;
            if (anim == null || !anim.isHuman) return null;

            Transform bestBone = null;
            float bestDist = maxDistance;

            for (int i = 0; i < TrackedHumanBones.Length; i++)
            {
                HumanBodyBones b = TrackedHumanBones[i];
                Transform t = anim.GetBoneTransform(b);
                if (t != null)
                {
                    float d = Vector3.Distance(t.position, worldPos);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestBone = t;
                        matchedBone = b;
                    }
                }
            }

            return bestBone;
        }

        /// <summary>
        /// Projects any 3D query point directly onto the closest body part collider surface of <paramref name="anim"/>,
        /// returning the anatomical bone and exact bone-local coordinates so markers attach flush to the body part and never float.
        /// </summary>
        public static bool TrySnapToNearestBodySurface(
            Animator anim,
            Vector3 queryWorldPoint,
            out BodySurfaceAttachment result,
            float surfaceLift = 0f)
        {
            result = default;
            if (anim == null || !anim.isHuman) return false;

            SetupAnimatorColliders(anim);

            var surfaces = anim.GetComponentsInChildren<CharacterModelSurface>(true);
            float bestDist = float.MaxValue;
            CharacterModelSurface bestSurface = null;
            Vector3 bestSurfPt = Vector3.zero;
            Vector3 bestSurfNormal = Vector3.forward;

            if (surfaces != null)
            {
                for (int i = 0; i < surfaces.Length; i++)
                {
                    CharacterModelSurface cms = surfaces[i];
                    if (cms == null || cms.boneType == HumanBodyBones.LastBone) continue;

                    Collider col = cms.GetComponent<Collider>();
                    if (col == null) continue;

                    if (ComputeClosestPointOnCollider(col, queryWorldPoint, out Vector3 surfPt, out Vector3 surfNormal, out float dist))
                    {
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            bestSurface = cms;
                            bestSurfPt = surfPt;
                            bestSurfNormal = surfNormal;
                        }
                    }
                }
            }

            if (bestSurface != null)
            {
                Transform boneT = anim.GetBoneTransform(bestSurface.boneType);
                if (boneT == null) boneT = bestSurface.transform;

                Vector3 attachedWorld = bestSurfPt + bestSurfNormal * surfaceLift;
                result = new BodySurfaceAttachment
                {
                    isValid = true,
                    boneType = bestSurface.boneType,
                    boneTransform = boneT,
                    surfaceWorldPoint = attachedWorld,
                    surfaceWorldNormal = bestSurfNormal,
                    boneLocalPosition = boneT.InverseTransformPoint(attachedWorld),
                    boneLocalNormal = boneT.InverseTransformDirection(bestSurfNormal),
                    bodyPartName = !string.IsNullOrEmpty(bestSurface.bodyPartName) ? bestSurface.bodyPartName : bestSurface.boneType.ToString(),
                    distanceToQueryPoint = bestDist
                };
                return true;
            }

            // Fallback if no CharacterModelSurface colliders were present on the rig
            Transform fallbackBone = FindNearestBoneOnAnimator(anim, queryWorldPoint, out HumanBodyBones fallbackType);
            if (fallbackBone != null && fallbackType != HumanBodyBones.LastBone)
            {
                Vector3 toQuery = queryWorldPoint - fallbackBone.position;
                float rawDist = toQuery.magnitude;
                Vector3 dir = rawDist > 1e-5f ? (toQuery / rawDist) : fallbackBone.forward;
                float clampedOffset = Mathf.Clamp(rawDist, 0.04f, 0.12f);
                Vector3 attachedWorld = fallbackBone.position + dir * clampedOffset;

                result = new BodySurfaceAttachment
                {
                    isValid = true,
                    boneType = fallbackType,
                    boneTransform = fallbackBone,
                    surfaceWorldPoint = attachedWorld,
                    surfaceWorldNormal = dir,
                    boneLocalPosition = fallbackBone.InverseTransformPoint(attachedWorld),
                    boneLocalNormal = fallbackBone.InverseTransformDirection(dir),
                    bodyPartName = fallbackType.ToString(),
                    distanceToQueryPoint = Mathf.Max(0f, rawDist - 0.12f)
                };
                return true;
            }

            return false;
        }

        private static bool ComputeClosestPointOnCollider(
            Collider col,
            Vector3 queryWorldPoint,
            out Vector3 surfaceWorldPoint,
            out Vector3 outwardWorldNormal,
            out float distanceToSurface)
        {
            surfaceWorldPoint = queryWorldPoint;
            outwardWorldNormal = Vector3.forward;
            distanceToSurface = float.MaxValue;
            if (col == null) return false;

            Transform t = col.transform;

            if (col is SphereCollider sc)
            {
                Vector3 centerWorld = t.TransformPoint(sc.center);
                Vector3 ls = t.lossyScale;
                float maxScale = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                float radius = Mathf.Max(0.01f, sc.radius * maxScale);
                float tightMeshRadius = Mathf.Max(0.01f, radius * 0.82f);

                Vector3 delta = queryWorldPoint - centerWorld;
                float d = delta.magnitude;
                outwardWorldNormal = d > 1e-5f ? (delta / d) : t.forward;
                surfaceWorldPoint = centerWorld + outwardWorldNormal * tightMeshRadius;
                distanceToSurface = Mathf.Max(0f, d - radius);
                return true;
            }

            if (col is CapsuleCollider cc)
            {
                Vector3 localAxis = cc.direction == 0
                    ? Vector3.right
                    : (cc.direction == 2 ? Vector3.forward : Vector3.up);

                float halfSeg = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
                Vector3 pA = t.TransformPoint(cc.center - localAxis * halfSeg);
                Vector3 pB = t.TransformPoint(cc.center + localAxis * halfSeg);

                Vector3 ab = pB - pA;
                float abLenSq = ab.sqrMagnitude;
                float u = abLenSq > 1e-7f ? Mathf.Clamp01(Vector3.Dot(queryWorldPoint - pA, ab) / abLenSq) : 0f;
                Vector3 segPt = pA + ab * u;

                Vector3 ls = t.lossyScale;
                float perpScale = cc.direction == 0
                    ? Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))
                    : (cc.direction == 2
                        ? Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y))
                        : Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)));
                float radius = Mathf.Max(0.01f, cc.radius * perpScale);
                float tightMeshRadius = Mathf.Max(0.01f, radius * 0.82f);

                Vector3 delta = queryWorldPoint - segPt;
                float d = delta.magnitude;
                outwardWorldNormal = d > 1e-5f ? (delta / d) : t.forward;
                surfaceWorldPoint = segPt + outwardWorldNormal * tightMeshRadius;
                distanceToSurface = Mathf.Max(0f, d - radius);
                return true;
            }

            if (col is BoxCollider bc)
            {
                Vector3 localQuery = t.InverseTransformPoint(queryWorldPoint) - bc.center;
                Vector3 half = bc.size * 0.5f;
                Vector3 clamped = new Vector3(
                    Mathf.Clamp(localQuery.x, -half.x, half.x),
                    Mathf.Clamp(localQuery.y, -half.y, half.y),
                    Mathf.Clamp(localQuery.z, -half.z, half.z));

                Vector3 diffLocal = localQuery - clamped;
                if (diffLocal.sqrMagnitude > 1e-8f)
                {
                    surfaceWorldPoint = t.TransformPoint(bc.center + clamped);
                    Vector3 worldDiff = queryWorldPoint - surfaceWorldPoint;
                    float d = worldDiff.magnitude;
                    outwardWorldNormal = d > 1e-5f ? (worldDiff / d) : t.up;
                    distanceToSurface = d;
                }
                else
                {
                    // Query point is inside the box: project out to the closest face
                    float dx = half.x - Mathf.Abs(localQuery.x);
                    float dy = half.y - Mathf.Abs(localQuery.y);
                    float dz = half.z - Mathf.Abs(localQuery.z);

                    Vector3 facePt = localQuery;
                    Vector3 localNorm;
                    if (dx <= dy && dx <= dz)
                    {
                        float sx = localQuery.x >= 0f ? 1f : -1f;
                        facePt.x = sx * half.x;
                        localNorm = new Vector3(sx, 0f, 0f);
                    }
                    else if (dy <= dx && dy <= dz)
                    {
                        float sy = localQuery.y >= 0f ? 1f : -1f;
                        facePt.y = sy * half.y;
                        localNorm = new Vector3(0f, sy, 0f);
                    }
                    else
                    {
                        float sz = localQuery.z >= 0f ? 1f : -1f;
                        facePt.z = sz * half.z;
                        localNorm = new Vector3(0f, 0f, sz);
                    }

                    surfaceWorldPoint = t.TransformPoint(bc.center + facePt);
                    outwardWorldNormal = t.TransformDirection(localNorm).normalized;
                    if (outwardWorldNormal.sqrMagnitude < 1e-5f) outwardWorldNormal = Vector3.up;
                    distanceToSurface = 0f;
                }
                return true;
            }

            return false;
        }

        /// <summary>
        /// Normalizes annotation tag numbering (1..N) and resolves legacy world-space annotations
        /// (recorded under older avatar root rotations/origins or at different frames) into exact
        /// humanoid body-part attachments at each annotation's frameIndex.
        /// </summary>
        public static void ResolveAndAttachClipAnnotations(
            LeSoCoClip clip,
            Animator targetAnim,
            IReadOnlyList<KinematicRingBuffer.FrameData> clipFrames = null,
            ReplayManager replayMgr = null)
        {
            if (clip == null || clip.annotations == null || clip.annotations.Count == 0) return;

            // 1. Clean nulls & normalize sequential tagIDs (1..N) and valid frame indices
            clip.annotations.RemoveAll(a => a == null);
            if (clip.annotations.Count == 0) return;

            bool needsTagNormalization = false;
            var seenTags = new HashSet<int>();
            for (int i = 0; i < clip.annotations.Count; i++)
            {
                int tag = clip.annotations[i].tagID;
                if (tag <= 0 || tag > clip.annotations.Count || !seenTags.Add(tag))
                {
                    needsTagNormalization = true;
                    break;
                }
            }

            if (needsTagNormalization)
            {
                clip.annotations.Sort((a, b) =>
                {
                    int ta = a.tagID > 0 ? a.tagID : int.MaxValue;
                    int tb = b.tagID > 0 ? b.tagID : int.MaxValue;
                    int cmp = ta.CompareTo(tb);
                    return cmp != 0 ? cmp : a.frameIndex.CompareTo(b.frameIndex);
                });

                for (int i = 0; i < clip.annotations.Count; i++)
                {
                    clip.annotations[i].tagID = i + 1;
                }
            }
            else
            {
                clip.annotations.Sort((a, b) => a.tagID.CompareTo(b.tagID));
            }

            if ((clipFrames == null || clipFrames.Count == 0) && clip.HasMotionFrames(0))
            {
                clipFrames = clip.ToRuntimeFrames(useRaw: false);
            }

            int totalFrames = clipFrames != null ? clipFrames.Count : 0;
            for (int i = 0; i < clip.annotations.Count; i++)
            {
                var ann = clip.annotations[i];
                if (ann.keyPoseID > 0 && clip.keyPoses != null)
                {
                    var matchingPose = clip.keyPoses.Find(p => p != null && p.poseID == ann.keyPoseID);
                    if (matchingPose != null && (ann.frameIndex < 0 || (totalFrames > 0 && ann.frameIndex >= totalFrames)))
                    {
                        ann.frameIndex = matchingPose.frameIndex;
                    }
                }
                if (totalFrames > 0)
                {
                    ann.frameIndex = Mathf.Clamp(ann.frameIndex, 0, totalFrames - 1);
                }
            }

            if (targetAnim == null || !targetAnim.isHuman) return;

            // Check if any annotation lacks bone attachment metadata (e.g. imported old .lsc motion data)
            var unresolved = new List<SpatialAnnotation>();
            for (int i = 0; i < clip.annotations.Count; i++)
            {
                if (!clip.annotations[i].TryGetAttachedBone(out _))
                {
                    unresolved.Add(clip.annotations[i]);
                }
            }
            if (unresolved.Count == 0) return;

            SetupAnimatorColliders(targetAnim);

            // Ensure Ghost Trainee container is aligned to the stage home transform before evaluating world coordinates
            if (replayMgr != null &&
                replayMgr.ghostVisualizer != null &&
                replayMgr.ghostVisualizer.ghostAnimator == targetAnim &&
                replayMgr.ghostContainer != null &&
                replayMgr.ghostContainer != replayMgr.transform)
            {
                Transform solidT = replayMgr.liveAvatar != null
                    ? replayMgr.liveAvatar.transform
                    : (replayMgr.replayAvatarAnimator != null ? replayMgr.replayAvatarAnimator.transform : null);
                if (solidT != null && !(replayMgr.isReviewMode && !replayMgr.IsCoachModeActive() && replayMgr.isSideBySide))
                {
                    replayMgr.ghostContainer.position = solidT.position;
                    replayMgr.ghostContainer.rotation = solidT.rotation;
                    if (targetAnim.transform != replayMgr.ghostContainer && targetAnim.transform.IsChildOf(replayMgr.ghostContainer))
                    {
                        targetAnim.transform.localPosition = Vector3.zero;
                        targetAnim.transform.localRotation = Quaternion.identity;
                    }
                }
            }

            // Snapshot current skeleton pose so we can restore it cleanly after frame-accurate attachment solving
            Transform hipsT = targetAnim.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 savedHipsLocalPos = hipsT != null ? hipsT.localPosition : Vector3.zero;
            var savedRotations = new Dictionary<HumanBodyBones, Quaternion>();
            foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (b == HumanBodyBones.LastBone) continue;
                Transform bt = targetAnim.GetBoneTransform(b);
                if (bt != null) savedRotations[b] = bt.localRotation;
            }

            Vector3 currRootPos = targetAnim.transform.position;
            Quaternion currRootRot = targetAnim.transform.rotation;
            Vector3 hipsRotOffset = replayMgr != null ? replayMgr.hipsRotationOffset : Vector3.zero;
            bool enforceGround = replayMgr == null || !replayMgr.showingRawData;

            try
            {
                // Candidate legacy root transforms:
                // [0] Current scene avatar root (v1.3.8+)
                // [1] Pre-v1.3.8 identity root at origin (before commit 7864f5452 rotated the character model ~168 deg)
                // [2] Identity rotation at current root position
                // [3..6] Legacy 180 / +/-90 yaw orientations
                var candidates = new (Vector3 pos, Quaternion rot, float bias)[]
                {
                    (currRootPos, currRootRot, -0.015f),
                    (Vector3.zero, Quaternion.identity, 0f),
                    (currRootPos, Quaternion.identity, 0.001f),
                    (Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.002f),
                    (currRootPos, Quaternion.Euler(0f, 180f, 0f), 0.003f),
                    (Vector3.zero, Quaternion.Euler(0f, 90f, 0f), 0.004f),
                    (Vector3.zero, Quaternion.Euler(0f, -90f, 0f), 0.004f)
                };

                int bestCandidateIdx = 0;
                float bestTotalScore = float.MaxValue;

                for (int c = 0; c < candidates.Length; c++)
                {
                    float totalScore = candidates[c].bias;
                    for (int i = 0; i < unresolved.Count; i++)
                    {
                        SpatialAnnotation ann = unresolved[i];
                        if (totalFrames > 0)
                        {
                            PoseAnimatorAtFrame(targetAnim, clipFrames[ann.frameIndex], hipsRotOffset, enforceGround);
                        }

                        Vector3 mappedFocus = MapPointBetweenRoots(
                            ann.cameraFocusPoint,
                            candidates[c].pos,
                            candidates[c].rot,
                            currRootPos,
                            currRootRot);

                        if (TrySnapToNearestBodySurface(targetAnim, mappedFocus, out BodySurfaceAttachment surf))
                        {
                            totalScore += surf.distanceToQueryPoint;
                        }
                    }

                    if (totalScore < bestTotalScore)
                    {
                        bestTotalScore = totalScore;
                        bestCandidateIdx = c;
                    }
                }

                Vector3 oldRootPos = candidates[bestCandidateIdx].pos;
                Quaternion oldRootRot = candidates[bestCandidateIdx].rot;
                Quaternion rootRotDelta = currRootRot * Quaternion.Inverse(oldRootRot);
                bool hasRootTransformDelta =
                    Quaternion.Angle(oldRootRot, currRootRot) > 0.5f ||
                    Vector3.Distance(oldRootPos, currRootPos) > 0.01f;

                // Resolve each legacy annotation at its exact frameIndex (or best matching frame if legacy frameIndex was unset)
                for (int i = 0; i < unresolved.Count; i++)
                {
                    SpatialAnnotation ann = unresolved[i];
                    int resolvedFrame = ann.frameIndex;

                    Vector3 mappedFocus = MapPointBetweenRoots(
                        ann.cameraFocusPoint,
                        oldRootPos,
                        oldRootRot,
                        currRootPos,
                        currRootRot);

                    if (totalFrames > 0)
                    {
                        PoseAnimatorAtFrame(targetAnim, clipFrames[resolvedFrame], hipsRotOffset, enforceGround);
                    }

                    TrySnapToNearestBodySurface(targetAnim, mappedFocus, out BodySurfaceAttachment attach);

                    // If legacy v1.2 file left frameIndex at 0 while the pin was placed at a later frame where the athlete moved
                    if (totalFrames > 1 &&
                        ann.frameIndex == 0 &&
                        ann.keyPoseID <= 0 &&
                        attach.isValid &&
                        attach.distanceToQueryPoint > 0.30f)
                    {
                        float bestFrameDist = attach.distanceToQueryPoint;
                        int bestFrame = 0;
                        int step = Mathf.Max(1, totalFrames / 60);
                        for (int f = 0; f < totalFrames; f += step)
                        {
                            PoseAnimatorAtFrame(targetAnim, clipFrames[f], hipsRotOffset, enforceGround);
                            if (TrySnapToNearestBodySurface(targetAnim, mappedFocus, out var candidateAttach) &&
                                candidateAttach.distanceToQueryPoint < bestFrameDist)
                            {
                                bestFrameDist = candidateAttach.distanceToQueryPoint;
                                bestFrame = f;
                            }
                        }

                        if (bestFrameDist < 0.20f)
                        {
                            resolvedFrame = bestFrame;
                            ann.frameIndex = resolvedFrame;
                        }

                        PoseAnimatorAtFrame(targetAnim, clipFrames[resolvedFrame], hipsRotOffset, enforceGround);
                        TrySnapToNearestBodySurface(targetAnim, mappedFocus, out attach);
                    }

                    // If point still had a horizontal root offset (e.g. SideBySide 1.2m offset or different Mocopi calibration origin),
                    // recenter horizontally toward the skeleton's Hips while preserving vertical anatomical height & limb side
                    if (attach.isValid && attach.distanceToQueryPoint > 0.25f && hipsT != null)
                    {
                        Vector3 hipsWorld = hipsT.position;
                        Vector3 horizFromHips = new Vector3(mappedFocus.x - hipsWorld.x, 0f, mappedFocus.z - hipsWorld.z);
                        float horizMag = horizFromHips.magnitude;
                        if (horizMag > 0.22f)
                        {
                            horizFromHips = horizFromHips.normalized * 0.16f;
                        }
                        Vector3 recenteredQuery = new Vector3(
                            hipsWorld.x + horizFromHips.x,
                            mappedFocus.y,
                            hipsWorld.z + horizFromHips.z);

                        TrySnapToNearestBodySurface(targetAnim, recenteredQuery, out attach);
                    }

                    if (attach.isValid)
                    {
                        ann.hasBoneAttachment = true;
                        ann.attachedBoneName = attach.boneType.ToString();
                        ann.boneLocalPosition = attach.boneLocalPosition;
                        ann.boneLocalNormal = attach.boneLocalNormal;
                        ann.bodyPartName = attach.bodyPartName;
                        ann.cameraFocusPoint = attach.surfaceWorldPoint;
                    }

                    if (hasRootTransformDelta)
                    {
                        if (ann.cameraPosition != Vector3.zero)
                        {
                            ann.cameraPosition = MapPointBetweenRoots(ann.cameraPosition, oldRootPos, oldRootRot, currRootPos, currRootRot);
                        }
                        if (ann.cameraRotation != Quaternion.identity)
                        {
                            ann.cameraRotation = rootRotDelta * ann.cameraRotation;
                        }
                        if (ann.hasCustomCameraView && ann.cameraPivotOffset != Vector3.zero)
                        {
                            ann.cameraPivotOffset = rootRotDelta * ann.cameraPivotOffset;
                        }
                        if (ann.elements != null)
                        {
                            for (int e = 0; e < ann.elements.Count; e++)
                            {
                                var elem = ann.elements[e];
                                if (elem == null) continue;
                                if (elem.center != Vector3.zero)
                                {
                                    elem.center = MapPointBetweenRoots(elem.center, oldRootPos, oldRootRot, currRootPos, currRootRot);
                                }
                                if (elem.points != null)
                                {
                                    for (int p = 0; p < elem.points.Count; p++)
                                    {
                                        if (elem.points[p] != null)
                                        {
                                            elem.points[p].position = MapPointBetweenRoots(
                                                elem.points[p].position,
                                                oldRootPos,
                                                oldRootRot,
                                                currRootPos,
                                                currRootRot);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                // Restore original skeleton pose cleanly
                if (hipsT != null) hipsT.localPosition = savedHipsLocalPos;
                foreach (var kvp in savedRotations)
                {
                    Transform bt = targetAnim.GetBoneTransform(kvp.Key);
                    if (bt != null) bt.localRotation = kvp.Value;
                }
            }
        }

        private static Vector3 MapPointBetweenRoots(
            Vector3 worldPtInOld,
            Vector3 oldRootPos,
            Quaternion oldRootRot,
            Vector3 currRootPos,
            Quaternion currRootRot)
        {
            Vector3 localInOld = Quaternion.Inverse(oldRootRot) * (worldPtInOld - oldRootPos);
            return currRootPos + (currRootRot * localInOld);
        }

        private static void PoseAnimatorAtFrame(
            Animator anim,
            KinematicRingBuffer.FrameData frame,
            Vector3 hipsRotationOffset,
            bool enforceGroundContact)
        {
            if (anim == null || frame == null) return;

            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null && frame.hipPosition != Vector3.zero)
            {
                hips.localPosition = frame.hipPosition;
            }

            if (frame.boneRotations != null)
            {
                foreach (var kvp in frame.boneRotations)
                {
                    Transform bone = anim.GetBoneTransform(kvp.Key);
                    if (bone != null)
                    {
                        bone.localRotation = (kvp.Key == HumanBodyBones.Hips && hipsRotationOffset != Vector3.zero)
                            ? Quaternion.Euler(hipsRotationOffset) * kvp.Value
                            : kvp.Value;
                    }
                }
            }

            if (enforceGroundContact && hips != null)
            {
                Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

                float lowestContact = float.MaxValue;
                if (lFoot != null) lowestContact = Mathf.Min(lowestContact, lFoot.position.y - 0.08f);
                if (rFoot != null) lowestContact = Mathf.Min(lowestContact, rFoot.position.y - 0.08f);
                if (lToes != null) lowestContact = Mathf.Min(lowestContact, lToes.position.y - 0.025f);
                if (rToes != null) lowestContact = Mathf.Min(lowestContact, rToes.position.y - 0.025f);

                if (lowestContact < 0f)
                {
                    hips.position += Vector3.up * (-lowestContact);
                }
            }
        }
    }
}
