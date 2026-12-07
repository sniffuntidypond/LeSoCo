using System;
using System.Collections.Generic;
using UnityEngine;

namespace LeSoCo.UI
{
    [Serializable]
    public class UIPreset
    {
        public string presetName;
        public List<PanelLayoutData> panels = new List<PanelLayoutData>();
    }

    [Serializable]
    public class PanelLayoutData
    {
        public string panelID;
        public Vector2 position;
        public bool isCollapsed;
    }

    [Serializable]
    public class WorkspaceSettings
    {
        public bool dockVertically = true; // True = Right edge, False = Top edge
        public bool showIconOnly = false; // True = tiny square, False = full rotating bar
    }

    [Serializable]
    public class DockablePanelSnapshot
    {
        public string panelKey;
        public string panelID;
        public string objectName;
        public Vector2 anchoredPosition;
        public Vector2 sizeDelta;
        public float expandedWidth;
        public float expandedHeight;
        public float foldedHeight;
        public DockState dockState;
        public bool isFolded;
        public SnapSide snappedSide;
        public string parentPanelKey;
        public int siblingIndex;
    }

    [Serializable]
    public class SubPanelSliderSnapshot
    {
        public string objectName;
        public bool isVisible;
        public bool isFolded;
        public float expandedHeight;
        public float foldedHeight;
        public float anchoredPosY;
    }

    [Serializable]
    public class CoachUISessionSnapshot
    {
        public string sceneName;
        public List<DockablePanelSnapshot> panels = new List<DockablePanelSnapshot>();
        public List<SubPanelSliderSnapshot> subPanels = new List<SubPanelSliderSnapshot>();
        public bool isZenMode;

        public bool hasWorkspaceMenuState;
        public string selectedPresetName;
        public string newPresetDraft;

        public bool hasDashboardState;
        public RecordingDashboardPanel.RecordTargetMode targetMode;
        public bool hadAnyMotionOnDeparture;
        public string titleInputDraft;
        public string athleteInputDraft;
        public bool isSideBySide;
        public bool showingRawData;
        public float playbackSpeedMultiplier = 1f;

        public bool hasAnnotationToolboxDraft;
        public string annotationTitleDraft;
        public string annotationCommentDraft;

        public bool hasCameraState;
        public float cameraYaw;
        public float cameraPitch;
        public float cameraDistance;
        public Vector3 cameraFocusOffset;

        public bool hasStudioNavState;
        public int activeStudioTabIndex;
        public bool isSideSheetOpen = true;
        public bool isJogPopoverOpen;
    }
}
