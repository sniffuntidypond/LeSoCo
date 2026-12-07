using UnityEngine;
using UnityEditor;

namespace LeSoCo.EditorScripts
{
    public class MasterUIBuilder
    {
        [MenuItem("LeSoCo/Rebuild All UI", false, 21)]
        public static void RebuildAll()
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            // Ensure CanvasScaler is set for 4K Ultra-HD dynamic screen adaptation
            LeSoCo.UI.ModernUITheme.ConfigureCanvasFor4K(canvas, 0.82f);

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                GameObject esGO = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            }

            // 1. Destroy existing auto-built panels in the scene (including hidden ones)
            DestroyIfExists(canvas.transform, "Timeline_Collapsible");
            DestroyIfExists(canvas.transform, "JogWheel_Panel");
            DestroyIfExists(canvas.transform, "Workspace_Menu_AutoBuilt");
            DestroyIfExists(canvas.transform, "Analytics_Dashboard_AutoBuilt");
            DestroyIfExists(canvas.transform, "Annotation_Toolbox_AutoBuilt");
            DestroyIfExists(canvas.transform, "RecordingDashboard_AutoBuilt");
            DestroyIfExists(canvas.transform, "Recording_Dashboard_AutoBuilt");
            DestroyIfExists(canvas.transform, "Top_Right_Dock");
            DestroyIfExists(canvas.transform, "Left_Docking_Zone");
            DestroyIfExists(canvas.transform, "Right_Docking_Zone");
            DestroyIfExists(canvas.transform, "Global_Toolbar");
            DestroyIfExists(canvas.transform, "WorkspaceManager");
            DestroyIfExists(canvas.transform, "DockingManager");
            DestroyIfExists(canvas.transform, "Onboarding_Tutorial_Overlay");
            GameObject existingZen = GameObject.Find("ZenMode_Overlay");
            if (existingZen != null) Object.DestroyImmediate(existingZen);

            // Create Managers: Parent them BEFORE adding components so Awake() can find the Canvas!
            GameObject wmGO = new GameObject("WorkspaceManager");
            wmGO.transform.SetParent(canvas.transform, false);
            wmGO.AddComponent<LeSoCo.UI.WorkspaceManager>();
            
            GameObject dmGO = new GameObject("DockingManager");
            dmGO.transform.SetParent(canvas.transform, false);
            dmGO.AddComponent<LeSoCo.UI.DockingManager>();

            // 2. Call the individual builder scripts
            WorkspaceMenuBuilder.BuildWorkspaceMenu();
            AnalyticsDashboardBuilder.BuildDashboard();
            AnnotationToolboxBuilder.BuildToolbox();
            RecordingDashboardBuilder.BuildDashboard();
            ReplayUIBuilder.BuildReplayUI();
            TutorialOverlayBuilder.BuildTutorialOverlay();
            var wm = wmGO.GetComponent<LeSoCo.UI.WorkspaceManager>();
            if (wm != null)
            {
                wm.EnsureParkingLotExists();
                wm.EnsureZenModeOverlay();
            }

            // 3. Spawn all standard panels to the left zone grid
            LeSoCo.UI.DockingManager dm = dmGO.GetComponent<LeSoCo.UI.DockingManager>();
            
            LeSoCo.UI.DockablePanel p1 = GameObject.Find("Workspace_Menu_AutoBuilt")?.GetComponent<LeSoCo.UI.DockablePanel>();
            LeSoCo.UI.DockablePanel p2 = GameObject.Find("Analytics_Dashboard_AutoBuilt")?.GetComponent<LeSoCo.UI.DockablePanel>();
            LeSoCo.UI.DockablePanel p3 = GameObject.Find("Annotation_Toolbox_AutoBuilt")?.GetComponent<LeSoCo.UI.DockablePanel>();
            LeSoCo.UI.DockablePanel p4 = GameObject.Find("RecordingDashboard_AutoBuilt")?.GetComponent<LeSoCo.UI.DockablePanel>();
            
