using UnityEngine;
using System.Collections.Generic;

namespace LeSoCo.UI
{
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

        /// <summary>
        /// Finds the nearest bone transform on the character model to a given 3D world position.
        /// </summary>
        public static Transform FindNearestBone(Vector3 worldPos, float maxDistance = 0.8f)
        {
            ReplayManager replayMgr = Object.FindFirstObjectByType<ReplayManager>();
            Animator anim = (replayMgr != null) 
                ? replayMgr.GetActivePrimaryAnimator() 
                : Object.FindFirstObjectByType<Animator>();

            if (anim == null || !anim.isHuman) return null;

            HumanBodyBones[] testBones = new HumanBodyBones[]
            {
                HumanBodyBones.Head, HumanBodyBones.Neck, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
            };

            Transform bestBone = null;
            float bestDist = maxDistance;

            foreach (var b in testBones)
            {
                Transform t = anim.GetBoneTransform(b);
                if (t != null)
                {
                    float d = Vector3.Distance(t.position, worldPos);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestBone = t;
                    }
                }
            }

            return bestBone;
        }
    }
}
