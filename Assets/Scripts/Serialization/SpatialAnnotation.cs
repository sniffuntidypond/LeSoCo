using System.Collections.Generic;
using UnityEngine;

namespace LeSoCo.Serialization
{
    public enum AnnotationElementType
    {
        Freehand,
        LineArrow,
        Star,
        Circle,
        Rectangle,
        Text
    }

    /// <summary>
    /// Represents a single 2D or 3D point in a stroke or shape.
    /// </summary>
    [System.Serializable]
    public class StrokePoint
    {
        public Vector3 position;
        public float timeOffset; // For gradual stroke animation replay

        public StrokePoint Clone()
        {
            return new StrokePoint
            {
                position = this.position,
                timeOffset = this.timeOffset
            };
        }
    }

    /// <summary>
    /// Represents an element drawn on a frame (freehand stroke, shape, or text).
    /// </summary>
    [System.Serializable]
    public class AnnotationElement
    {
        public AnnotationElementType elementType = AnnotationElementType.Freehand;
        public Color color = Color.red;
        public float thickness = 2f;
        
        // For Freehand
        public List<StrokePoint> points = new List<StrokePoint>();
        
        // For Shapes (Center/Bounds)
        public Vector3 center;
        public Vector2 size;
        public float rotation;
        
        // For Text
        public string textContent = "";
        
        public float duration = 0.5f;

        public AnnotationElement Clone()
        {
            var copy = new AnnotationElement
            {
                elementType = this.elementType,
                color = this.color,
                thickness = this.thickness,
                center = this.center,
                size = this.size,
                rotation = this.rotation,
                textContent = this.textContent,
                duration = this.duration,
                points = new List<StrokePoint>()
            };

            if (this.points != null)
            {
                for (int i = 0; i < this.points.Count; i++)
                {
                    if (this.points[i] != null)
                    {
                        copy.points.Add(this.points[i].Clone());
                    }
                }
            }

            return copy;
        }
    }

    /// <summary>
    /// Sketchfab-style 3D Spatial-Temporal Annotation Tag.
    /// Locks a coaching critique and ink drawing to a specific frame AND a specific 3D camera perspective.
    /// </summary>
    [System.Serializable]
    public class SpatialAnnotation
    {
        public int tagID = 1;
        public int keyPoseID = -1;
        public int frameIndex = 0;
        public float timeStamp = 0f;
        public string viewMode = "Single"; // "Single" or "SideBySide"

        [Header("3D Camera Perspective")]
        public Vector3 cameraPosition;
        public Quaternion cameraRotation;
        public float fieldOfView = 60f;
        public Vector3 cameraFocusPoint; // The point of interest in 3D space for the marker
        public bool hasCustomCameraView = false;
        public Vector3 cameraPivotOffset = Vector3.zero;
        public float cameraOrbitDistance = 0f;

        [Header("Body Part Attachment")]
        public bool hasBoneAttachment = false;
        public string attachedBoneName = "";
        public Vector3 boneLocalPosition = Vector3.zero;
        public Vector3 boneLocalNormal = Vector3.zero;
        public string bodyPartName = "";

        [Header("Coaching Content")]
        public string title = "Coaching Note";
        public string commentText = "";
        public string author = "Coach";

        [Header("Visual Annotations")]
        public List<AnnotationElement> elements = new List<AnnotationElement>();

        // Convenience alias for casing compatibility
        public int keyPoseId
        {
            get => keyPoseID;
            set => keyPoseID = value;
        }

        public bool TryGetAttachedBone(out HumanBodyBones bone)
        {
            bone = HumanBodyBones.LastBone;
            if (!hasBoneAttachment || string.IsNullOrEmpty(attachedBoneName)) return false;
            if (System.Enum.TryParse(attachedBoneName, true, out HumanBodyBones parsed) && parsed != HumanBodyBones.LastBone)
            {
                bone = parsed;
                return true;
            }
            return false;
        }

        public SpatialAnnotation Clone()
        {
            var copy = new SpatialAnnotation
            {
                tagID = this.tagID,
                keyPoseID = this.keyPoseID,
                frameIndex = this.frameIndex,
                timeStamp = this.timeStamp,
                viewMode = this.viewMode,
                cameraPosition = this.cameraPosition,
                cameraRotation = this.cameraRotation,
                fieldOfView = this.fieldOfView,
                cameraFocusPoint = this.cameraFocusPoint,
                hasCustomCameraView = this.hasCustomCameraView,
                cameraPivotOffset = this.cameraPivotOffset,
                cameraOrbitDistance = this.cameraOrbitDistance,
                hasBoneAttachment = this.hasBoneAttachment,
                attachedBoneName = this.attachedBoneName,
                boneLocalPosition = this.boneLocalPosition,
                boneLocalNormal = this.boneLocalNormal,
                bodyPartName = this.bodyPartName,
                title = this.title,
                commentText = this.commentText,
                author = this.author,
                elements = new List<AnnotationElement>()
            };

            if (this.elements != null)
            {
                for (int i = 0; i < this.elements.Count; i++)
                {
                    if (this.elements[i] != null)
                    {
                        copy.elements.Add(this.elements[i].Clone());
                    }
                }
            }

            return copy;
        }
    }
}