            System.Collections.Generic.List<LeSoCo.UI.DockablePanel> panels = new System.Collections.Generic.List<LeSoCo.UI.DockablePanel>();
            if (p1 != null) panels.Add(p1);
            if (p2 != null) panels.Add(p2);
            if (p3 != null) panels.Add(p3);
            if (p4 != null) panels.Add(p4);
            
            dm.InitialSpawnGrid(panels);
            dm.EnsureAllPanelsRegistered();

            Debug.Log("[LeSoCo] All UI Panels have been successfully rebuilt from scratch!");
        }

        [MenuItem("LeSoCo/Apply Modern Theme to Active Scene", false, 22)]
        public static void ApplyModernThemeToActiveScene()
        {
            var dockables = Object.FindObjectsByType<LeSoCo.UI.DockablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var d in dockables)
            {
                if (d != null)
                {
                    d.ApplyModernPanelStyling();
                    EditorUtility.SetDirty(d.gameObject);
                }
            }

            var recPanels = Object.FindObjectsByType<LeSoCo.UI.RecordingDashboardPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var r in recPanels)
            {
                if (r != null)
                {
                    r.ApplyModernDashboardStyling();
                    EditorUtility.SetDirty(r.gameObject);
                }
            }

            var replayPanels = Object.FindObjectsByType<LeSoCo.UI.ReplayControllerPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var rp in replayPanels)
            {
                if (rp != null)
                {
                    rp.ApplyModernTimelineStyling();
                    EditorUtility.SetDirty(rp.gameObject);
                }
            }

            var analyticsPanels = Object.FindObjectsByType<LeSoCo.UI.AnalyticsDashboardPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var a in analyticsPanels)
            {
                if (a != null)
                {
                    a.EnsureCleanLayout();
                    EditorUtility.SetDirty(a.gameObject);
                }
            }

            var annoPanels = Object.FindObjectsByType<LeSoCo.UI.AnnotationToolboxPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var ap in annoPanels)
            {
                if (ap != null)
                {
                    ap.ApplyModernToolboxStyling();
                    EditorUtility.SetDirty(ap.gameObject);
                }
            }

            var wsPanels = Object.FindObjectsByType<LeSoCo.UI.WorkspaceMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var ws in wsPanels)
            {
                if (ws != null)
                {
                    ws.ApplyModernWorkspaceStyling();
                    EditorUtility.SetDirty(ws.gameObject);
                }
            }

            // Ensure Canvas and Scaler in active scene are configured for 4K Ultra-HD (3840x2160) & Vector SDF Fidelity
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                if (c == null) continue;
                LeSoCo.UI.ModernUITheme.ConfigureCanvasFor4K(c, 0.82f);
                EditorUtility.SetDirty(c.gameObject);
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            Debug.Log("[LeSoCo] 4K Ultra-HD Vector UI Theme successfully applied to all active scene UI panels!");
        }

        [MenuItem("LeSoCo/Apply Modern Theme to All Scenes", false, 23)]
        public static void ApplyModernThemeToAllScenes()
        {
            string[] scenePaths = new string[]
            {
                "Assets/Scenes/Tutorial_Level.unity",
                "Assets/Scenes/LeSoCo_v1.3.10.unity",
                "Assets/Scenes/CoachTraineeSplitScreen.unity",
                "Assets/Scenes/VideoEditor.unity"
            };

            foreach (string scenePath in scenePaths)
            {
                if (System.IO.File.Exists(scenePath))
                {
                    var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                    ApplyModernThemeToActiveScene();
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[LeSoCo] Applied 4K Modern UI Theme to scene: {scenePath}");
                }
            }
        }

        private static void DestroyIfExists(Transform parent, string objectName)
        {
            Transform[] children = parent.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
            {
                if (child != null && child.gameObject != null && child.name == objectName)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }
    }
}

