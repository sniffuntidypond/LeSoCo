using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using LeSoCo.UI;
using LeSoCo.VideoEditor;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Editor builder tool to generate and configure the LeSoCo Motion Video Editor scene.
    /// Exclusively supports the `.lsc` format.
    /// Features an authentic, minimalist UI closely modeled after DaVinci Resolve Studio 20.
    /// </summary>
    public static class VideoEditorSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/VideoEditor.unity";

        [MenuItem("LeSoCo/Video Editor/Create or Rebuild Video Editor Scene", false, 50)]
        public static void BuildVideoEditorScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera & Lighting Setup
            GameObject camGO = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            Camera cam = camGO.GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ModernUITheme.ResolveDarkest;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            camGO.transform.position = new Vector3(0, 0, -10);

            var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamType != null)
            {
                camGO.AddComponent(urpCamType);
            }

            GameObject lightGO = new GameObject("Directional Light", typeof(Light));
            Light dirLight = lightGO.GetComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = Color.white;
            dirLight.intensity = 1.15f;
            dirLight.shadows = LightShadows.Soft;
            lightGO.transform.rotation = Quaternion.Euler(50, -30, 0);

            // 1b. 3D Stadium Turf Ground Plane
            GameObject planeGO = GameObject.CreatePrimitive(PrimitiveType.Plane);
            planeGO.name = "Stadium_Pitch_Ground";
            planeGO.transform.position = Vector3.zero;
            planeGO.transform.localScale = new Vector3(25f, 1f, 25f);
            var mr = planeGO.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.receiveShadows = true;
                Shader standardLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (standardLit != null)
                {
                    Material mat = new Material(standardLit);
                    mat.color = new Color(0.50f, 0.54f, 0.58f, 1.0f);
                    mat.SetFloat("_Smoothness", 0.15f);
                    mr.material = mat;
                }
            }

            // 1c. Pelé 3D Athlete Avatar (Soccer_Player)
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Soccer_Player.prefab");
            if (playerPrefab == null)
            {
                playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RehabSnapshots/SG_SoCo/Prefabs/Soccer_Player.prefab");
            }

            GameObject playerInstance = null;
            if (playerPrefab != null)
            {
                playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerInstance.name = "Soccer_Player_Pele";
                playerInstance.transform.position = Vector3.zero;
                playerInstance.transform.rotation = Quaternion.Euler(0, 180f, 0);
                playerInstance.SetActive(false); // Initially hidden until motion is loaded
            }

            // 1d. Cinema 3D Viewport Camera (Renders Pelé directly into the Cinema Monitor)
            GameObject cinemaCamGO = new GameObject("Cinema_3DCamera", typeof(Camera));
            Camera cinemaCam = cinemaCamGO.GetComponent<Camera>();
            cinemaCam.clearFlags = CameraClearFlags.Skybox;
            cinemaCam.nearClipPlane = 0.1f;
            cinemaCam.farClipPlane = 500f;
            cinemaCam.fieldOfView = 50f;
            cinemaCamGO.transform.position = new Vector3(0f, 1.45f, -2.4f);
            cinemaCamGO.transform.rotation = Quaternion.Euler(11f, 0f, 0f);
            if (urpCamType != null)
            {
                cinemaCamGO.AddComponent(urpCamType);
            }

            // 2. EventSystem
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

            // 3. UI Canvas
            GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // 4. Video Controller GameObject
            GameObject controllerGO = new GameObject("VideoEditor_Manager", typeof(VideoEditorController), typeof(VideoEditorTutorialController));
            VideoEditorController controller = controllerGO.GetComponent<VideoEditorController>();
            controller.cinemaCamera = cinemaCam;
            controller.tutorialController = controllerGO.GetComponent<VideoEditorTutorialController>();
            if (playerInstance != null)
            {
                controller.avatarAnimator = playerInstance.GetComponent<Animator>() ?? playerInstance.GetComponentInChildren<Animator>();
                controller.avatarInstance = playerInstance;
            }

            // 5. Dark Obsidian Backdrop
            GameObject bgGO = new GameObject("Background_Matte", typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(canvasGO.transform, false);
            RectTransform bgRect = bgGO.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bgGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;

            // 6. DaVinci Resolve Top Navbar
            BuildTopNavbar(canvasGO.transform, controller);

            // 7. Upper Workspace Deck: Media Pool | Cinema Monitor | Inspector
            BuildUpperWorkspaceDeck(canvasGO.transform, controller);

            // 8. Lower Workspace Deck: Multi-Track Timeline & Fairlight Mixer
            BuildLowerTimelineDeck(canvasGO.transform, controller);

            // 9. Return / Transition Loading Screen
            BuildLoadingScreen(canvasGO.transform, controller);

            // 11. Auto-bind all controller references
            controller.AutoBindReferencesIfMissing();

            // Save Scene
            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (saved)
            {
                AddSceneToBuildSettings(ScenePath);
                Debug.Log($"[VideoEditorSceneBuilder] Successfully generated DaVinci Resolve-styled Video Editor scene at: {ScenePath}");
                if (!Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("DaVinci Resolve Minimalist Scene Created", 
                        $"The Video Editor scene has been successfully created with DaVinci Resolve Minimalist UI styling at:\n{ScenePath}\n\nExclusively supports .lsc motion clips!", "Awesome");
                }
            }
            else
            {
                Debug.LogError($"[VideoEditorSceneBuilder] Failed to save scene to: {ScenePath}");
            }
        }

        [MenuItem("LeSoCo/Video Editor/Open Video Editor Scene", false, 51)]
        public static void OpenVideoEditorScene()
        {
            if (File.Exists(ScenePath))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(ScenePath);
                }
            }
            else
            {
                if (EditorUtility.DisplayDialog("Scene Not Found", "The Video Editor scene has not been generated yet. Would you like to build it now?", "Build Scene", "Cancel"))
                {
                    BuildVideoEditorScene();
                }
            }
        }

        #region DaVinci Top Navbar

        private static void BuildTopNavbar(Transform canvasT, VideoEditorController controller)
        {
            GameObject navGO = new GameObject("Top_Navbar", typeof(RectTransform), typeof(Image));
            navGO.transform.SetParent(canvasT, false);
            RectTransform rect = navGO.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 44);

            navGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(navGO, ModernUITheme.ResolveBorder);

            // Coach Return Button
            GameObject backBtnGO = CreateButton("Btn_BackToMain", "◀ COACH", navGO.transform, new Vector2(95, 30), ModernUITheme.ResolveCardBg);
            RectTransform backRect = backBtnGO.GetComponent<RectTransform>();
            backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0, 0.5f);
            backRect.anchoredPosition = new Vector2(12, 0);
            controller.backToMainSceneButton = backBtnGO.GetComponent<Button>();

            // Center Clip Title Display (Replaced "LESOCO RESOLVE" with Active Clip Title)
            GameObject centerGO = new GameObject("Center_ProjectDisplay", typeof(RectTransform), typeof(Image));
            centerGO.transform.SetParent(navGO.transform, false);
            RectTransform cRect = centerGO.GetComponent<RectTransform>();
            cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0.5f, 0.5f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = new Vector2(460, 28);
            centerGO.GetComponent<Image>().color = Color.clear;

            GameObject fileNameTextGO = CreateText("Text_FileName", "No .lsc clip loaded", centerGO.transform, 12, ModernUITheme.TextPrimary);
            RectTransform fnRect = fileNameTextGO.GetComponent<RectTransform>();
            fnRect.anchorMin = Vector2.zero; fnRect.anchorMax = Vector2.one;
            fnRect.offsetMin = new Vector2(10, 0); fnRect.offsetMax = new Vector2(-10, 0);
            var titleTMP = fileNameTextGO.GetComponent<TextMeshProUGUI>();
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.overflowMode = TextOverflowModes.Ellipsis;
            controller.clipTitleBadgeText = titleTMP;

            // Right Action Controls
            GameObject rightGO = new GameObject("Right_Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightGO.transform.SetParent(navGO.transform, false);
            RectTransform rRect = rightGO.GetComponent<RectTransform>();
            rRect.anchorMin = rRect.anchorMax = rRect.pivot = new Vector2(1, 0.5f);
            rRect.anchoredPosition = new Vector2(-12, 0);
            rRect.sizeDelta = new Vector2(85, 36);
            var rhlg = rightGO.GetComponent<HorizontalLayoutGroup>();
            rhlg.childControlWidth = false; rhlg.childControlHeight = true;
            rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.spacing = 10;

            // Guide Button
            GameObject guideBtnGO = CreateButton("Btn_Guide", "? GUIDE", rightGO.transform, new Vector2(75, 30), ModernUITheme.ResolveCardBg);
            ModernUITheme.ApplyButtonOutline(guideBtnGO, new Color(0.18f, 0.48f, 0.95f, 0.6f));
            controller.guideButton = guideBtnGO.GetComponent<Button>();
        }

        #endregion

        #region DaVinci Upper Workspace (Media Pool + Cinema Viewport + Inspector)

        private static void BuildUpperWorkspaceDeck(Transform canvasT, VideoEditorController controller)
        {
            GameObject upperDeckGO = new GameObject("Upper_WorkspaceDeck", typeof(RectTransform));
            upperDeckGO.transform.SetParent(canvasT, false);
            RectTransform udRect = upperDeckGO.GetComponent<RectTransform>();
            udRect.anchorMin = new Vector2(0.005f, 0.132f);
            udRect.anchorMax = new Vector2(0.995f, 0.952f);
            udRect.offsetMin = udRect.offsetMax = Vector2.zero;

            BuildMediaPoolColumn(upperDeckGO.transform, controller);
            BuildCinemaMonitorColumn(upperDeckGO.transform, controller);
            BuildInspectorColumn(upperDeckGO.transform, controller);
        }

        private static void BuildMediaPoolColumn(Transform parent, VideoEditorController controller)
        {
            GameObject poolGO = new GameObject("Column_MediaPool", typeof(RectTransform), typeof(Image));
            poolGO.transform.SetParent(parent, false);
            RectTransform pRect = poolGO.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0, 0); pRect.anchorMax = new Vector2(0.220f, 1);
            pRect.offsetMin = pRect.offsetMax = Vector2.zero;
            poolGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(poolGO, ModernUITheme.ResolveBorder);

            // Header Strip
            GameObject headerGO = new GameObject("Header_MediaPool", typeof(RectTransform), typeof(Image));
            headerGO.transform.SetParent(poolGO.transform, false);
            RectTransform hRect = headerGO.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0, 1); hRect.anchorMax = new Vector2(1, 1);
            hRect.pivot = new Vector2(0.5f, 1); hRect.anchoredPosition = Vector2.zero;
            hRect.sizeDelta = new Vector2(0, 32);
            headerGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(headerGO, ModernUITheme.ResolveBorder);

            GameObject titleText = CreateText("Title", "📁 MEDIA POOL", headerGO.transform, 12, ModernUITheme.TextPrimary);
            titleText.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 0);
            titleText.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            GameObject subText = CreateText("Sub", "Master / .lsc Clips", headerGO.transform, 11, ModernUITheme.TextMuted);
            subText.GetComponent<RectTransform>().anchorMin = new Vector2(1, 0.5f);
            subText.GetComponent<RectTransform>().anchorMax = new Vector2(1, 0.5f);
            subText.GetComponent<RectTransform>().pivot = new Vector2(1, 0.5f);
            subText.GetComponent<RectTransform>().anchoredPosition = new Vector2(-10, 0);

            // Content Stack
            GameObject contentGO = new GameObject("Pool_Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(poolGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(10, 90); cRect.offsetMax = new Vector2(-10, -42);
            var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 10;

            // Active Clip Card
            GameObject activeCard = new GameObject("Card_ActiveClip", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Button));
            activeCard.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(activeCard).preferredHeight = 84;
            activeCard.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(activeCard, ModernUITheme.ResolveBlueTrack);
            var cardBtn = activeCard.GetComponent<Button>();
            cardBtn.targetGraphic = activeCard.GetComponent<Image>();

            GameObject iconThumb = new GameObject("Icon_Thumb", typeof(RectTransform), typeof(Image));
            iconThumb.transform.SetParent(activeCard.transform, false);
            RectTransform itRect = iconThumb.GetComponent<RectTransform>();
            itRect.anchorMin = new Vector2(0, 0.5f); itRect.anchorMax = new Vector2(0, 0.5f);
            itRect.pivot = new Vector2(0, 0.5f); itRect.anchoredPosition = new Vector2(10, 0);
            itRect.sizeDelta = new Vector2(48, 48);
            iconThumb.GetComponent<Image>().color = ModernUITheme.ResolveBlueTrack;
            CreateText("Icon_Label", "🎬", iconThumb.transform, 22, Color.white).GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;

            GameObject poolTitle = CreateText("Text_PoolClipTitle", "No clip loaded", activeCard.transform, 13, ModernUITheme.TextPrimary);
            poolTitle.GetComponent<RectTransform>().anchoredPosition = new Vector2(68, 14);
            poolTitle.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            controller.mediaPoolClipTitleText = poolTitle.GetComponent<TextMeshProUGUI>();

            GameObject poolInfo = CreateText("Text_PoolClipInfo", "0 frames • 0.00s • 60 FPS", activeCard.transform, 11, ModernUITheme.TextSecondary);
            poolInfo.GetComponent<RectTransform>().anchoredPosition = new Vector2(68, -8);
            controller.mediaPoolClipInfoText = poolInfo.GetComponent<TextMeshProUGUI>();

            GameObject formatBadge = CreateText("Tag_Format", "NATIVE .LSC", activeCard.transform, 10, ModernUITheme.TextAccentCyan);
            formatBadge.GetComponent<RectTransform>().anchoredPosition = new Vector2(68, -26);

            // Import Motion from Previous Screen / Coach Session
            GameObject importSessionBtn = CreateButton("Btn_ImportSessionMotion", "◀ IMPORT COACH MOTION", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveBlueTrack);
            GetOrAddLayoutElement(importSessionBtn).preferredHeight = 36;
            ModernUITheme.ApplyButtonOutline(importSessionBtn, ModernUITheme.TextAccentCyan);
            controller.importSessionMotionButton = importSessionBtn.GetComponent<Button>();

            // Start New Session (Reset Motion) Button
            GameObject resetSessionBtn = CreateButton("Btn_ResetSession_Pool", "↺ START NEW SESSION", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveCardBg);
            GetOrAddLayoutElement(resetSessionBtn).preferredHeight = 36;
            controller.newSessionButton = resetSessionBtn.GetComponent<Button>();

            // Browse / Open .LSC Motion File Button
            GameObject importBtn = CreateButton("Btn_OpenClip_Pool", "＋ BROWSE .LSC FILE...", contentGO.transform, new Vector2(0, 36), ModernUITheme.ResolveCardBg);
            GetOrAddLayoutElement(importBtn).preferredHeight = 36;
            controller.openLscFileButton = importBtn.GetComponent<Button>();

            // Pinned Bottom Specs Card
            GameObject specsCard = new GameObject("Card_BinSpecs", typeof(RectTransform), typeof(Image));
            specsCard.transform.SetParent(poolGO.transform, false);
            RectTransform scRect = specsCard.GetComponent<RectTransform>();
            scRect.anchorMin = new Vector2(0, 0); scRect.anchorMax = new Vector2(1, 0);
            scRect.pivot = new Vector2(0.5f, 0); scRect.anchoredPosition = new Vector2(0, 10);
            scRect.sizeDelta = new Vector2(-20, 72);
            specsCard.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(specsCard, ModernUITheme.ResolveBorder);

            GameObject s1 = CreateText("S1", "Format: LeSoCo Kinematics (.lsc)", specsCard.transform, 11, ModernUITheme.TextSecondary);
            s1.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 18);
            GameObject s2 = CreateText("S2", "Sensor Rig: 12 IMUs • 60 FPS", specsCard.transform, 11, ModernUITheme.TextSecondary);
            s2.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, -2);
            GameObject s3 = CreateText("S3", "Rig: Unity Humanoid Compatible", specsCard.transform, 11, ModernUITheme.TextMuted);
            s3.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, -22);
        }

        private static void BuildCinemaMonitorColumn(Transform parent, VideoEditorController controller)
        {
            GameObject monitorColGO = new GameObject("Column_CinemaMonitor", typeof(RectTransform), typeof(Image));
            monitorColGO.transform.SetParent(parent, false);
            RectTransform mcRect = monitorColGO.GetComponent<RectTransform>();
            mcRect.anchorMin = new Vector2(0.226f, 0); mcRect.anchorMax = new Vector2(0.774f, 1);
            mcRect.offsetMin = mcRect.offsetMax = Vector2.zero;
            monitorColGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(monitorColGO, ModernUITheme.ResolveBorder);

            // Cinema Viewport (Upper part)
            GameObject monitorGO = new GameObject("VideoMonitor", typeof(RectTransform), typeof(Image));
            monitorGO.transform.SetParent(monitorColGO.transform, false);
            RectTransform mRect = monitorGO.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0, 0); mRect.anchorMax = new Vector2(1, 1);
            mRect.offsetMin = new Vector2(0, 56); mRect.offsetMax = Vector2.zero;
            monitorGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(monitorGO, ModernUITheme.ResolveBorder);

            GameObject vpGO = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            vpGO.transform.SetParent(monitorGO.transform, false);
            RectTransform vpRect = vpGO.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero; vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(8, 8); vpRect.offsetMax = new Vector2(-8, -8);
            vpGO.GetComponent<Image>().color = Color.black;
            vpGO.GetComponent<Mask>().showMaskGraphic = false;

            GameObject rawGO = new GameObject("Video_RawImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            rawGO.transform.SetParent(vpGO.transform, false);
            RectTransform rRect = rawGO.GetComponent<RectTransform>();
            rRect.anchorMin = rRect.anchorMax = rRect.pivot = new Vector2(0.5f, 0.5f);
            rRect.sizeDelta = new Vector2(1280, 720);

            RawImage rawImg = rawGO.GetComponent<RawImage>();
            rawImg.color = new Color(0.10f, 0.11f, 0.14f, 1f);
            AspectRatioFitter arf = rawGO.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 16f / 9f;
            controller.monitorDisplay = rawImg;
            controller.aspectFitter = arf;

            // Watermark timecode overlay
            GameObject overlayGO = CreateText("Text_MonitorOverlay", "● 0.00s", vpGO.transform, 13, new Color(1f, 1f, 1f, 0.7f));
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = ovRect.anchorMax = ovRect.pivot = Vector2.one;
            ovRect.anchoredPosition = new Vector2(-14, -12);
            var ovTMP = overlayGO.GetComponent<TextMeshProUGUI>();
            ovTMP.fontStyle = FontStyles.Bold;
            controller.monitorOverlayText = ovTMP;

            // Viewport Camera Controls Bar (Top Left)
            GameObject vpBarGO = new GameObject("Bar_ViewportControls", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            vpBarGO.transform.SetParent(vpGO.transform, false);
            RectTransform vbRect = vpBarGO.GetComponent<RectTransform>();
            vbRect.anchorMin = new Vector2(0, 1); vbRect.anchorMax = new Vector2(0, 1);
            vbRect.pivot = new Vector2(0, 1);
            vbRect.anchoredPosition = new Vector2(10, -10);
            vbRect.sizeDelta = new Vector2(120, 26);
            var vbhlg = vpBarGO.GetComponent<HorizontalLayoutGroup>();
            vbhlg.childControlWidth = false; vbhlg.childControlHeight = true;
            vbhlg.spacing = 6;

            GameObject btnReset = CreateButton("Btn_ResetCamera", "⟳ RESET VIEW", vpBarGO.transform, new Vector2(105, 24), ModernUITheme.ResolveCardBg);
            controller.resetCameraButton = btnReset.GetComponent<Button>();

            // Placeholder Prompt
            GameObject promptGO = new GameObject("Placeholder_Prompt", typeof(RectTransform));
            promptGO.transform.SetParent(vpGO.transform, false);
            RectTransform prRect = promptGO.GetComponent<RectTransform>();
            prRect.anchorMin = new Vector2(0.15f, 0.25f); prRect.anchorMax = new Vector2(0.85f, 0.75f);
            prRect.offsetMin = prRect.offsetMax = Vector2.zero;

            GameObject pTextGO = CreateText("Prompt_Text", "📂 No .LSC Motion Clip Loaded\n\nClick 'OPEN .LSC' or '＋ IMPORT .LSC MOTION FILE' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)", promptGO.transform, 16, ModernUITheme.TextSecondary);
            RectTransform ptRect = pTextGO.GetComponent<RectTransform>();
            ptRect.anchorMin = Vector2.zero; ptRect.anchorMax = Vector2.one;
            ptRect.offsetMin = ptRect.offsetMax = Vector2.zero;
            pTextGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            controller.placeholderPrompt = promptGO;

            // DaVinci Resolve Cinema Transport Strip (Bottom part, height 52px)
            GameObject transportGO = new GameObject("Transport_Bar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            transportGO.transform.SetParent(monitorColGO.transform, false);
            RectTransform tRect = transportGO.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0, 0); tRect.anchorMax = new Vector2(1, 0);
            tRect.pivot = new Vector2(0.5f, 0);
            tRect.sizeDelta = new Vector2(0, 52);
            tRect.anchoredPosition = Vector2.zero;
            transportGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(transportGO, ModernUITheme.ResolveBorder);

            var thlg = transportGO.GetComponent<HorizontalLayoutGroup>();
            thlg.childControlWidth = false; thlg.childControlHeight = true;
            thlg.childAlignment = TextAnchor.MiddleCenter;
            thlg.spacing = 8;

            controller.jumpInButton = CreateButton("Btn_JumpIn", "|◀", transportGO.transform, new Vector2(42, 34), ModernUITheme.ResolveCardBg).GetComponent<Button>();
            controller.stepBackButton = CreateButton("Btn_StepBack", "◀ 1f", transportGO.transform, new Vector2(50, 34), ModernUITheme.ResolveCardBg).GetComponent<Button>();

            GameObject playBtn = CreateButton("Btn_PlayPause", "▶ PLAY", transportGO.transform, new Vector2(95, 34), ModernUITheme.BtnPlay);
            playBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            controller.playPauseButton = playBtn.GetComponent<Button>();
            controller.playPauseButtonText = playBtn.GetComponentInChildren<TextMeshProUGUI>();

            controller.stepForwardButton = CreateButton("Btn_StepForward", "1f ▶", transportGO.transform, new Vector2(50, 34), ModernUITheme.ResolveCardBg).GetComponent<Button>();
            controller.jumpOutButton = CreateButton("Btn_JumpOut", "▶|", transportGO.transform, new Vector2(42, 34), ModernUITheme.ResolveCardBg).GetComponent<Button>();

            // Loop Toggle
            GameObject toggleGO = new GameObject("Toggle_LoopTrim", typeof(RectTransform), typeof(UnityEngine.UI.Toggle), typeof(HorizontalLayoutGroup));
            toggleGO.transform.SetParent(transportGO.transform, false);
            toggleGO.GetComponent<RectTransform>().sizeDelta = new Vector2(90, 34);
            var toghlg = toggleGO.GetComponent<HorizontalLayoutGroup>();
            toghlg.childControlWidth = false; toghlg.childControlHeight = false;
            toghlg.spacing = 6; toghlg.childAlignment = TextAnchor.MiddleCenter;

            GameObject checkGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
            checkGO.transform.SetParent(toggleGO.transform, false);
            checkGO.GetComponent<RectTransform>().sizeDelta = new Vector2(18, 18);
            checkGO.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(checkGO, ModernUITheme.ResolveBorder);

            GameObject checkmarkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkmarkGO.transform.SetParent(checkGO.transform, false);
            checkmarkGO.GetComponent<RectTransform>().sizeDelta = new Vector2(12, 12);
            checkmarkGO.GetComponent<Image>().color = ModernUITheme.TextAccentMint;

            GameObject loopLabel = CreateText("Label", "🔁 Loop", toggleGO.transform, 11, ModernUITheme.TextSecondary);
            loopLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(55, 20);

            var toggle = toggleGO.GetComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = checkGO.GetComponent<Image>();
            toggle.graphic = checkmarkGO.GetComponent<Image>();
            toggle.isOn = true;
            controller.loopTrimToggle = toggle;

            CreateSeparator(transportGO.transform);

            // Speed Chips
            controller.speedQuarterBtn = CreateButton("Btn_025x", "0.25x", transportGO.transform, new Vector2(44, 30), ModernUITheme.ResolveCardBg).GetComponent<Button>();
            controller.speedHalfBtn = CreateButton("Btn_05x", "0.5x", transportGO.transform, new Vector2(40, 30), ModernUITheme.ResolveCardBg).GetComponent<Button>();
            controller.speedNormalBtn = CreateButton("Btn_1x", "1.0x", transportGO.transform, new Vector2(40, 30), ModernUITheme.BtnPlay).GetComponent<Button>();
            controller.speedDoubleBtn = CreateButton("Btn_2x", "2.0x", transportGO.transform, new Vector2(40, 30), ModernUITheme.ResolveCardBg).GetComponent<Button>();
        }

        private static void BuildInspectorColumn(Transform parent, VideoEditorController controller)
        {
            GameObject inspColGO = new GameObject("Column_Inspector", typeof(RectTransform), typeof(Image));
            inspColGO.transform.SetParent(parent, false);
            RectTransform icRect = inspColGO.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0.780f, 0); icRect.anchorMax = new Vector2(1f, 1);
            icRect.offsetMin = icRect.offsetMax = Vector2.zero;
            inspColGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(inspColGO, ModernUITheme.ResolveBorder);

            // Header Strip
            GameObject headerGO = new GameObject("Header_Inspector", typeof(RectTransform), typeof(Image));
            headerGO.transform.SetParent(inspColGO.transform, false);
            RectTransform hRect = headerGO.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0, 1); hRect.anchorMax = new Vector2(1, 1);
            hRect.pivot = new Vector2(0.5f, 1); hRect.anchoredPosition = Vector2.zero;
            hRect.sizeDelta = new Vector2(0, 32);
            headerGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(headerGO, ModernUITheme.ResolveBorder);

            GameObject titleText = CreateText("Title", "⚙ INSPECTOR", headerGO.transform, 12, ModernUITheme.TextPrimary);
            titleText.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 0);
            titleText.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            // Content Vertical Stack
            GameObject contentGO = new GameObject("Inspector_Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(inspColGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(10, 10); cRect.offsetMax = new Vector2(-10, -42);
            var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 10;

            // Card 1: Clip Parameters
            GameObject cardClip = new GameObject("Card_ClipMeta", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardClip.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardClip).preferredHeight = 175;
            cardClip.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardClip, ModernUITheme.ResolveBorder);
            var cvlg = cardClip.GetComponent<VerticalLayoutGroup>();
            cvlg.childControlWidth = true; cvlg.childControlHeight = false;
            cvlg.padding = new RectOffset(10, 10, 3, 8);
            cvlg.spacing = 5;

            CreateText("L1", "CLIP TITLE", cardClip.transform, 11, ModernUITheme.TextSecondary);
            controller.clipTitleInput = CreateInputField("Input_ClipTitle", "Clip Title...", cardClip.transform, 0).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(controller.clipTitleInput.gameObject).preferredHeight = 32;

            CreateText("L2", "ATHLETE NAME", cardClip.transform, 11, ModernUITheme.TextSecondary);
            controller.athleteNameInput = CreateInputField("Input_Athlete", "Athlete Name...", cardClip.transform, 0).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(controller.athleteNameInput.gameObject).preferredHeight = 32;

            CreateText("L3", "COACHING NOTES", cardClip.transform, 11, ModernUITheme.TextSecondary);
            controller.coachNotesInput = CreateInputField("Input_Notes", "Observations...", cardClip.transform, 0).GetComponent<TMP_InputField>();
            GetOrAddLayoutElement(controller.coachNotesInput.gameObject).preferredHeight = 32;

            // Card 2: Trimming Coordinates
            GameObject cardTrim = new GameObject("Card_TrimStats", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardTrim.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardTrim).preferredHeight = 110;
            cardTrim.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardTrim, ModernUITheme.ResolveBorder);
            var tvlg = cardTrim.GetComponent<VerticalLayoutGroup>();
            tvlg.childControlWidth = true; tvlg.childControlHeight = false;
            tvlg.padding = new RectOffset(10, 10, 8, 8);
            tvlg.spacing = 4;

            CreateText("TL", "TRIM BOUNDARIES", cardTrim.transform, 11, ModernUITheme.TextAccentCyan).GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            controller.inspectorTrimInText = CreateText("Text_InspectorTrimIn", "In: 0f (00:00.00)", cardTrim.transform, 11, ModernUITheme.TextSecondary).GetComponent<TextMeshProUGUI>();
            controller.inspectorTrimOutText = CreateText("Text_InspectorTrimOut", "Out: 0f (00:00.00)", cardTrim.transform, 11, ModernUITheme.TextSecondary).GetComponent<TextMeshProUGUI>();
            controller.inspectorDurationText = CreateText("Text_InspectorDuration", "Duration: 0f (0.00s)", cardTrim.transform, 11, ModernUITheme.TextAccentGold).GetComponent<TextMeshProUGUI>();

            controller.resetTrimButton = CreateButton("Btn_ResetTrim_Inspector", "RESET TRIM BOUNDARIES", cardTrim.transform, new Vector2(0, 26), ModernUITheme.ResolveHeaderBg).GetComponent<Button>();
            GetOrAddLayoutElement(controller.resetTrimButton.gameObject).preferredHeight = 26;

            // Card 3: Kinematic Specs
            GameObject cardSpecs = new GameObject("Card_KinematicSpecs", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            cardSpecs.transform.SetParent(contentGO.transform, false);
            GetOrAddLayoutElement(cardSpecs).preferredHeight = 65;
            cardSpecs.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(cardSpecs, ModernUITheme.ResolveBorder);
            var svlg = cardSpecs.GetComponent<VerticalLayoutGroup>();
            svlg.childControlWidth = true; svlg.childControlHeight = false;
            svlg.padding = new RectOffset(10, 10, 8, 8);
            svlg.spacing = 4;

            controller.inspectorFpsText = CreateText("Text_InspectorFps", "FPS: 60.0 Native", cardSpecs.transform, 11, ModernUITheme.TextSecondary).GetComponent<TextMeshProUGUI>();
            controller.inspectorSensorsText = CreateText("Text_InspectorSensors", "Sensors: 12 IMU Trackers", cardSpecs.transform, 11, ModernUITheme.TextSecondary).GetComponent<TextMeshProUGUI>();

            // 1. Prominent Save Button (Quick Save to Library)
            GameObject saveBtn = CreateButton("Btn_SaveTrim_Inspector", "SAVE TRIMMED .LSC", contentGO.transform, new Vector2(0, 40), ModernUITheme.ResolveBlueTrack);
            GetOrAddLayoutElement(saveBtn).preferredHeight = 40;
            saveBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(saveBtn, ModernUITheme.TextAccentCyan);
            controller.saveTrimmedLscButton = saveBtn.GetComponent<Button>();

            // 2. Save Trimmed .LSC To Computer Button (Native File Dialog)
            GameObject saveComputerBtn = CreateButton("Btn_SaveTrimToComputer_Inspector", "SAVE TRIMMED .LSC TO COMPUTER", contentGO.transform, new Vector2(0, 40), new Color(0.12f, 0.45f, 0.60f, 1f));
            GetOrAddLayoutElement(saveComputerBtn).preferredHeight = 40;
            saveComputerBtn.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(saveComputerBtn, new Color(0.25f, 0.75f, 0.88f, 0.65f));
            controller.saveTrimmedToComputerButton = saveComputerBtn.GetComponent<Button>();
        }

        #endregion

        #region DaVinci Multi-Track Timeline & Fairlight Mixer

        private static void BuildLowerTimelineDeck(Transform canvasT, VideoEditorController controller)
        {
            GameObject deckGO = new GameObject("Lower_TimelineDeck", typeof(RectTransform), typeof(Image));
            deckGO.transform.SetParent(canvasT, false);
            RectTransform dRect = deckGO.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.005f, 0.005f);
            dRect.anchorMax = new Vector2(0.995f, 0.125f);
            dRect.offsetMin = dRect.offsetMax = Vector2.zero;
            deckGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(deckGO, ModernUITheme.ResolveBorder);

            // Timeline Top Toolbar (~32px)
            GameObject tbGO = new GameObject("Timeline_Toolbar", typeof(RectTransform), typeof(Image));
            tbGO.transform.SetParent(deckGO.transform, false);
            RectTransform tbRect = tbGO.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0, 1); tbRect.anchorMax = new Vector2(1, 1);
            tbRect.pivot = new Vector2(0.5f, 1); tbRect.anchoredPosition = Vector2.zero;
            tbRect.sizeDelta = new Vector2(0, 32);
            tbGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(tbGO, ModernUITheme.ResolveBorder);

            // SMPTE Timecode Box (Left)
            GameObject tcPlate = new GameObject("Plate_SMPTE", typeof(RectTransform), typeof(Image));
            tcPlate.transform.SetParent(tbGO.transform, false);
            RectTransform tcpRect = tcPlate.GetComponent<RectTransform>();
            tcpRect.anchorMin = tcpRect.anchorMax = tcpRect.pivot = new Vector2(0, 0.5f);
            tcpRect.anchoredPosition = new Vector2(10, 0);
            tcpRect.sizeDelta = new Vector2(140, 24);
            tcPlate.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(tcPlate, ModernUITheme.ResolveBorder);

            GameObject tcBigText = CreateText("Text_Timecode", "0.00s", tcPlate.transform, 13, Color.white);
            RectTransform tcbtRect = tcBigText.GetComponent<RectTransform>();
            tcbtRect.anchorMin = Vector2.zero; tcbtRect.anchorMax = Vector2.one;
            tcbtRect.offsetMin = tcbtRect.offsetMax = Vector2.zero;
            var tcbTMP = tcBigText.GetComponent<TextMeshProUGUI>();
            tcbTMP.alignment = TextAlignmentOptions.Center;
            tcbTMP.fontStyle = FontStyles.Bold;
            controller.timecodeText = tcbTMP;

            // Edit Tools Strip (Single Cut & Reset Trim)
            GameObject toolsGO = new GameObject("Tools_Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            toolsGO.transform.SetParent(tbGO.transform, false);
            RectTransform tlRect = toolsGO.GetComponent<RectTransform>();
            tlRect.anchorMin = tlRect.anchorMax = tlRect.pivot = new Vector2(0, 0.5f);
            tlRect.anchoredPosition = new Vector2(165, 0);
            tlRect.sizeDelta = new Vector2(175, 26);
            var thlg = toolsGO.GetComponent<HorizontalLayoutGroup>();
            thlg.childControlWidth = false; thlg.childControlHeight = true;
            thlg.spacing = 6;

            controller.cutButton = CreateButton("Btn_Cut", "✂ CUT", toolsGO.transform, new Vector2(70, 24), ModernUITheme.ResolveBlueTrack).GetComponent<Button>();
            CreateButton("Btn_ResetTrim_Toolbar", "RESET TRIM", toolsGO.transform, new Vector2(90, 24), ModernUITheme.ResolveCardBg);

            // Right Frame & Trim Summary
            GameObject rightInfoGO = new GameObject("Right_Info", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightInfoGO.transform.SetParent(tbGO.transform, false);
            RectTransform riRect = rightInfoGO.GetComponent<RectTransform>();
            riRect.anchorMin = riRect.anchorMax = riRect.pivot = new Vector2(1, 0.5f);
            riRect.anchoredPosition = new Vector2(-10, 0);
            riRect.sizeDelta = new Vector2(500, 26);
            var rihlg = rightInfoGO.GetComponent<HorizontalLayoutGroup>();
            rihlg.childControlWidth = false; rihlg.childControlHeight = true;
            rihlg.childAlignment = TextAnchor.MiddleRight;
            rihlg.spacing = 14;

            GameObject fGO = CreateText("Text_Frame", "Frame: 0 / 0 (60 FPS)", rightInfoGO.transform, 11, ModernUITheme.TextSecondary);
            fGO.GetComponent<RectTransform>().sizeDelta = new Vector2(170, 24);
            controller.frameText = fGO.GetComponent<TextMeshProUGUI>();

            GameObject trGO = CreateText("Text_TrimInfo", "Trim Range: Full Clip", rightInfoGO.transform, 11, ModernUITheme.TextAccentGold);
            trGO.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 24);
            trGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;
            controller.trimInfoText = trGO.GetComponent<TextMeshProUGUI>();

            // Tracks Body
            GameObject bodyGO = new GameObject("Timeline_TracksBody", typeof(RectTransform));
            bodyGO.transform.SetParent(deckGO.transform, false);
            RectTransform bRect = bodyGO.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero; bRect.anchorMax = Vector2.one;
            bRect.offsetMin = Vector2.zero; bRect.offsetMax = new Vector2(0, -32);

            BuildTimelineLanes(bodyGO.transform, controller);
        }

        private static void BuildTrackHeaders(Transform parent)
        {
            GameObject thGO = new GameObject("Track_Headers", typeof(RectTransform), typeof(Image));
            thGO.transform.SetParent(parent, false);
            RectTransform r = thGO.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 0.5f); r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(120, 0);
            thGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(thGO, ModernUITheme.ResolveBorder);

            // Ruler header spacer
            GameObject sp = new GameObject("Header_RulerSpacer", typeof(RectTransform), typeof(Image));
            sp.transform.SetParent(thGO.transform, false);
            RectTransform spr = sp.GetComponent<RectTransform>();
            spr.anchorMin = new Vector2(0, 1); spr.anchorMax = new Vector2(1, 1);
            spr.pivot = new Vector2(0.5f, 1); spr.sizeDelta = new Vector2(0, 26);
            sp.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            CreateText("Label", "TRACKS", sp.transform, 10, ModernUITheme.TextMuted).GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 0);

            // Track V1
            CreateTrackHeaderBox("Header_V1", "V1 MOTION", "🔒 👁", ModernUITheme.ResolveBlueTrack, thGO.transform, new Vector2(0, -26), 50);

            // Track K1
            CreateTrackHeaderBox("Header_K1", "K1 KINEMATICS", "📈 ⚙", ModernUITheme.ResolveAmberTrack, thGO.transform, new Vector2(0, -76), 45);

            // Track A1
            CreateTrackHeaderBox("Header_A1", "A1 TELEMETRY", "M S ●", ModernUITheme.ResolveTealTrack, thGO.transform, new Vector2(0, -121), 45);
        }

        private static GameObject CreateTrackHeaderBox(string name, string title, string badges, Color accentColor, Transform parent, Vector2 pos, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1);
            r.pivot = new Vector2(0.5f, 1); r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(0, height);
            go.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(go, ModernUITheme.ResolveBorder);

            GameObject pill = new GameObject("Pill", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(go.transform, false);
            RectTransform pr = pill.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0, 0); pr.anchorMax = new Vector2(0, 1);
            pr.pivot = new Vector2(0, 0.5f); pr.sizeDelta = new Vector2(4, 0);
            pill.GetComponent<Image>().color = accentColor;

            GameObject t = CreateText("Title", title, go.transform, 11, ModernUITheme.TextPrimary);
            t.GetComponent<RectTransform>().anchoredPosition = new Vector2(12, 8);
            t.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            GameObject b = CreateText("Badges", badges, go.transform, 10, ModernUITheme.TextMuted);
            b.GetComponent<RectTransform>().anchoredPosition = new Vector2(12, -8);

            return go;
        }

        private static void BuildTimelineLanes(Transform parent, VideoEditorController controller)
        {
            GameObject lanesArea = new GameObject("Timeline_Work_Area", typeof(RectTransform));
            lanesArea.transform.SetParent(parent, false);
            RectTransform laRect = lanesArea.GetComponent<RectTransform>();
            laRect.anchorMin = Vector2.zero; laRect.anchorMax = Vector2.one;
            laRect.offsetMin = Vector2.zero; laRect.offsetMax = Vector2.zero;

            // Ruler Bar
            GameObject rulerGO = new GameObject("Timeline_Ruler", typeof(RectTransform), typeof(Image));
            rulerGO.transform.SetParent(lanesArea.transform, false);
            RectTransform rRect = rulerGO.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0, 1); rRect.anchorMax = new Vector2(1, 1);
            rRect.pivot = new Vector2(0.5f, 1); rRect.sizeDelta = new Vector2(0, 26);
            rulerGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(rulerGO, ModernUITheme.ResolveBorder);

            string[] ticks = { "0.0s", "1.0s", "2.0s", "3.0s", "4.0s" };
            for (int i = 0; i < ticks.Length; i++)
            {
                float tNorm = (float)i / (ticks.Length - 1);
                GameObject tickLabel = CreateText("Tick_" + i, ticks[i], rulerGO.transform, 10, ModernUITheme.TextMuted);
                RectTransform tkr = tickLabel.GetComponent<RectTransform>();
                tkr.anchorMin = new Vector2(tNorm, 0.5f); tkr.anchorMax = new Vector2(tNorm, 0.5f);
                tkr.pivot = new Vector2(0.5f, 0.5f);
                tkr.anchoredPosition = Vector2.zero;
            }

            // Lanes Container
            GameObject lanesContainer = new GameObject("Lanes_Container", typeof(RectTransform), typeof(Image));
            lanesContainer.transform.SetParent(lanesArea.transform, false);
            RectTransform lcRect = lanesContainer.GetComponent<RectTransform>();
            lcRect.anchorMin = Vector2.zero; lcRect.anchorMax = Vector2.one;
            lcRect.offsetMin = Vector2.zero; lcRect.offsetMax = new Vector2(0, -26);
            lanesContainer.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            controller.timelineTrackRect = lcRect;

            // Track V1 Lane
            GameObject laneV1 = new GameObject("Lane_V1", typeof(RectTransform), typeof(Image));
            laneV1.transform.SetParent(lanesContainer.transform, false);
            RectTransform lv1 = laneV1.GetComponent<RectTransform>();
            lv1.anchorMin = new Vector2(0, 1); lv1.anchorMax = new Vector2(1, 1);
            lv1.pivot = new Vector2(0.5f, 1); lv1.anchoredPosition = Vector2.zero;
            lv1.sizeDelta = new Vector2(0, 50);
            laneV1.GetComponent<Image>().color = new Color(0.12f, 0.14f, 0.18f, 1f);
            ModernUITheme.ApplyCardOutline(laneV1, ModernUITheme.ResolveBorderSubtle);

            GameObject blockV1 = new GameObject("Block_Track_V1", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            blockV1.transform.SetParent(laneV1.transform, false);
            RectTransform bv1 = blockV1.GetComponent<RectTransform>();
            bv1.anchorMin = new Vector2(0, 0.08f); bv1.anchorMax = new Vector2(1, 0.92f);
            bv1.offsetMin = bv1.offsetMax = Vector2.zero;
            blockV1.GetComponent<Image>().color = ModernUITheme.ResolveBlueTrack;

            controller.EnsureFilmstripSlots(blockV1.transform);

            // Semi-transparent badge for clip title over filmstrip
            GameObject titleBadge = new GameObject("Badge_Title", typeof(RectTransform), typeof(Image));
            titleBadge.transform.SetParent(blockV1.transform, false);
            titleBadge.transform.SetAsLastSibling();
            RectTransform badgeRect = titleBadge.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 0.5f);
            badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(8, 0);
            badgeRect.sizeDelta = new Vector2(180, 24);
            titleBadge.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.82f);
            ModernUITheme.ApplyCardOutline(titleBadge, new Color(0.25f, 0.35f, 0.50f, 0.50f));

            controller.v1ClipTitleText = CreateText("Text_V1ClipTitle", "No clip loaded", titleBadge.transform, 11, Color.white).GetComponent<TextMeshProUGUI>();
            RectTransform tr = controller.v1ClipTitleText.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(8, 0);
            tr.offsetMax = new Vector2(-8, 0);
            controller.v1ClipTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            controller.v1ClipTitleText.fontStyle = FontStyles.Bold;

            // Dimmed masks for trimmed-off sections (Head & Tail)
            GameObject dimHead = new GameObject("Dim_Head", typeof(RectTransform), typeof(Image));
            dimHead.transform.SetParent(blockV1.transform, false);
            controller.trimDimLeft = dimHead.GetComponent<RectTransform>();
            controller.trimDimLeft.anchorMin = new Vector2(0f, 0f);
            controller.trimDimLeft.anchorMax = new Vector2(0f, 1f);
            controller.trimDimLeft.pivot = new Vector2(0f, 0.5f);
            controller.trimDimLeft.offsetMin = controller.trimDimLeft.offsetMax = Vector2.zero;
            Image dimHeadImg = dimHead.GetComponent<Image>();
            dimHeadImg.color = ModernUITheme.ResolveTrimDimmed;
            dimHeadImg.raycastTarget = false;
            dimHead.SetActive(false);

            GameObject dimTail = new GameObject("Dim_Tail", typeof(RectTransform), typeof(Image));
            dimTail.transform.SetParent(blockV1.transform, false);
            controller.trimDimRight = dimTail.GetComponent<RectTransform>();
            controller.trimDimRight.anchorMin = new Vector2(1f, 0f);
            controller.trimDimRight.anchorMax = new Vector2(1f, 1f);
            controller.trimDimRight.pivot = new Vector2(1f, 0.5f);
            controller.trimDimRight.offsetMin = controller.trimDimRight.offsetMax = Vector2.zero;
            Image dimTailImg = dimTail.GetComponent<Image>();
            dimTailImg.color = ModernUITheme.ResolveTrimDimmed;
            dimTailImg.raycastTarget = false;
            dimTail.SetActive(false);

            titleBadge.transform.SetAsLastSibling();

            // Scrubber Slider overlay (Spans entire lanes area for click/drag anywhere)
            GameObject sliderGO = new GameObject("Slider_Timeline", typeof(RectTransform), typeof(Slider), typeof(Image));
            sliderGO.transform.SetParent(lanesArea.transform, false);
            RectTransform sRect = sliderGO.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero; sRect.anchorMax = Vector2.one;
            sRect.offsetMin = sRect.offsetMax = Vector2.zero;

            Image sliderBgImg = sliderGO.GetComponent<Image>();
            sliderBgImg.color = Color.clear;
            sliderBgImg.raycastTarget = true;

            Slider slider = sliderGO.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f; slider.value = 0f;
            controller.timelineSlider = slider;

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGO.transform, false);
            RectTransform haRect = handleArea.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero; haRect.anchorMax = Vector2.one;
            haRect.offsetMin = haRect.offsetMax = Vector2.zero;

            GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(handleArea.transform, false);
            RectTransform hRect = handleGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(1, 1);
            Image hImg = handleGO.GetComponent<Image>();
            hImg.color = Color.clear;
            hImg.raycastTarget = false;

            slider.targetGraphic = hImg;
            slider.handleRect = hRect;

            // --- SIGNATURE DAVINCI RESOLVE RED PLAYHEAD ---
            // Full height red line spanning ruler and all tracks
            GameObject playheadGO = new GameObject("Line_Playhead", typeof(RectTransform), typeof(Image));
            playheadGO.transform.SetParent(lanesArea.transform, false);
            controller.playheadLine = playheadGO.GetComponent<RectTransform>();
            controller.playheadLine.anchorMin = new Vector2(0, 0); controller.playheadLine.anchorMax = new Vector2(0, 1);
            controller.playheadLine.pivot = new Vector2(0.5f, 0.5f);
            controller.playheadLine.sizeDelta = new Vector2(2, 0);
            controller.playheadLine.anchoredPosition = Vector2.zero;
            Image playheadImg = playheadGO.GetComponent<Image>();
            playheadImg.color = ModernUITheme.ResolveRedPlayhead;
            playheadImg.raycastTarget = true;

            // Red Playhead Cursor Head at Ruler
            GameObject cursorGO = new GameObject("Cursor_Playhead", typeof(RectTransform), typeof(Image));
            cursorGO.transform.SetParent(lanesArea.transform, false);
            controller.playheadCursor = cursorGO.GetComponent<RectTransform>();
            controller.playheadCursor.anchorMin = new Vector2(0, 1); controller.playheadCursor.anchorMax = new Vector2(0, 1);
            controller.playheadCursor.pivot = new Vector2(0.5f, 1);
            controller.playheadCursor.sizeDelta = new Vector2(16, 22);
            controller.playheadCursor.anchoredPosition = Vector2.zero;
            Image cursorImg = cursorGO.GetComponent<Image>();
            cursorImg.color = ModernUITheme.ResolveRedPlayhead;
            cursorImg.raycastTarget = true;

            controller.SetupPlayheadMarkerVisuals(controller.playheadCursor, controller.playheadLine);
            controller.SetupPlayheadMarkerEvents(controller.playheadCursor, controller.playheadLine);

            // Interactive Draggable In Marker (Parented to lanesArea on top of Slider_Timeline)
            GameObject markerIn = new GameObject("Marker_In", typeof(RectTransform), typeof(Image));
            markerIn.transform.SetParent(lanesArea.transform, false);
            controller.trimInMarker = markerIn.GetComponent<RectTransform>();
            controller.trimInMarker.anchorMin = new Vector2(0, 0); controller.trimInMarker.anchorMax = new Vector2(0, 1);
            controller.trimInMarker.anchoredPosition = Vector2.zero;
            controller.SetupTrimMarkerVisuals(controller.trimInMarker, true);
            controller.SetupTrimMarkerEvents(controller.trimInMarker, true);

            // Interactive Draggable Out Marker (Parented to lanesArea on top of Slider_Timeline)
            GameObject markerOut = new GameObject("Marker_Out", typeof(RectTransform), typeof(Image));
            markerOut.transform.SetParent(lanesArea.transform, false);
            controller.trimOutMarker = markerOut.GetComponent<RectTransform>();
            controller.trimOutMarker.anchorMin = new Vector2(1, 0); controller.trimOutMarker.anchorMax = new Vector2(1, 1);
            controller.trimOutMarker.anchoredPosition = Vector2.zero;
            controller.SetupTrimMarkerVisuals(controller.trimOutMarker, false);
            controller.SetupTrimMarkerEvents(controller.trimOutMarker, false);

            // DaVinci Resolve Hover Preview Card
            controller.EnsureHoverPreviewCard(lanesArea.transform);
        }

        private static void BuildFairlightMixer(Transform parent, VideoEditorController controller)
        {
            GameObject mixGO = new GameObject("Fairlight_Mixer", typeof(RectTransform), typeof(Image));
            mixGO.transform.SetParent(parent, false);
            RectTransform r = mixGO.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(1, 0); r.anchorMax = new Vector2(1, 1);
            r.pivot = new Vector2(1, 0.5f); r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(64, 0);
            mixGO.GetComponent<Image>().color = ModernUITheme.ResolveHeaderBg;
            ModernUITheme.ApplyCardOutline(mixGO, ModernUITheme.ResolveBorder);

            GameObject title = CreateText("Title", "MIXER", mixGO.transform, 10, ModernUITheme.TextPrimary);
            title.GetComponent<RectTransform>().anchoredPosition = new Vector2(10, 8);
            title.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;

            GameObject dimBtn = CreateButton("Btn_DIM", "DIM", mixGO.transform, new Vector2(30, 18), ModernUITheme.ResolveCardBg);
            dimBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(8, -14);
            dimBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 9;

            GameObject meterBox = new GameObject("Stereo_Meters", typeof(RectTransform), typeof(Image));
            meterBox.transform.SetParent(mixGO.transform, false);
            RectTransform mbRect = meterBox.GetComponent<RectTransform>();
            mbRect.anchorMin = new Vector2(0.12f, 0.08f); mbRect.anchorMax = new Vector2(0.88f, 0.76f);
            mbRect.offsetMin = mbRect.offsetMax = Vector2.zero;
            meterBox.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(meterBox, ModernUITheme.ResolveBorder);

            // Channel L
            GameObject trackL = new GameObject("Track_L", typeof(RectTransform), typeof(Image));
            trackL.transform.SetParent(meterBox.transform, false);
            RectTransform tlRect = trackL.GetComponent<RectTransform>();
            tlRect.anchorMin = new Vector2(0.15f, 0.04f); tlRect.anchorMax = new Vector2(0.45f, 0.96f);
            tlRect.offsetMin = tlRect.offsetMax = Vector2.zero;
            trackL.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 1f);

            GameObject barL = new GameObject("Bar_Level_L", typeof(RectTransform), typeof(Image));
            barL.transform.SetParent(trackL.transform, false);
            controller.vuMeterBarL = barL.GetComponent<RectTransform>();
            controller.vuMeterBarL.anchorMin = new Vector2(0, 0); controller.vuMeterBarL.anchorMax = new Vector2(1, 0.08f);
            controller.vuMeterBarL.offsetMin = controller.vuMeterBarL.offsetMax = Vector2.zero;
            barL.GetComponent<Image>().color = ModernUITheme.ResolveLevelGreen;

            // Channel R
            GameObject trackR = new GameObject("Track_R", typeof(RectTransform), typeof(Image));
            trackR.transform.SetParent(meterBox.transform, false);
            RectTransform trRect = trackR.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0.55f, 0.04f); trRect.anchorMax = new Vector2(0.85f, 0.96f);
            trRect.offsetMin = trRect.offsetMax = Vector2.zero;
            trackR.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 1f);

            GameObject barR = new GameObject("Bar_Level_R", typeof(RectTransform), typeof(Image));
            barR.transform.SetParent(trackR.transform, false);
            controller.vuMeterBarR = barR.GetComponent<RectTransform>();
            controller.vuMeterBarR.anchorMin = new Vector2(0, 0); controller.vuMeterBarR.anchorMax = new Vector2(1, 0.08f);
            controller.vuMeterBarR.offsetMin = controller.vuMeterBarR.offsetMax = Vector2.zero;
            barR.GetComponent<Image>().color = ModernUITheme.ResolveLevelGreen;
        }

        #endregion

        #region Return / Loading Screen

        private static void BuildLoadingScreen(Transform canvasT, VideoEditorController controller)
        {
            // 1. Root Overlay (Dimmed Ambient Scrim)
            GameObject overlayGO = new GameObject("Loading_Screen_Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            overlayGO.transform.SetParent(canvasT, false);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = Vector2.zero; ovRect.anchorMax = Vector2.one;
            ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

            Image ovImg = overlayGO.GetComponent<Image>();
            ovImg.color = new Color(0.06f, 0.08f, 0.12f, 0.70f); // Soft ambient backdrop
            ovImg.raycastTarget = true; // Blocks clicks behind while returning

            Canvas loadCanvas = overlayGO.AddComponent<Canvas>();
            loadCanvas.overrideSorting = true;
            loadCanvas.sortingOrder = 9999;
            overlayGO.AddComponent<GraphicRaycaster>();

            controller.loadingCanvasGroup = overlayGO.GetComponent<CanvasGroup>();
            controller.loadingCanvasGroup.alpha = 1f;

            // 2. Sleek Top-Edge Loading Bar
            GameObject topTrackGO = new GameObject("Top_Loading_Track", typeof(RectTransform), typeof(Image));
            topTrackGO.transform.SetParent(overlayGO.transform, false);
            RectTransform ttRect = topTrackGO.GetComponent<RectTransform>();
            ttRect.anchorMin = new Vector2(0f, 1f);
            ttRect.anchorMax = new Vector2(1f, 1f);
            ttRect.pivot = new Vector2(0.5f, 1f);
            ttRect.anchoredPosition = Vector2.zero;
            ttRect.sizeDelta = new Vector2(0f, 4f);
            topTrackGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 0.6f);

            GameObject topFillGO = new GameObject("Fill_TopBar", typeof(RectTransform), typeof(Image));
            topFillGO.transform.SetParent(topTrackGO.transform, false);
            RectTransform tfRect = topFillGO.GetComponent<RectTransform>();
            tfRect.anchorMin = new Vector2(0f, 0f);
            tfRect.anchorMax = new Vector2(0f, 1f);
            tfRect.pivot = new Vector2(0f, 0.5f);
            tfRect.offsetMin = tfRect.offsetMax = Vector2.zero;
            topFillGO.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.95f, 1f);
            controller.loadingTopFillBar = tfRect;

            // 3. Central Modern Modal Card (Exact theme & style matching the reference picture)
            GameObject cardGO = new GameObject("Loading_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            cardGO.transform.SetParent(overlayGO.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(460f, 138f);

            // Clean white/light card surface matching reference image background
            cardGO.GetComponent<Image>().color = new Color(0.985f, 0.988f, 1.0f, 1f);

            var outline = cardGO.GetComponent<Outline>();
            outline.effectColor = new Color(0.84f, 0.88f, 0.94f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            var shadow = cardGO.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.18f);
            shadow.effectDistance = new Vector2(0f, -4f);

            // Card Content Vertical Stack
            GameObject contentGO = new GameObject("Content_Container", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(cardGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(22, 16); cRect.offsetMax = new Vector2(-22, -16);

            var cvlg = contentGO.GetComponent<VerticalLayoutGroup>();
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            cvlg.spacing = 10f;

            // Row 1: Header (Title + Percentage)
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            headerRow.transform.SetParent(contentGO.transform, false);
            var hle = GetOrAddLayoutElement(headerRow);
            hle.minHeight = 24f;
            hle.preferredHeight = 24f;
            hle.flexibleHeight = 0f;

            var hhlg = headerRow.GetComponent<HorizontalLayoutGroup>();
            hhlg.childControlWidth = false; hhlg.childControlHeight = true;
            hhlg.childForceExpandWidth = false; hhlg.childForceExpandHeight = true;
            hhlg.childAlignment = TextAnchor.MiddleLeft;
            hhlg.spacing = 10f;

            // Title
            GameObject titleTextGO = CreateText("Title_Text", "Returning to Coach Session", headerRow.transform, 15, new Color(0.08f, 0.12f, 0.22f));
            var titleTMP = titleTextGO.GetComponent<TextMeshProUGUI>();
            titleTMP.fontStyle = FontStyles.Bold;
            titleTextGO.GetComponent<RectTransform>().sizeDelta = new Vector2(340f, 24f);

            // Percentage Readout
            GameObject pctGO = CreateText("Percent_Text", "0%", headerRow.transform, 13, new Color(0.18f, 0.48f, 0.95f));
            pctGO.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 24f);
            var pctTMP = pctGO.GetComponent<TextMeshProUGUI>();
            pctTMP.alignment = TextAlignmentOptions.Right;
            pctTMP.fontStyle = FontStyles.Bold;
            controller.loadingPercentText = pctTMP;

            // Row 2: Destination Subtitle
            GameObject destText = CreateText("Target_Text", "◀ Destination: Main Coach Session (LeSoCo v1.3.6)", contentGO.transform, 11, new Color(0.40f, 0.48f, 0.60f));
            var dle = GetOrAddLayoutElement(destText);
            dle.minHeight = 18f;
            dle.preferredHeight = 18f;
            dle.flexibleHeight = 0f;
            controller.loadingSceneTargetText = destText.GetComponent<TextMeshProUGUI>();

            // Row 3: THE PROGRESS BAR (Slender 6px height matching picture 2)
            // Track background: RGB(224, 230, 240) -> new Color(0.88f, 0.90f, 0.94f)
            GameObject barBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image));
            barBgGO.transform.SetParent(contentGO.transform, false);
            RectTransform barBgRect = barBgGO.GetComponent<RectTransform>();
            barBgRect.sizeDelta = new Vector2(0f, 6f);

            var ble = GetOrAddLayoutElement(barBgGO);
            ble.minHeight = 6f;
            ble.preferredHeight = 6f;
            ble.flexibleHeight = 0f;
            barBgGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 1f);

            // Active Fill: RGB(46, 122, 242) -> new Color(0.18f, 0.48f, 0.95f)
            GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(barBgGO.transform, false);
            RectTransform fRect = fillGO.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(0f, 1f);
            fRect.pivot = new Vector2(0f, 0.5f);
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            fillGO.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.95f, 1f);
            controller.loadingFillBar = fRect;

            // Row 4: Status updates
            GameObject statusGO = CreateText("Status_Text", "Preparing session handoff...", contentGO.transform, 10, new Color(0.48f, 0.55f, 0.66f));
            var sle = GetOrAddLayoutElement(statusGO);
            sle.minHeight = 16f;
            sle.preferredHeight = 16f;
            sle.flexibleHeight = 0f;
            controller.loadingStatusText = statusGO.GetComponent<TextMeshProUGUI>();

            controller.loadingScreenOverlay = overlayGO;
            controller.loadingScreenOverlay.SetActive(false);
        }

        #endregion

        #region Helper Factories

        private static LayoutElement GetOrAddLayoutElement(GameObject go)
        {
            if (go == null) return null;
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            return le;
        }

        private static GameObject CreateButton(string name, string label, Transform parent, Vector2 size, Color bgColor)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject textGO = CreateText("Text", label, btnGO.transform, 12, ModernUITheme.TextPrimary);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btnGO;
        }

        private static Button CreateStageNavigationButton(string name, bool isForward, Transform parent, Vector2 size)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyButtonOutline(btnGO);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(btnGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.anchorMin = iRect.anchorMax = iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.anchoredPosition = Vector2.zero;
            iRect.sizeDelta = new Vector2(20f, 26f);

            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = isForward ? ModernUITheme.GetVectorMotionStageNextSprite() : ModernUITheme.GetVectorMotionStagePrevSprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            GameObject textGO = CreateText("Text", "", btnGO.transform, 12, ModernUITheme.TextPrimary);
            textGO.SetActive(false);

            return btn;
        }

        private static GameObject CreateText(string name, string text, Transform parent, int fontSize, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Left;
            return go;
        }

        private static GameObject CreateInputField(string name, string placeholder, Transform parent, float width)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGO.transform.SetParent(parent, false);
            RectTransform rect = inputGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, 32);

            inputGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(inputGO, ModernUITheme.ResolveBorder);

            GameObject textGO = CreateText("Text", "", inputGO.transform, 11, ModernUITheme.TextPrimary);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(8, 4); tr.offsetMax = new Vector2(-8, 0);

            GameObject phGO = CreateText("Placeholder", placeholder, inputGO.transform, 11, ModernUITheme.TextMuted);
            RectTransform phr = phGO.GetComponent<RectTransform>();
            phr.anchorMin = Vector2.zero; phr.anchorMax = Vector2.one;
            phr.offsetMin = new Vector2(8, 4); phr.offsetMax = new Vector2(-8, 0);

            TMP_InputField input = inputGO.GetComponent<TMP_InputField>();
            input.textComponent = textGO.GetComponent<TextMeshProUGUI>();
            input.placeholder = phGO.GetComponent<TextMeshProUGUI>();
            return inputGO;
        }

        private static void CreateSeparator(Transform parent)
        {
            GameObject sepGO = new GameObject("Sep", typeof(RectTransform), typeof(Image));
            sepGO.transform.SetParent(parent, false);
            RectTransform r = sepGO.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(2, 24);
            sepGO.GetComponent<Image>().color = ModernUITheme.ResolveBorder;
        }

        public static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes)
            {
                if (s.path == scenePath) return;
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #endregion
    }
}
