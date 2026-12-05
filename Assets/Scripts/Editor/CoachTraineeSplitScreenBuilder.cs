using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using LeSoCo.UI;
using LeSoCo.SplitScreen;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Editor builder tool that automatically generates and configures the Coach and Trainee Split-Screen scene.
    /// Features side-by-side viewports (Left: Trainee | Right: Coach), dual 3D orbit cameras,
    /// dedicated Coach Screen button to load .lsc benchmarks, synchronized scrubbing timeline,
    /// and full DaVinci / modern sports-tech UI styling.
    /// </summary>
    public static class CoachTraineeSplitScreenBuilder
    {
        public const string ScenePath = "Assets/Scenes/CoachTraineeSplitScreen.unity";

        [MenuItem("LeSoCo/Coach & Trainee/Create or Rebuild Split Screen Scene", false, 60)]
        public static void BuildSplitScreenScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. EventSystem
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

            // 2. Controller Manager
            GameObject managerGO = new GameObject("CoachTrainee_Manager", typeof(CoachTraineeSplitScreenController), typeof(CoachTraineeSplitScreenTutorialController));
            CoachTraineeSplitScreenController controller = managerGO.GetComponent<CoachTraineeSplitScreenController>();
            controller.tutorialController = managerGO.GetComponent<CoachTraineeSplitScreenTutorialController>();

            // 2.5 Background Clear Camera (Purges full-screen GPU framebuffers so previous scenes never bleed through)
            GameObject clearCamGO = new GameObject("Background_Clear_Camera", typeof(Camera));
            clearCamGO.transform.position = Vector3.zero;
            Camera clearCam = clearCamGO.GetComponent<Camera>();
            clearCam.tag = "Untagged";
            clearCam.clearFlags = CameraClearFlags.SolidColor;
            clearCam.backgroundColor = ModernUITheme.ResolveDarkest;
            clearCam.cullingMask = 0; // Render nothing, purely clear frame buffer
            clearCam.depth = -10f;
            clearCam.rect = new Rect(0f, 0f, 1f, 1f);
            clearCam.nearClipPlane = 0.1f;
            clearCam.farClipPlane = 1f;
            AddUrpCameraDataIfPresent(clearCamGO);
            controller.backgroundClearCamera = clearCam;

            // 3. UI Canvas (4K UHD 3840x2160 Reference, Match = 0.5, Dynamic Pixels Per Unit = 4)
            GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ModernUITheme.ConfigureCanvasFor4K(canvas, 1.0f);

            // 4. Trainee 3D Studio (Left half: X = -20)
            GameObject traineeStudio = new GameObject("Trainee_Studio");
            traineeStudio.transform.position = new Vector3(-20f, 0f, 0f);

            // Trainee Lighting
            GameObject traineeLightGO = new GameObject("Trainee_DirectionalLight", typeof(Light));
            traineeLightGO.transform.SetParent(traineeStudio.transform, false);
            Light tLight = traineeLightGO.GetComponent<Light>();
            tLight.type = LightType.Directional;
            tLight.color = new Color(0.92f, 0.97f, 1.0f);
            tLight.intensity = 1.15f;
            tLight.cullingMask = CoachTraineeSplitScreenController.GetCameraCullingMask(isCoach: false);
            traineeLightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Trainee Turf Platform
            GameObject traineeFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            traineeFloor.name = "Trainee_Floor";
            traineeFloor.transform.SetParent(traineeStudio.transform, false);
            traineeFloor.transform.localPosition = Vector3.zero;
            traineeFloor.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            var tFloorRend = traineeFloor.GetComponent<Renderer>();
            if (tFloorRend != null)
            {
                Material m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                m.color = new Color(0.08f, 0.11f, 0.14f);
                tFloorRend.sharedMaterial = m;
            }

            // Trainee Avatar
            GameObject traineeAvatar = SpawnAvatar("Trainee_Avatar", traineeStudio.transform, Vector3.zero);
            controller.traineeAvatarRoot = traineeAvatar;
            controller.traineeAnimator = traineeAvatar.GetComponentInChildren<Animator>();

            // Trainee Camera (Viewport: 0 to 0.5)
            GameObject traineeCamGO = new GameObject("Trainee_Camera", typeof(Camera), typeof(AudioListener), typeof(SplitScreenOrbitCamera));
            traineeCamGO.transform.SetParent(traineeStudio.transform, false);
            Camera tCam = traineeCamGO.GetComponent<Camera>();
            tCam.tag = "Untagged";
            tCam.clearFlags = CameraClearFlags.SolidColor;
            tCam.backgroundColor = ModernUITheme.ResolveDarkest;
            tCam.cullingMask = CoachTraineeSplitScreenController.GetCameraCullingMask(isCoach: false);
            tCam.depth = 0f;
            tCam.rect = new Rect(0f, 0f, 0.5f, 1f);
            tCam.nearClipPlane = 0.3f;
            tCam.farClipPlane = 500f;
            traineeCamGO.transform.position = new Vector3(-20f, 1.00f, -1.732f);
            traineeCamGO.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            AddUrpCameraDataIfPresent(traineeCamGO);

            SplitScreenOrbitCamera tOrbit = traineeCamGO.GetComponent<SplitScreenOrbitCamera>();
            tOrbit.viewportRect = new Rect(0f, 0f, 0.5f, 1f);
            tOrbit.target = traineeAvatar.transform;
            tOrbit.ApplyHeightFraming(controller.traineeHeightCm / 100f, updateCurrentDistance: true);
            controller.traineeCamera = tCam;
            controller.traineeOrbitCam = tOrbit;
            CoachTraineeSplitScreenController.SetLayerRecursively(traineeStudio, CoachTraineeSplitScreenController.TraineeStudioLayer);

            // 5. Coach 3D Studio (Right half: X = 20)
            GameObject coachStudio = new GameObject("Coach_Studio");
            coachStudio.transform.position = new Vector3(20f, 0f, 0f);

            // Coach Lighting
            GameObject coachLightGO = new GameObject("Coach_DirectionalLight", typeof(Light));
            coachLightGO.transform.SetParent(coachStudio.transform, false);
            Light cLight = coachLightGO.GetComponent<Light>();
            cLight.type = LightType.Directional;
            cLight.color = new Color(1.0f, 0.96f, 0.90f);
            cLight.intensity = 1.15f;
            cLight.cullingMask = CoachTraineeSplitScreenController.GetCameraCullingMask(isCoach: true);
            coachLightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Coach Turf Platform
            GameObject coachFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            coachFloor.name = "Coach_Floor";
            coachFloor.transform.SetParent(coachStudio.transform, false);
            coachFloor.transform.localPosition = Vector3.zero;
            coachFloor.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            var cFloorRend = coachFloor.GetComponent<Renderer>();
            if (cFloorRend != null)
            {
                Material m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                m.color = new Color(0.12f, 0.10f, 0.08f);
                cFloorRend.sharedMaterial = m;
            }

            // Coach Avatar
            GameObject coachAvatar = SpawnAvatar("Coach_Avatar", coachStudio.transform, Vector3.zero);
            controller.coachAvatarRoot = coachAvatar;
            controller.coachAnimator = coachAvatar.GetComponentInChildren<Animator>();

            if (controller.humanoidAvatarAsset == null)
            {
                if (controller.coachAnimator != null && controller.coachAnimator.avatar != null)
                    controller.humanoidAvatarAsset = controller.coachAnimator.avatar;
                else if (controller.traineeAnimator != null && controller.traineeAnimator.avatar != null)
                    controller.humanoidAvatarAsset = controller.traineeAnimator.avatar;
            }

            // Coach Camera (Viewport: 0.5 to 1.0)
            GameObject coachCamGO = new GameObject("Coach_Camera", typeof(Camera), typeof(SplitScreenOrbitCamera));
            coachCamGO.transform.SetParent(coachStudio.transform, false);
            Camera cCam = coachCamGO.GetComponent<Camera>();
            cCam.tag = "MainCamera";
            cCam.clearFlags = CameraClearFlags.SolidColor;
            cCam.backgroundColor = ModernUITheme.ResolveDarkest;
            cCam.cullingMask = CoachTraineeSplitScreenController.GetCameraCullingMask(isCoach: true);
            cCam.depth = 1f;
            cCam.rect = new Rect(0.5f, 0f, 0.5f, 1f);
            cCam.nearClipPlane = 0.3f;
            cCam.farClipPlane = 500f;
            coachCamGO.transform.position = new Vector3(20f, 1.025f, -1.775f);
            coachCamGO.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            AddUrpCameraDataIfPresent(coachCamGO);

            SplitScreenOrbitCamera cOrbit = coachCamGO.GetComponent<SplitScreenOrbitCamera>();
            cOrbit.viewportRect = new Rect(0.5f, 0f, 0.5f, 1f);
            cOrbit.target = coachAvatar.transform;
            cOrbit.ApplyHeightFraming(controller.coachHeightCm / 100f, updateCurrentDistance: true);
            controller.coachCamera = cCam;
            controller.coachOrbitCam = cOrbit;
            CoachTraineeSplitScreenController.SetLayerRecursively(coachStudio, CoachTraineeSplitScreenController.CoachStudioLayer);

            // Link sibling orbit cameras for synchronized orbiting
            tOrbit.linkedCamera = cOrbit;
            cOrbit.linkedCamera = tOrbit;

            // 6. UI: Center Screen Split Divider Line
            GameObject dividerGO = new GameObject("Center_Split_Divider", typeof(RectTransform), typeof(Image));
            dividerGO.transform.SetParent(canvasGO.transform, false);
            RectTransform divRect = dividerGO.GetComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.5f, 0f);
            divRect.anchorMax = new Vector2(0.5f, 1f);
            divRect.pivot = new Vector2(0.5f, 0.5f);
            divRect.sizeDelta = new Vector2(2f, 0f);
            dividerGO.GetComponent<Image>().color = ModernUITheme.ResolveBorder;
            controller.centerDivider = dividerGO;

            // 7. UI: Top Navigation Bar
            BuildTopNavbar(canvasGO.transform, controller);

            // 8. UI: Trainee Screen Overlay (Left Viewport HUD)
            BuildTraineeScreenHUD(canvasGO.transform, controller);

            // 9. UI: Coach Screen Overlay (Right Viewport HUD with requested Coach Button!)
            BuildCoachScreenHUD(canvasGO.transform, controller);

            // 10. UI: Bottom Unified Playback & Scrubbing Deck
            BuildBottomTimelineDeck(canvasGO.transform, controller);

            // 11. UI: Floating Show UI Pill (Active only when UI is hidden)
            BuildFloatingShowUIButton(canvasGO.transform, controller);
            BuildFloatingErrorBanner(canvasGO.transform, controller);

            // 12. UI: Loading Screen Transition Overlay
            BuildLoadingScreen(canvasGO.transform, controller);

            // 12.5 UI: Head Reference Line & Athlete Height Modal Pop-up
            BuildHeadReferenceLine(canvasGO.transform, controller);
            BuildHeightInputPopup(canvasGO.transform, controller);

            // 13. UI: Viewport Selection Highlight Frames
            controller.EnsureAvatarColliders();
            controller.CleanupAvatarSelectionHighlights();
            controller.EnsureSelectionHighlightUI();
            controller.InitAthleteHeights();
            controller.EnsureHeightControls();
            controller.EnsureStageControls();
            controller.EnsureFloatingErrorBanner();

            // 14. Auto-bind all controller references
            controller.AutoBindReferencesIfMissing();
            controller.DisableKeyboardNavigationOnUI();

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
                Debug.Log($"[CoachTraineeSplitScreenBuilder] Successfully created Split Screen scene at: {ScenePath}");
                if (!Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("Coach & Trainee Split Screen Created",
                        $"The Split Screen Scene has been created successfully at:\n{ScenePath}\n\nFeatures:\n- Side-by-Side dual viewports (Left: Trainee | Right: Coach)\n- Prominent 'LOAD COACH MOTION' button on Coach screen\n- Synchronized timeline scrubber and offset alignment",
                        "Great!");
                }
            }
            else
            {
                Debug.LogError($"[CoachTraineeSplitScreenBuilder] Failed to save scene to: {ScenePath}");
            }
        }

        [MenuItem("LeSoCo/Coach & Trainee/Open Split Screen Scene", false, 61)]
        public static void OpenSplitScreenScene()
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
                if (EditorUtility.DisplayDialog("Scene Not Found", "The Split Screen scene has not been generated yet. Would you like to build it now?", "Build Scene", "Cancel"))
                {
                    BuildSplitScreenScene();
                }
            }
        }

        private static GameObject SpawnAvatar(string name, Transform parent, Vector3 localPos)
        {
            GameObject avatarGO = null;
            string prefabPath = "Assets/RehabSnapshots/SG_SoCo/Prefabs/Soccer_Player.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab != null)
            {
                avatarGO = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                avatarGO.name = name;
                avatarGO.transform.SetParent(parent, false);
                avatarGO.transform.localPosition = localPos;
            }
            else
            {
                avatarGO = new GameObject(name, typeof(Animator));
                avatarGO.transform.SetParent(parent, false);
                avatarGO.transform.localPosition = localPos;
            }

            // Ensure animator is present
            Animator anim = avatarGO.GetComponent<Animator>();
            if (anim == null) anim = avatarGO.AddComponent<Animator>();

            // Load and bind Humanoid Avatar matching Soccer_Player (HD Neutral M.fbx)
            Avatar humanoidAvatar = anim.avatar != null && anim.avatar.isHuman ? anim.avatar : null;
            if (humanoidAvatar == null)
            {
                var hdAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/RehabSnapshots/SG_SoCo/HD Neutral M.fbx");
                if (hdAssets != null)
                {
                    foreach (var sub in hdAssets)
                    {
                        if (sub is Avatar av && av.isHuman)
                        {
                            humanoidAvatar = av;
                            break;
                        }
                    }
                }
            }
            if (humanoidAvatar == null)
            {
                var subAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/CC4_Characters/CC4_DummyM_poses/CC4_Dummy_muscle.Fbx");
                if (subAssets != null)
                {
                    foreach (var sub in subAssets)
                    {
                        if (sub is Avatar av && av.isHuman)
                        {
                            humanoidAvatar = av;
                            break;
                        }
                    }
                }
            }
            if (humanoidAvatar != null)
            {
                anim.avatar = humanoidAvatar;
            }
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Ensure all SkinnedMeshRenderers do not get frustum-culled
            var smrs = avatarGO.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in smrs)
            {
                smr.updateWhenOffscreen = true;
            }

            return avatarGO;
        }

        private static void AddUrpCameraDataIfPresent(GameObject camGO)
        {
            var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamType != null)
            {
                var urpData = camGO.GetComponent(urpCamType) ?? camGO.AddComponent(urpCamType);
                if (urpData != null && camGO.name == "Background_Clear_Camera")
                {
                    try
                    {
                        var renderShadowsProp = urpCamType.GetProperty("renderShadows");
                        if (renderShadowsProp != null && renderShadowsProp.CanWrite)
                            renderShadowsProp.SetValue(urpData, false, null);

                        var renderPostProp = urpCamType.GetProperty("renderPostProcessing");
                        if (renderPostProp != null && renderPostProp.CanWrite)
                            renderPostProp.SetValue(urpData, false, null);
                    }
                    catch (Exception) { }
                }
            }
        }

        #region UI Builders

        private static void BuildTopNavbar(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            GameObject navGO = new GameObject("Top_Navbar", typeof(RectTransform), typeof(Image));
            navGO.transform.SetParent(canvasT, false);
            controller.topNavbar = navGO;
            RectTransform rect = navGO.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, 44f);
            navGO.GetComponent<Image>().color = ModernUITheme.ResolveDarkest;
            ModernUITheme.ApplyCardOutline(navGO, ModernUITheme.ResolveBorder);

            // Left: Back button
            GameObject backBtnGO = CreateButton("Btn_BackToMain", "◀ MAIN STUDIO", navGO.transform, new Vector2(130, 30), ModernUITheme.ResolveCardBg);
            RectTransform backRect = backBtnGO.GetComponent<RectTransform>();
            backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0f, 0.5f);
            backRect.anchoredPosition = new Vector2(12f, 0f);
            controller.backToMainButton = backBtnGO.GetComponent<Button>();

            // Title Brand beside Back Button
            GameObject centerGO = new GameObject("Center_Header", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            centerGO.transform.SetParent(navGO.transform, false);
            RectTransform cRect = centerGO.GetComponent<RectTransform>();
            cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0f, 0.5f);
            cRect.anchoredPosition = new Vector2(158f, 0f);
            cRect.sizeDelta = new Vector2(600, 36);
            var chlg = centerGO.GetComponent<HorizontalLayoutGroup>();
            chlg.childControlWidth = true; chlg.childControlHeight = true;
            chlg.childForceExpandWidth = false;
            chlg.childAlignment = TextAnchor.MiddleLeft;
            chlg.spacing = 10;

            GameObject titleGO = CreateText("Header_Title", "LESOCO | COACH & TRAINEE DUAL MOTION ANALYSIS", centerGO.transform, 12, ModernUITheme.TextPrimary);
            var titleTmp = titleGO.GetComponent<TextMeshProUGUI>();
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.enableWordWrapping = false;
            titleTmp.overflowMode = TextOverflowModes.Overflow;
            titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
            titleTmp.raycastTarget = false;

            // Right: View controls
            GameObject rightGO = new GameObject("Right_Controls", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightGO.transform.SetParent(navGO.transform, false);
            RectTransform rRect = rightGO.GetComponent<RectTransform>();
            rRect.anchorMin = rRect.anchorMax = rRect.pivot = new Vector2(1f, 0.5f);
            rRect.anchoredPosition = new Vector2(-12f, 0f);
            rRect.sizeDelta = new Vector2(980, 36);
            var rhlg = rightGO.GetComponent<HorizontalLayoutGroup>();
            rhlg.childControlWidth = false; rhlg.childControlHeight = true;
            rhlg.childForceExpandWidth = false;
            rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.spacing = 8;

            GameObject tutorialBtnGO = CreateButton("Btn_HelpTutorial", "? TUTORIAL", rightGO.transform, new Vector2(95, 30), ModernUITheme.ResolveCardBg);
            tutorialBtnGO.GetComponentInChildren<TextMeshProUGUI>().color = ModernUITheme.TextAccentCyan;
            ModernUITheme.ApplyButtonOutline(tutorialBtnGO, ModernUITheme.TextAccentCyan);
            controller.tutorialButton = tutorialBtnGO.GetComponent<Button>();

            GameObject bioBtnGO = CreateButton("Btn_AthleteBiometrics", "BIOMETRICS [B]", rightGO.transform, new Vector2(130, 30), ModernUITheme.ResolveCardBg);
            bioBtnGO.GetComponentInChildren<TextMeshProUGUI>().color = ModernUITheme.TextAccentCyan;
            ModernUITheme.ApplyButtonOutline(bioBtnGO, ModernUITheme.TextAccentCyan);
            controller.biometricsButton = bioBtnGO.GetComponent<Button>();
            controller.biometricsButtonText = bioBtnGO.GetComponentInChildren<TextMeshProUGUI>();

            GameObject toggleUiGO = CreateButton("Btn_ToggleUI", "HIDE UI  [H]", rightGO.transform, new Vector2(130, 30), ModernUITheme.ResolveCardBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(toggleUiGO, "icon_eye", ModernUITheme.TextPrimary, "HIDE UI  [H]", ModernUITheme.TextPrimary, 14f, 6f);
            controller.toggleUIButton = toggleUiGO.GetComponent<Button>();
            controller.toggleUIButtonText = toggleUiGO.GetComponentInChildren<TextMeshProUGUI>();

            GameObject hlBtnGO = CreateButton("Btn_ToggleHeadLine", "HEAD LINE: ON", rightGO.transform, new Vector2(145, 30), ModernUITheme.ResolveCardBg);
            ModernUITheme.ApplyButtonOutline(hlBtnGO, ModernUITheme.TextAccentRuby);
            controller.toggleHeadLineButton = hlBtnGO.GetComponent<Button>();
            controller.toggleHeadLineButtonText = hlBtnGO.GetComponentInChildren<TextMeshProUGUI>();

            GameObject syncBtnGO = CreateButton("Btn_SyncCameras", "SYNC CAMERAS: OFF", rightGO.transform, new Vector2(170, 30), ModernUITheme.ResolveCardBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(syncBtnGO, "icon_unsync", ModernUITheme.TextSecondary, "SYNC CAMERAS: OFF", ModernUITheme.TextSecondary, 14f, 6f);
            controller.syncCamerasButton = syncBtnGO.GetComponent<Button>();
            controller.syncCamerasButtonText = syncBtnGO.GetComponentInChildren<TextMeshProUGUI>();

            GameObject resetBtnGO = CreateButton("Btn_ResetCameras", "RESET VIEWS", rightGO.transform, new Vector2(120, 30), ModernUITheme.ResolveCardBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(resetBtnGO, "icon_reset", ModernUITheme.TextPrimary, "RESET VIEWS", ModernUITheme.TextPrimary, 14f, 6f);
            controller.resetCamerasButton = resetBtnGO.GetComponent<Button>();

            GameObject resetSessionBtnGO = CreateButton("Btn_ResetSession", "RESET SESSION", rightGO.transform, new Vector2(135, 30), ModernUITheme.ResolveCardBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(resetSessionBtnGO, "icon_reset", ModernUITheme.TextPrimary, "RESET SESSION", ModernUITheme.TextPrimary, 14f, 6f);
            controller.resetSessionButton = resetSessionBtnGO.GetComponent<Button>();
            controller.resetButton = resetSessionBtnGO.GetComponent<Button>();
        }

        private static void BuildTraineeScreenHUD(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            // Left half overlay container
            GameObject leftOverlay = new GameObject("Trainee_Screen_HUD", typeof(RectTransform));
            leftOverlay.transform.SetParent(canvasT, false);
            controller.traineeHUD = leftOverlay;
            RectTransform loRect = leftOverlay.GetComponent<RectTransform>();
            loRect.anchorMin = new Vector2(0f, 0f);
            loRect.anchorMax = new Vector2(0.5f, 1f);
            loRect.offsetMin = loRect.offsetMax = Vector2.zero;

            // Trainee Info Card (Top-Left)
            GameObject cardGO = new GameObject("Trainee_InfoCard", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(leftOverlay.transform, false);
            RectTransform cRect = cardGO.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 1f);
            cRect.anchorMax = new Vector2(0f, 1f);
            cRect.pivot = new Vector2(0f, 1f);
            cRect.anchoredPosition = new Vector2(16f, -56f);
            cRect.sizeDelta = new Vector2(340f, 134f);
            cardGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            // Trainee Badge Header
            GameObject badgeGO = new GameObject("Badge_Trainee", typeof(RectTransform), typeof(Image));
            badgeGO.transform.SetParent(cardGO.transform, false);
            RectTransform bRect = badgeGO.GetComponent<RectTransform>();
            bRect.anchorMin = bRect.anchorMax = bRect.pivot = new Vector2(0f, 1f);
            bRect.anchoredPosition = new Vector2(10f, -10f);
            bRect.sizeDelta = new Vector2(120f, 22f);
            badgeGO.GetComponent<Image>().color = ModernUITheme.BtnTraineeActive;
            ModernUITheme.ApplyButtonOutline(badgeGO, ModernUITheme.TextAccentCyan);
            controller.traineeIndicatorBadge = badgeGO.GetComponent<Image>();

            GameObject bText = CreateText("Text", "● TRAINEE VIEW", badgeGO.transform, 10, Color.white);
            var bTmp = bText.GetComponent<TextMeshProUGUI>();
            bTmp.alignment = TextAlignmentOptions.Center;
            bTmp.fontStyle = FontStyles.Bold;
            bTmp.enableWordWrapping = false;
            bTmp.overflowMode = TextOverflowModes.Overflow;
            bText.GetComponent<RectTransform>().anchorMin = Vector2.zero;
            bText.GetComponent<RectTransform>().anchorMax = Vector2.one;
            bText.GetComponent<RectTransform>().offsetMin = bText.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            // Frame counter readout
            GameObject framesGO = CreateText("Text_TraineeFrames", "Frame 0/0", cardGO.transform, 11, ModernUITheme.TextAccentCyan);
            RectTransform fRect = framesGO.GetComponent<RectTransform>();
            fRect.anchorMin = fRect.anchorMax = fRect.pivot = new Vector2(1f, 1f);
            fRect.anchoredPosition = new Vector2(-12f, -12f);
            framesGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;
            controller.traineeFramesText = framesGO.GetComponent<TextMeshProUGUI>();

            // Clip Title
            GameObject titleGO = CreateText("Text_TraineeClipTitle", "<b>TRAINEE:</b> Trainee Attempt", cardGO.transform, 12, ModernUITheme.TextPrimary);
            RectTransform tRect = titleGO.GetComponent<RectTransform>();
            tRect.anchorMin = tRect.anchorMax = tRect.pivot = new Vector2(0f, 1f);
            tRect.anchoredPosition = new Vector2(12f, -35f);
            controller.traineeTitleText = titleGO.GetComponent<TextMeshProUGUI>();

            // Athlete Name
            GameObject athGO = CreateText("Text_TraineeAthlete", "Profile: <color=#38BDF8>Athlete</color>", cardGO.transform, 11, ModernUITheme.TextSecondary);
            RectTransform aRect = athGO.GetComponent<RectTransform>();
            aRect.anchorMin = aRect.anchorMax = aRect.pivot = new Vector2(0f, 1f);
            aRect.anchoredPosition = new Vector2(12f, -60f);
            controller.traineeAthleteText = athGO.GetComponent<TextMeshProUGUI>();

            // Trainee Height & Biometrics Button
            GameObject heightBtnGO = CreateButton("Btn_TraineeHeight", "HEIGHT: 175 cm  |  70 kg  |  24 yr", cardGO.transform, new Vector2(316f, 22f), ModernUITheme.ResolveCardBg);
            RectTransform heightRect = heightBtnGO.GetComponent<RectTransform>();
            heightRect.anchorMin = heightRect.anchorMax = heightRect.pivot = new Vector2(0.5f, 0f);
            heightRect.anchoredPosition = new Vector2(0f, 36f);
            ModernUITheme.ApplyButtonOutline(heightBtnGO, ModernUITheme.TextAccentCyan);
            controller.traineeHeightButton = heightBtnGO.GetComponent<Button>();
            controller.traineeHeightButtonText = heightBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            controller.traineeHeightButtonText.color = ModernUITheme.TextAccentCyan;
            controller.traineeHeightButtonText.fontSize = 10;

            // Load Trainee Motion Button
            GameObject loadBtnGO = CreateButton("Btn_LoadTraineeMotion", "LOAD TRAINEE MOTION", cardGO.transform, new Vector2(316f, 26f), ModernUITheme.ResolveCardBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(loadBtnGO, "icon_folder", ModernUITheme.TextAccentCyan, "LOAD TRAINEE MOTION", Color.white, 14f, 6f);
            RectTransform lRect = loadBtnGO.GetComponent<RectTransform>();
            lRect.anchorMin = lRect.anchorMax = lRect.pivot = new Vector2(0.5f, 0f);
            lRect.anchoredPosition = new Vector2(0f, 6f);
            ModernUITheme.ApplyButtonOutline(loadBtnGO, ModernUITheme.TextAccentCyan);
            controller.loadTraineeButton = loadBtnGO.GetComponent<Button>();

            // Camera Hint (Bottom-Left)
            GameObject hintGO = CreateText("Text_TraineeCamHint", "Left/Right Drag: Orbit  •  Mid/Shift+Drag or WASD: Pan  •  Scroll: Zoom  •  [F] Frame  •  [1-5] Views", leftOverlay.transform, 10, ModernUITheme.TextMuted);
            RectTransform hRect = hintGO.GetComponent<RectTransform>();
            hRect.anchorMin = hRect.anchorMax = hRect.pivot = new Vector2(0f, 0f);
            hRect.anchoredPosition = new Vector2(16f, 181f);

            // Empty State Warning Prompt (Trainee)
            GameObject traineePrompt = new GameObject("Placeholder_Prompt_Trainee", typeof(RectTransform));
            traineePrompt.transform.SetParent(leftOverlay.transform, false);
            RectTransform tpRect = traineePrompt.GetComponent<RectTransform>();
            tpRect.anchorMin = new Vector2(0.08f, 0.25f);
            tpRect.anchorMax = new Vector2(0.92f, 0.75f);
            tpRect.offsetMin = tpRect.offsetMax = Vector2.zero;

            GameObject tpTextGO = CreateText("Prompt_Text", "No .LSC Motion Clip Loaded\n\nClick 'LOAD TRAINEE MOTION' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)", traineePrompt.transform, 15, ModernUITheme.TextSecondary);
            RectTransform tptRect = tpTextGO.GetComponent<RectTransform>();
            tptRect.anchorMin = Vector2.zero;
            tptRect.anchorMax = Vector2.one;
            tptRect.offsetMin = tptRect.offsetMax = Vector2.zero;
            tpTextGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            controller.traineePrompt = traineePrompt;
        }

        private static void BuildCoachScreenHUD(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            // Right half overlay container
            GameObject rightOverlay = new GameObject("Coach_Screen_HUD", typeof(RectTransform));
            rightOverlay.transform.SetParent(canvasT, false);
            controller.coachHUD = rightOverlay;
            RectTransform roRect = rightOverlay.GetComponent<RectTransform>();
            roRect.anchorMin = new Vector2(0.5f, 0f);
            roRect.anchorMax = new Vector2(1f, 1f);
            roRect.offsetMin = roRect.offsetMax = Vector2.zero;

            // Coach Info Card (Top-Right)
            GameObject cardGO = new GameObject("Coach_InfoCard", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(rightOverlay.transform, false);
            RectTransform cRect = cardGO.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(1f, 1f);
            cRect.anchoredPosition = new Vector2(-16f, -56f);
            cRect.sizeDelta = new Vector2(350f, 134f);
            cardGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            // Coach Badge Header
            GameObject badgeGO = new GameObject("Badge_Coach", typeof(RectTransform), typeof(Image));
            badgeGO.transform.SetParent(cardGO.transform, false);
            RectTransform bRect = badgeGO.GetComponent<RectTransform>();
            bRect.anchorMin = bRect.anchorMax = bRect.pivot = new Vector2(0f, 1f);
            bRect.anchoredPosition = new Vector2(10f, -10f);
            bRect.sizeDelta = new Vector2(110f, 22f);
            badgeGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;
            ModernUITheme.ApplyButtonOutline(badgeGO, ModernUITheme.TextAccentGold);
            controller.coachIndicatorBadge = badgeGO.GetComponent<Image>();

            GameObject bText = CreateText("Text", "★ COACH VIEW", badgeGO.transform, 10, Color.white);
            var bTmp = bText.GetComponent<TextMeshProUGUI>();
            bTmp.alignment = TextAlignmentOptions.Center;
            bTmp.fontStyle = FontStyles.Bold;
            bTmp.enableWordWrapping = false;
            bTmp.overflowMode = TextOverflowModes.Overflow;
            bText.GetComponent<RectTransform>().anchorMin = Vector2.zero;
            bText.GetComponent<RectTransform>().anchorMax = Vector2.one;
            bText.GetComponent<RectTransform>().offsetMin = bText.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            // Frame counter readout
            GameObject framesGO = CreateText("Text_CoachFrames", "Frame 0/0", cardGO.transform, 11, ModernUITheme.TextAccentGold);
            RectTransform fRect = framesGO.GetComponent<RectTransform>();
            fRect.anchorMin = fRect.anchorMax = fRect.pivot = new Vector2(1f, 1f);
            fRect.anchoredPosition = new Vector2(-12f, -12f);
            framesGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;
            controller.coachFramesText = framesGO.GetComponent<TextMeshProUGUI>();

            // Clip Title
            GameObject titleGO = CreateText("Text_CoachClipTitle", "<b>COACH:</b> Coach Benchmark", cardGO.transform, 12, ModernUITheme.TextPrimary);
            RectTransform tRect = titleGO.GetComponent<RectTransform>();
            tRect.anchorMin = tRect.anchorMax = tRect.pivot = new Vector2(0f, 1f);
            tRect.anchoredPosition = new Vector2(12f, -35f);
            controller.coachTitleText = titleGO.GetComponent<TextMeshProUGUI>();

            // Coach Profile
            GameObject athGO = CreateText("Text_CoachAthlete", "Profile: <color=#FBBF24>Master Coach</color>", cardGO.transform, 11, ModernUITheme.TextSecondary);
            RectTransform aRect = athGO.GetComponent<RectTransform>();
            aRect.anchorMin = aRect.anchorMax = aRect.pivot = new Vector2(0f, 1f);
            aRect.anchoredPosition = new Vector2(12f, -60f);
            controller.coachAthleteText = athGO.GetComponent<TextMeshProUGUI>();

            // Coach Height & Biometrics Button
            GameObject heightBtnGO = CreateButton("Btn_CoachHeight", "HEIGHT: 180 cm  |  75 kg  |  32 yr", cardGO.transform, new Vector2(326f, 22f), ModernUITheme.ResolveCardBg);
            RectTransform heightRect = heightBtnGO.GetComponent<RectTransform>();
            heightRect.anchorMin = heightRect.anchorMax = heightRect.pivot = new Vector2(0.5f, 0f);
            heightRect.anchoredPosition = new Vector2(0f, 36f);
            ModernUITheme.ApplyButtonOutline(heightBtnGO, ModernUITheme.TextAccentGold);
            controller.coachHeightButton = heightBtnGO.GetComponent<Button>();
            controller.coachHeightButtonText = heightBtnGO.GetComponentInChildren<TextMeshProUGUI>();
            controller.coachHeightButtonText.color = ModernUITheme.TextAccentGold;
            controller.coachHeightButtonText.fontSize = 10;

            // --- THE PRIMARY REQUESTED BUTTON ON THE COACH SCREEN ---
            GameObject loadBtnGO = CreateButton("Btn_LoadCoachMotion", "LOAD COACH MOTION", cardGO.transform, new Vector2(326f, 26f), ModernUITheme.BtnCoachActive);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(loadBtnGO, "icon_folder", Color.white, "LOAD COACH MOTION", Color.white, 14f, 6f);
            RectTransform lRect = loadBtnGO.GetComponent<RectTransform>();
            lRect.anchorMin = lRect.anchorMax = lRect.pivot = new Vector2(0.5f, 0f);
            lRect.anchoredPosition = new Vector2(0f, 6f);
            loadBtnGO.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(loadBtnGO, ModernUITheme.TextAccentGold);
            controller.loadCoachButton = loadBtnGO.GetComponent<Button>();

            // Camera Hint (Bottom-Right)
            GameObject hintGO = CreateText("Text_CoachCamHint", "Left/Right Drag: Orbit  •  Mid/Shift+Drag or WASD: Pan  •  Scroll: Zoom  •  [F] Frame  •  [1-5] Views", rightOverlay.transform, 10, ModernUITheme.TextMuted);
            RectTransform hRect = hintGO.GetComponent<RectTransform>();
            hRect.anchorMin = hRect.anchorMax = hRect.pivot = new Vector2(1f, 0f);
            hRect.anchoredPosition = new Vector2(-16f, 181f);
            hintGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;

            // Empty State Warning Prompt (Coach)
            GameObject coachPrompt = new GameObject("Placeholder_Prompt_Coach", typeof(RectTransform));
            coachPrompt.transform.SetParent(rightOverlay.transform, false);
            RectTransform cpRect = coachPrompt.GetComponent<RectTransform>();
            cpRect.anchorMin = new Vector2(0.08f, 0.25f);
            cpRect.anchorMax = new Vector2(0.92f, 0.75f);
            cpRect.offsetMin = cpRect.offsetMax = Vector2.zero;

            GameObject cpTextGO = CreateText("Prompt_Text", "No .LSC Motion Clip Loaded\n\nClick 'LOAD COACH MOTION' to load recorded kinematics.\n\n(Exclusively supports LeSoCo .lsc format)", coachPrompt.transform, 15, ModernUITheme.TextSecondary);
            RectTransform cptRect = cpTextGO.GetComponent<RectTransform>();
            cptRect.anchorMin = Vector2.zero;
            cptRect.anchorMax = Vector2.one;
            cptRect.offsetMin = cptRect.offsetMax = Vector2.zero;
            cpTextGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            controller.coachPrompt = coachPrompt;
        }

        private static void BuildBottomTimelineDeck(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            GameObject deckGO = new GameObject("Bottom_TimelineDeck", typeof(RectTransform), typeof(Image));
            deckGO.transform.SetParent(canvasT, false);
            controller.bottomTimelineDeck = deckGO;
            RectTransform dRect = deckGO.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0f, 0f);
            dRect.anchorMax = new Vector2(1f, 0f);
            dRect.pivot = new Vector2(0.5f, 0f);
            dRect.anchoredPosition = Vector2.zero;
            dRect.sizeDelta = new Vector2(0f, CoachTraineeSplitScreenController.BottomTimelineDeckHeight);
            deckGO.GetComponent<Image>().color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(deckGO, ModernUITheme.ResolveBorder);

            // Status Banner right above dual timelines
            GameObject statusGO = CreateText("Text_StatusBanner", "Ready to review motion", deckGO.transform, 11, ModernUITheme.TextSecondary);
            RectTransform stRect = statusGO.GetComponent<RectTransform>();
            stRect.anchorMin = stRect.anchorMax = stRect.pivot = new Vector2(0.5f, 1f);
            stRect.anchoredPosition = new Vector2(0f, -6f);
            stRect.sizeDelta = new Vector2(1200, 16);
            statusGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            controller.statusBannerText = statusGO.GetComponent<TextMeshProUGUI>();

            // Dedicated Side-by-Side DaVinci-Style Timeline Bars (Trainee Left | Coach Right, read-only / no trimming)
            GameObject dualRowGO = new GameObject("Dual_TimelineRow", typeof(RectTransform));
            dualRowGO.transform.SetParent(deckGO.transform, false);
            RectTransform dualRect = dualRowGO.GetComponent<RectTransform>();
            dualRect.anchorMin = new Vector2(0f, 1f);
            dualRect.anchorMax = new Vector2(1f, 1f);
            dualRect.pivot = new Vector2(0.5f, 1f);
            dualRect.anchoredPosition = new Vector2(0f, -24f);
            dualRect.sizeDelta = new Vector2(0f, 62f);

            GameObject traineeSlotGO = new GameObject("Trainee_TimelineSlot", typeof(RectTransform));
            traineeSlotGO.transform.SetParent(dualRowGO.transform, false);
            RectTransform tsRect = traineeSlotGO.GetComponent<RectTransform>();
            tsRect.anchorMin = new Vector2(0f, 0f);
            tsRect.anchorMax = new Vector2(0.5f, 1f);
            tsRect.offsetMin = new Vector2(16f, 0f);
            tsRect.offsetMax = new Vector2(-6f, 0f);

            var traineeBar = SplitScreenTimelineBar.Create("Trainee_TimelineBar", traineeSlotGO.transform, isCoachSide: false, onScrubbed: null);
            controller.traineeTimelineBar = traineeBar;
            controller.timelineSlider = traineeBar.SliderComponent;

            GameObject coachSlotGO = new GameObject("Coach_TimelineSlot", typeof(RectTransform));
            coachSlotGO.transform.SetParent(dualRowGO.transform, false);
            RectTransform csRect = coachSlotGO.GetComponent<RectTransform>();
            csRect.anchorMin = new Vector2(0.5f, 0f);
            csRect.anchorMax = new Vector2(1f, 1f);
            csRect.offsetMin = new Vector2(6f, 0f);
            csRect.offsetMax = new Vector2(-16f, 0f);

            var coachBar = SplitScreenTimelineBar.Create("Coach_TimelineBar", coachSlotGO.transform, isCoachSide: true, onScrubbed: null);
            controller.coachTimelineBar = coachBar;

            // Lower Transport Row
            GameObject transportGO = new GameObject("Transport_Row", typeof(RectTransform));
            transportGO.transform.SetParent(deckGO.transform, false);
            RectTransform tRect = transportGO.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0f);
            tRect.anchorMax = new Vector2(1f, 0f);
            tRect.pivot = new Vector2(0.5f, 0f);
            tRect.anchoredPosition = new Vector2(0f, 6f);
            tRect.sizeDelta = new Vector2(0f, 36f);

            // Left Section: Timecode, Frame & Auto Detect 4-Stages
            GameObject leftCluster = new GameObject("Left_TimecodeCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            leftCluster.transform.SetParent(transportGO.transform, false);
            RectTransform lcRect = leftCluster.GetComponent<RectTransform>();
            lcRect.anchorMin = lcRect.anchorMax = lcRect.pivot = new Vector2(0f, 0.5f);
            lcRect.anchoredPosition = new Vector2(24f, 0f);
            lcRect.sizeDelta = new Vector2(490f, 32f);
            var lhlg = leftCluster.GetComponent<HorizontalLayoutGroup>();
            lhlg.childControlWidth = false; lhlg.childControlHeight = true;
            lhlg.childAlignment = TextAnchor.MiddleLeft;
            lhlg.spacing = 14;

            GameObject tcGO = CreateText("Text_Timecode", "00:00:00:00", leftCluster.transform, 14, ModernUITheme.TextAccentCyan);
            tcGO.GetComponent<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            controller.timecodeText = tcGO.GetComponent<TextMeshProUGUI>();

            GameObject frameGO = CreateText("Text_FrameCounter", "FRAME: 001 / 090", leftCluster.transform, 12, ModernUITheme.TextPrimary);
            controller.frameCounterText = frameGO.GetComponent<TextMeshProUGUI>();

            GameObject autoDetectGO = CreateButton("Btn_AutoDetectStages", "AUTO DETECT", leftCluster.transform, new Vector2(115f, 26f), new Color(0.12f, 0.42f, 0.52f, 1f));
            ModernUITheme.ApplyButtonOutline(autoDetectGO, ModernUITheme.TextAccentCyan);
            controller.autoDetectStagesButton = autoDetectGO.GetComponent<Button>();

            // Center Section: Transport Controls with 4-Stage Motion Navigation
            GameObject centerCluster = new GameObject("Center_TransportCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            centerCluster.transform.SetParent(transportGO.transform, false);
            RectTransform ccRect = centerCluster.GetComponent<RectTransform>();
            ccRect.anchorMin = ccRect.anchorMax = ccRect.pivot = new Vector2(0.5f, 0.5f);
            ccRect.anchoredPosition = Vector2.zero;
            ccRect.sizeDelta = new Vector2(790f, 32f);
            var chlg = centerCluster.GetComponent<HorizontalLayoutGroup>();
            chlg.childControlWidth = false; chlg.childControlHeight = true;
            chlg.childAlignment = TextAnchor.MiddleCenter;
            chlg.spacing = 8;

            GameObject jumpInGO = CreateButton("Btn_JumpIn", "|◀", centerCluster.transform, new Vector2(36f, 30f), ModernUITheme.ResolveCardBg);
            controller.jumpInButton = jumpInGO.GetComponent<Button>();

            controller.prevStageButton = CreateStageNavigationButton("Btn_PrevStage", isForward: false, centerCluster.transform, new Vector2(38f, 30f));

            GameObject stepBackGO = CreateButton("Btn_StepBack", "◀ 1f", centerCluster.transform, new Vector2(46f, 30f), ModernUITheme.ResolveCardBg);
            controller.stepBackButton = stepBackGO.GetComponent<Button>();

            GameObject playPauseGO = CreateButton("Btn_PlayPause", "▶ PLAY", centerCluster.transform, new Vector2(95f, 30f), ModernUITheme.BtnPlay);
            playPauseGO.GetComponentInChildren<TextMeshProUGUI>().fontStyle = FontStyles.Bold;
            ModernUITheme.ApplyButtonOutline(playPauseGO, ModernUITheme.TextAccentMint);
            controller.playPauseButton = playPauseGO.GetComponent<Button>();
            controller.playPauseButtonText = playPauseGO.GetComponentInChildren<TextMeshProUGUI>();

            GameObject stepFwdGO = CreateButton("Btn_StepForward", "1f ▶", centerCluster.transform, new Vector2(46f, 30f), ModernUITheme.ResolveCardBg);
            controller.stepForwardButton = stepFwdGO.GetComponent<Button>();

            controller.nextStageButton = CreateStageNavigationButton("Btn_NextStage", isForward: true, centerCluster.transform, new Vector2(38f, 30f));

            GameObject jumpOutGO = CreateButton("Btn_JumpOut", "▶|", centerCluster.transform, new Vector2(36f, 30f), ModernUITheme.ResolveCardBg);
            controller.jumpOutButton = jumpOutGO.GetComponent<Button>();

            // Loop Toggle
            GameObject loopGO = CreateToggle("Toggle_Loop", "Loop", centerCluster.transform, 75f);
            controller.loopToggle = loopGO.GetComponent<Toggle>();

            // Auto-Hide UI on Play Toggle (disabled by default so pressing play does not hide UI)
            GameObject hideOnPlayGO = CreateToggle("Toggle_HideUIOnPlay", "Hide on Play", centerCluster.transform, 115f);
            controller.hideUIOnPlayToggle = hideOnPlayGO.GetComponent<Toggle>();
            controller.hideUIOnPlayToggle.isOn = false;
            controller.autoHideUIOnPlay = false;

            // Speed pills
            GameObject sp025 = CreateButton("Btn_SpeedQuarter", "0.25x", centerCluster.transform, new Vector2(52f, 26f), ModernUITheme.ResolveCardBg);
            GameObject sp050 = CreateButton("Btn_SpeedHalf", "0.5x", centerCluster.transform, new Vector2(46f, 26f), ModernUITheme.ResolveCardBg);
            GameObject sp100 = CreateButton("Btn_SpeedNormal", "1.0x", centerCluster.transform, new Vector2(46f, 26f), ModernUITheme.BtnTraineeActive);
            GameObject sp200 = CreateButton("Btn_SpeedDouble", "2.0x", centerCluster.transform, new Vector2(46f, 26f), ModernUITheme.ResolveCardBg);
            controller.speedQuarterBtn = sp025.GetComponent<Button>();
            controller.speedHalfBtn = sp050.GetComponent<Button>();
            controller.speedNormalBtn = sp100.GetComponent<Button>();
            controller.speedDoubleBtn = sp200.GetComponent<Button>();

            // Right Section: Sync Offset Alignment
            GameObject rightCluster = new GameObject("Right_SyncOffsetCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightCluster.transform.SetParent(transportGO.transform, false);
            RectTransform rcRect = rightCluster.GetComponent<RectTransform>();
            rcRect.anchorMin = rcRect.anchorMax = rcRect.pivot = new Vector2(1f, 0.5f);
            rcRect.anchoredPosition = new Vector2(-24f, 0f);
            rcRect.sizeDelta = new Vector2(340f, 32f);
            var rhlg = rightCluster.GetComponent<HorizontalLayoutGroup>();
            rhlg.childControlWidth = false; rhlg.childControlHeight = true;
            rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.spacing = 6;

            GameObject offsetMinusGO = CreateButton("Btn_OffsetMinus", "-", rightCluster.transform, new Vector2(28f, 26f), ModernUITheme.ResolveCardBg);
            controller.offsetMinusBtn = offsetMinusGO.GetComponent<Button>();

            GameObject offsetTextGO = CreateText("Text_OffsetValue", "SYNC OFFSET: +0f", rightCluster.transform, 11, ModernUITheme.TextAccentGold);
            offsetTextGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
            offsetTextGO.GetComponent<RectTransform>().sizeDelta = new Vector2(130f, 26f);
            controller.offsetText = offsetTextGO.GetComponent<TextMeshProUGUI>();

            GameObject offsetPlusGO = CreateButton("Btn_OffsetPlus", "+", rightCluster.transform, new Vector2(28f, 26f), ModernUITheme.ResolveCardBg);
            controller.offsetPlusBtn = offsetPlusGO.GetComponent<Button>();

            GameObject offsetResetGO = CreateButton("Btn_OffsetReset", "RESET", rightCluster.transform, new Vector2(55f, 26f), ModernUITheme.ResolveCardBg);
            controller.offsetResetBtn = offsetResetGO.GetComponent<Button>();
            if (controller.resetButton == null) controller.resetButton = controller.offsetResetBtn;
        }

        private static void BuildFloatingShowUIButton(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            GameObject floatBtnGO = CreateButton("Btn_FloatingShowUI", "UNHIDE UI  [H]", canvasT, new Vector2(145f, 32f), ModernUITheme.ResolvePanelBg);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(floatBtnGO, "icon_eye", ModernUITheme.TextAccentCyan, "UNHIDE UI  [H]", ModernUITheme.TextAccentCyan, 14f, 6f);
            RectTransform fsRect = floatBtnGO.GetComponent<RectTransform>();
            fsRect.anchorMin = fsRect.anchorMax = fsRect.pivot = new Vector2(1f, 1f);
            fsRect.anchoredPosition = new Vector2(-16f, -16f);
            ModernUITheme.ApplyButtonOutline(floatBtnGO, ModernUITheme.TextAccentCyan);
            controller.floatingShowUIButton = floatBtnGO.GetComponent<Button>();
            floatBtnGO.SetActive(false);
        }

        private static void BuildFloatingErrorBanner(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            GameObject bannerGO = new GameObject("SplitScreen_FloatingErrorBanner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
            bannerGO.transform.SetParent(canvasT, false);
            RectTransform rt = bannerGO.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 146f);
            rt.sizeDelta = new Vector2(580f, 38f);

            Image img = bannerGO.GetComponent<Image>();
            img.color = new Color(0.14f, 0.08f, 0.09f, 0.96f);
            ModernUITheme.ApplyCardOutline(bannerGO, ModernUITheme.BtnRecord);
            var shadow = bannerGO.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -2f);

            CanvasGroup cg = bannerGO.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;

            Button btn = bannerGO.GetComponent<Button>();
            btn.targetGraphic = img;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            btn.onClick.AddListener(() => {
                controller.SetUIVisibility(true, true);
                controller.DismissFloatingErrorBanner();
            });

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(bannerGO.transform, false);
            RectTransform tr = txtGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(16f, 0f); tr.offsetMax = new Vector2(-16f, 0f);
            TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.text = "⚠ ERROR: Cannot play — No motion clip imported! Press [H] to unhide UI.";
            tmp.fontSize = 11;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(1f, 0.70f, 0.70f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            controller.floatingErrorBanner = rt;
            controller.floatingErrorText = tmp;
            bannerGO.SetActive(false);
        }

        #endregion

        #region UI Helpers

        private static GameObject CreateButton(string name, string label, Transform parent, Vector2 size, Color bgColor)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;
            ModernUITheme.ApplyButtonOutline(btnGO);

            Button btn = btnGO.GetComponent<Button>();
            btn.targetGraphic = img;
            var bNav = btn.navigation;
            bNav.mode = Navigation.Mode.None;
            btn.navigation = bNav;

            GameObject textGO = CreateText("Text", label, btnGO.transform, 11, ModernUITheme.TextPrimary);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            TextMeshProUGUI btnTmp = textGO.GetComponent<TextMeshProUGUI>();
            btnTmp.alignment = TextAlignmentOptions.Center;
            btnTmp.raycastTarget = false;
            btnTmp.enableWordWrapping = false;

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
            ModernUITheme.ApplyButtonOutline(btnGO, ModernUITheme.ResolveBorder);

            Button btn = btnGO.GetComponent<Button>();
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(btnGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.anchorMin = iRect.anchorMax = iRect.pivot = new Vector2(0.5f, 0.5f);
            iRect.anchoredPosition = Vector2.zero;
            iRect.sizeDelta = new Vector2(20f, 24f);

            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = isForward ? ModernUITheme.GetVectorMotionStageNextSprite() : ModernUITheme.GetVectorMotionStagePrevSprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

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
            tmp.raycastTarget = false;
            return go;
        }

        private static GameObject CreateSlider(string name, Transform parent, Vector2 size)
        {
            GameObject sliderGO = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderGO.transform.SetParent(parent, false);
            RectTransform sRect = sliderGO.GetComponent<RectTransform>();
            sRect.sizeDelta = size;

            Slider slider = sliderGO.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;

            // Background Track
            GameObject bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(sliderGO.transform, false);
            RectTransform bgRect = bgGO.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.35f);
            bgRect.anchorMax = new Vector2(1f, 0.65f);
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bgGO.GetComponent<Image>().color = ModernUITheme.TimelineTrackBg;

            // Fill Area
            GameObject fillAreaGO = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGO.transform.SetParent(sliderGO.transform, false);
            RectTransform faRect = fillAreaGO.GetComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0f, 0.35f);
            faRect.anchorMax = new Vector2(1f, 0.65f);
            faRect.offsetMin = new Vector2(5f, 0f);
            faRect.offsetMax = new Vector2(-5f, 0f);

            GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(fillAreaGO.transform, false);
            RectTransform fRect = fillGO.GetComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            fillGO.GetComponent<Image>().color = ModernUITheme.TimelineFill;
            slider.fillRect = fRect;

            // Handle Area
            GameObject handleAreaGO = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGO.transform.SetParent(sliderGO.transform, false);
            RectTransform haRect = handleAreaGO.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.offsetMin = new Vector2(5f, 0f);
            haRect.offsetMax = new Vector2(-5f, 0f);

            GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(handleAreaGO.transform, false);
            RectTransform hRect = handleGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(6f, -6f);
            handleGO.GetComponent<Image>().color = ModernUITheme.TimelineHandle;
            ModernUITheme.ApplyButtonOutline(handleGO, ModernUITheme.ResolveRedPlayhead);
            slider.handleRect = hRect;

            slider.targetGraphic = handleGO.GetComponent<Image>();
            var sNav = slider.navigation;
            sNav.mode = Navigation.Mode.None;
            slider.navigation = sNav;
            return sliderGO;
        }

        private static GameObject CreateToggle(string name, string label, Transform parent, float width)
        {
            GameObject toggleGO = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            toggleGO.transform.SetParent(parent, false);
            RectTransform tRect = toggleGO.GetComponent<RectTransform>();
            tRect.sizeDelta = new Vector2(width, 28f);

            Toggle toggle = toggleGO.GetComponent<Toggle>();

            // Background
            GameObject bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(toggleGO.transform, false);
            RectTransform bgRect = bgGO.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.5f);
            bgRect.anchorMax = new Vector2(0f, 0.5f);
            bgRect.anchoredPosition = new Vector2(10f, 0f);
            bgRect.sizeDelta = new Vector2(18f, 18f);
            bgGO.GetComponent<Image>().color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyButtonOutline(bgGO);

            // Checkmark
            GameObject checkGO = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkGO.transform.SetParent(bgGO.transform, false);
            RectTransform chkRect = checkGO.GetComponent<RectTransform>();
            chkRect.anchorMin = Vector2.zero; chkRect.anchorMax = Vector2.one;
            chkRect.offsetMin = new Vector2(3f, 3f); chkRect.offsetMax = new Vector2(-3f, -3f);
            checkGO.GetComponent<Image>().color = ModernUITheme.TextAccentMint;

            // Label
            GameObject labelGO = CreateText("Label", label, toggleGO.transform, 11, ModernUITheme.TextPrimary);
            RectTransform lRect = labelGO.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0f); lRect.anchorMax = new Vector2(1f, 1f);
            lRect.offsetMin = new Vector2(24f, 0f); lRect.offsetMax = Vector2.zero;
            labelGO.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;

            toggle.graphic = checkGO.GetComponent<Image>();
            toggle.targetGraphic = bgGO.GetComponent<Image>();
            toggle.isOn = true;
            var tNav = toggle.navigation;
            tNav.mode = Navigation.Mode.None;
            toggle.navigation = tNav;

            return toggleGO;
        }

        private static void BuildLoadingScreen(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            // 1. Root Overlay (Dimmed Ambient Scrim)
            GameObject overlayGO = new GameObject("Loading_Screen_Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            overlayGO.transform.SetParent(canvasT, false);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = Vector2.zero; ovRect.anchorMax = Vector2.one;
            ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

            Image ovImg = overlayGO.GetComponent<Image>();
            ovImg.color = new Color(0.06f, 0.08f, 0.12f, 0.75f);
            ovImg.raycastTarget = true; // Blocks clicks behind while loading

            Canvas loadCanvas = overlayGO.AddComponent<Canvas>();
            loadCanvas.overrideSorting = true;
            loadCanvas.sortingOrder = 9999;
            overlayGO.AddComponent<GraphicRaycaster>();

            CanvasGroup cGroup = overlayGO.GetComponent<CanvasGroup>();
            cGroup.alpha = 1f;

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
            topFillGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;

            // 3. Central Modern Modal Card
            GameObject cardGO = new GameObject("Loading_Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            cardGO.transform.SetParent(overlayGO.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(460f, 138f);

            cardGO.GetComponent<Image>().color = new Color(0.985f, 0.988f, 1.0f, 1f);

            var outline = cardGO.GetComponent<Outline>();
            outline.effectColor = new Color(0.84f, 0.88f, 0.94f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            var shadow = cardGO.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.16f);
            shadow.effectDistance = new Vector2(0f, -4f);

            // Card Content Vertical Stack
            GameObject contentGO = new GameObject("Content_Container", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGO.transform.SetParent(cardGO.transform, false);
            RectTransform cRect = contentGO.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero; cRect.anchorMax = Vector2.one;
            cRect.offsetMin = new Vector2(22, 16); cRect.offsetMax = new Vector2(-22, -16);

            var cvlg = contentGO.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 8f;
            cvlg.childAlignment = TextAnchor.UpperLeft;
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = false;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;

            // Row 1: Header Row (Title + Percentage)
            GameObject headerRow = new GameObject("Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerRow.transform.SetParent(contentGO.transform, false);
            var hle = headerRow.GetComponent<LayoutElement>();
            hle.minHeight = 24f; hle.preferredHeight = 24f; hle.flexibleHeight = 0f;

            var hlg = headerRow.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = true;

            GameObject titleGO = new GameObject("Title_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleGO.transform.SetParent(headerRow.transform, false);
            var tle = titleGO.GetComponent<LayoutElement>();
            tle.flexibleWidth = 1f;
            var tTMP = titleGO.GetComponent<TextMeshProUGUI>();
            tTMP.text = "RETURNING TO COACH SESSION";
            tTMP.fontSize = 13;
            tTMP.fontStyle = FontStyles.Bold;
            tTMP.color = new Color(0.12f, 0.15f, 0.22f);
            tTMP.alignment = TextAlignmentOptions.Left;

            GameObject pctGO = new GameObject("Percent_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            pctGO.transform.SetParent(headerRow.transform, false);
            pctGO.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 24f);
            var pctTMP = pctGO.GetComponent<TextMeshProUGUI>();
            pctTMP.text = "0%";
            pctTMP.fontSize = 13;
            pctTMP.color = ModernUITheme.BtnCoachActive;
            pctTMP.alignment = TextAlignmentOptions.Right;
            pctTMP.fontStyle = FontStyles.Bold;

            // Row 2: Destination Subtitle
            GameObject destText = new GameObject("Target_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            destText.transform.SetParent(contentGO.transform, false);
            var dle = destText.GetComponent<LayoutElement>();
            dle.minHeight = 18f; dle.preferredHeight = 18f; dle.flexibleHeight = 0f;
            var destTMP = destText.GetComponent<TextMeshProUGUI>();
            destTMP.text = "• Destination: Main Coach Session (LeSoCo v1.3.9)";
            destTMP.fontSize = 11;
            destTMP.color = new Color(0.40f, 0.48f, 0.60f);

            // Row 3: Progress Bar
            GameObject barBgGO = new GameObject("Progress_Bar_Bg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            barBgGO.transform.SetParent(contentGO.transform, false);
            RectTransform barBgRect = barBgGO.GetComponent<RectTransform>();
            barBgRect.sizeDelta = new Vector2(0f, 6f);
            var ble = barBgGO.GetComponent<LayoutElement>();
            ble.minHeight = 6f; ble.preferredHeight = 6f; ble.flexibleHeight = 0f;
            barBgGO.GetComponent<Image>().color = new Color(0.88f, 0.90f, 0.94f, 1f);

            GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(barBgGO.transform, false);
            RectTransform fRect = fillGO.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(0f, 1f);
            fRect.pivot = new Vector2(0f, 0.5f);
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            fillGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;

            // Row 4: Status updates
            GameObject statusGO = new GameObject("Status_Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            statusGO.transform.SetParent(contentGO.transform, false);
            var sle = statusGO.GetComponent<LayoutElement>();
            sle.minHeight = 16f; sle.preferredHeight = 16f; sle.flexibleHeight = 0f;
            var statusTMP = statusGO.GetComponent<TextMeshProUGUI>();
            statusTMP.text = "Preparing session handoff...";
            statusTMP.fontSize = 10;
            statusTMP.color = new Color(0.48f, 0.55f, 0.66f);

            // Wire directly to controller
            controller.loadingScreenOverlay = overlayGO;
            controller.loadingCanvasGroup = cGroup;
            controller.loadingTopFillBar = tfRect;
            controller.loadingFillBar = fRect;
            controller.loadingPercentText = pctTMP;
            controller.loadingSceneTargetText = destTMP;
            controller.loadingStatusText = statusTMP;

            overlayGO.SetActive(false);
        }

        private static void BuildHeadReferenceLine(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            Transform legacy = canvasT.Find("SplitScreen_HeadReferenceLine");
            if (legacy != null)
            {
                UnityEngine.Object.DestroyImmediate(legacy.gameObject);
            }

            // 1. Coach Head Reference Line (Right Screen: anchorMin x=0.5, anchorMax x=1.0)
            GameObject lineCoachGO = new GameObject("SplitScreen_CoachHeadReferenceLine", typeof(RectTransform), typeof(Image));
            lineCoachGO.transform.SetParent(canvasT, false);
            RectTransform coachRt = lineCoachGO.GetComponent<RectTransform>();
            coachRt.anchorMin = new Vector2(0.5f, 0f);
            coachRt.anchorMax = new Vector2(1f, 0f);
            coachRt.pivot = new Vector2(0.5f, 0.5f);
            coachRt.sizeDelta = new Vector2(0f, 2.5f);
            coachRt.anchoredPosition = new Vector2(0f, 600f);

            Image coachImg = lineCoachGO.GetComponent<Image>();
            coachImg.color = new Color(0.96f, 0.22f, 0.22f, 0.95f);
            coachImg.raycastTarget = false;

            GameObject coachBadgeGO = new GameObject("Badge_ReferenceLabel", typeof(RectTransform), typeof(Image));
            coachBadgeGO.transform.SetParent(lineCoachGO.transform, false);
            RectTransform coachBrt = coachBadgeGO.GetComponent<RectTransform>();
            coachBrt.anchorMin = coachBrt.anchorMax = coachBrt.pivot = new Vector2(0.5f, 0.5f);
            coachBrt.anchoredPosition = new Vector2(0f, 15f);
            coachBrt.sizeDelta = new Vector2(250f, 22f);

            Image coachBImg = coachBadgeGO.GetComponent<Image>();
            coachBImg.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
            ModernUITheme.ApplyCardOutline(coachBadgeGO, new Color(0.96f, 0.22f, 0.22f, 0.70f));

            GameObject coachTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            coachTxtGO.transform.SetParent(coachBadgeGO.transform, false);
            RectTransform coachTr = coachTxtGO.GetComponent<RectTransform>();
            coachTr.anchorMin = Vector2.zero; coachTr.anchorMax = Vector2.one;
            coachTr.offsetMin = coachTr.offsetMax = Vector2.zero;
            TextMeshProUGUI coachTmp = coachTxtGO.GetComponent<TextMeshProUGUI>();
            coachTmp.text = "━ COACH HEAD REF: 180 cm ━";
            coachTmp.fontSize = 10;
            coachTmp.fontStyle = FontStyles.Bold;
            coachTmp.alignment = TextAlignmentOptions.Center;
            coachTmp.color = ModernUITheme.TextPrimary;

            controller.coachHeadReferenceLine = coachRt;
            controller.coachHeadReferenceLineText = coachTmp;

            // 2. Trainee Head Reference Line (Left Screen: anchorMin x=0.0, anchorMax x=0.5)
            GameObject lineTraineeGO = new GameObject("SplitScreen_TraineeHeadReferenceLine", typeof(RectTransform), typeof(Image));
            lineTraineeGO.transform.SetParent(canvasT, false);
            RectTransform traineeRt = lineTraineeGO.GetComponent<RectTransform>();
            traineeRt.anchorMin = new Vector2(0f, 0f);
            traineeRt.anchorMax = new Vector2(0.5f, 0f);
            traineeRt.pivot = new Vector2(0.5f, 0.5f);
            traineeRt.sizeDelta = new Vector2(0f, 2.5f);
            traineeRt.anchoredPosition = new Vector2(0f, 600f);

            Image traineeImg = lineTraineeGO.GetComponent<Image>();
            traineeImg.color = new Color(0.96f, 0.22f, 0.22f, 0.95f);
            traineeImg.raycastTarget = false;

            GameObject traineeBadgeGO = new GameObject("Badge_ReferenceLabel", typeof(RectTransform), typeof(Image));
            traineeBadgeGO.transform.SetParent(lineTraineeGO.transform, false);
            RectTransform traineeBrt = traineeBadgeGO.GetComponent<RectTransform>();
            traineeBrt.anchorMin = traineeBrt.anchorMax = traineeBrt.pivot = new Vector2(0.5f, 0.5f);
            traineeBrt.anchoredPosition = new Vector2(0f, 15f);
            traineeBrt.sizeDelta = new Vector2(280f, 22f);

            Image traineeBImg = traineeBadgeGO.GetComponent<Image>();
            traineeBImg.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
            ModernUITheme.ApplyCardOutline(traineeBadgeGO, new Color(0.96f, 0.22f, 0.22f, 0.70f));

            GameObject traineeTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            traineeTxtGO.transform.SetParent(traineeBadgeGO.transform, false);
            RectTransform traineeTr = traineeTxtGO.GetComponent<RectTransform>();
            traineeTr.anchorMin = Vector2.zero; traineeTr.anchorMax = Vector2.one;
            traineeTr.offsetMin = traineeTr.offsetMax = Vector2.zero;
            TextMeshProUGUI traineeTmp = traineeTxtGO.GetComponent<TextMeshProUGUI>();
            traineeTmp.text = "━ TRAINEE HEAD REF: 175 cm ━";
            traineeTmp.fontSize = 10;
            traineeTmp.fontStyle = FontStyles.Bold;
            traineeTmp.alignment = TextAlignmentOptions.Center;
            traineeTmp.color = ModernUITheme.TextPrimary;

            controller.traineeHeadReferenceLine = traineeRt;
            controller.traineeHeadReferenceLineText = traineeTmp;

            // Backward compatibility
            controller.headReferenceLine = coachRt;
            controller.headReferenceLineText = coachTmp;
        }

        private static void BuildHeightInputPopup(Transform canvasT, CoachTraineeSplitScreenController controller)
        {
            GameObject overlayGO = new GameObject("Height_Input_Popup", typeof(RectTransform), typeof(Image));
            overlayGO.transform.SetParent(canvasT, false);
            RectTransform ovRect = overlayGO.GetComponent<RectTransform>();
            ovRect.anchorMin = Vector2.zero;
            ovRect.anchorMax = Vector2.one;
            ovRect.offsetMin = ovRect.offsetMax = Vector2.zero;

            Image ovImg = overlayGO.GetComponent<Image>();
            ovImg.color = new Color(0f, 0f, 0f, 0.65f);
            ovImg.raycastTarget = true;

            // Centered card
            GameObject cardGO = new GameObject("Popup_Card", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(overlayGO.transform, false);
            RectTransform cRect = cardGO.GetComponent<RectTransform>();
            cRect.anchorMin = cRect.anchorMax = cRect.pivot = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(480f, 440f);

            Image cImg = cardGO.GetComponent<Image>();
            cImg.color = ModernUITheme.ResolvePanelBg;
            ModernUITheme.ApplyCardOutline(cardGO, ModernUITheme.ResolveBorder);

            // Header Row
            GameObject headerGO = new GameObject("Header_Row", typeof(RectTransform));
            headerGO.transform.SetParent(cardGO.transform, false);
            RectTransform hRect = headerGO.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -8f);
            hRect.sizeDelta = new Vector2(-28f, 30f);

            GameObject titleGO = new GameObject("Text_Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGO.transform.SetParent(headerGO.transform, false);
            RectTransform titRect = titleGO.GetComponent<RectTransform>();
            titRect.anchorMin = Vector2.zero; titRect.anchorMax = Vector2.one;
            titRect.offsetMin = titRect.offsetMax = Vector2.zero;
            TextMeshProUGUI titTMP = titleGO.GetComponent<TextMeshProUGUI>();
            titTMP.text = "SET ATHLETE BIOMETRICS";
            titTMP.fontSize = 13;
            titTMP.fontStyle = FontStyles.Bold;
            titTMP.color = ModernUITheme.TextAccentCyan;
            titTMP.alignment = TextAlignmentOptions.MidlineLeft;
            controller.heightPopupTitleText = titTMP;

            // Close Button
            GameObject closeBtnGO = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnGO.transform.SetParent(headerGO.transform, false);
            RectTransform clRect = closeBtnGO.GetComponent<RectTransform>();
            clRect.anchorMin = clRect.anchorMax = clRect.pivot = new Vector2(1f, 0.5f);
            clRect.sizeDelta = new Vector2(24f, 24f);
            Image clImg = closeBtnGO.GetComponent<Image>();
            clImg.color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyButtonOutline(closeBtnGO, ModernUITheme.ResolveBorder);
            CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(closeBtnGO, "icon_close", ModernUITheme.TextSecondary, "", ModernUITheme.TextSecondary, 12f, 0f);
            controller.heightPopupCloseBtn = closeBtnGO.GetComponent<Button>();

            // Desc
            GameObject descGO = new GameObject("Text_Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
            descGO.transform.SetParent(cardGO.transform, false);
            RectTransform dRect = descGO.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0f, 1f); dRect.anchorMax = new Vector2(1f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -40f);
            dRect.sizeDelta = new Vector2(-28f, 20f);
            TextMeshProUGUI dTMP = descGO.GetComponent<TextMeshProUGUI>();
            dTMP.text = "Input weight, age, and height to calibrate kinematic scaling & biomechanics:";
            dTMP.fontSize = 11;
            dTMP.color = ModernUITheme.TextSecondary;
            dTMP.alignment = TextAlignmentOptions.Center;

            // Section 1: HEIGHT (cm)
            BuildBiometricSection(
                "Height_Section",
                "BODY HEIGHT (cm)",
                "icon_biometric_height",
                ModernUITheme.TextAccentCyan,
                "Input_HeightVal",
                "175",
                "cm",
                -66f,
                cardGO.transform,
                out controller.heightInputField,
                out controller.heightPopupMinus5Btn,
                out controller.heightPopupMinus1Btn,
                out controller.heightPopupPlus1Btn,
                out controller.heightPopupPlus5Btn);
            if (controller.heightInputField != null) controller.heightInputField.contentType = TMP_InputField.ContentType.DecimalNumber;

            // Section 2: WEIGHT (kg)
            BuildBiometricSection(
                "Weight_Section",
                "BODY WEIGHT (kg)",
                "icon_biometric_weight",
                ModernUITheme.TextAccentGold,
                "Input_WeightVal",
                "70",
                "kg",
                -128f,
                cardGO.transform,
                out controller.weightInputField,
                out controller.weightPopupMinus5Btn,
                out controller.weightPopupMinus1Btn,
                out controller.weightPopupPlus1Btn,
                out controller.weightPopupPlus5Btn);
            if (controller.weightInputField != null) controller.weightInputField.contentType = TMP_InputField.ContentType.DecimalNumber;

            // Section 3: AGE (years)
            BuildBiometricSection(
                "Age_Section",
                "ATHLETE AGE (years)",
                "icon_biometric_age",
                new Color(0.65f, 0.55f, 0.98f, 1f),
                "Input_AgeVal",
                "24",
                "yrs",
                -190f,
                cardGO.transform,
                out controller.ageInputField,
                out controller.agePopupMinus5Btn,
                out controller.agePopupMinus1Btn,
                out controller.agePopupPlus1Btn,
                out controller.agePopupPlus5Btn);
            if (controller.ageInputField != null) controller.ageInputField.contentType = TMP_InputField.ContentType.IntegerNumber;

            // Section 4: BMI Summary Card
            GameObject bmiCardGO = new GameObject("Card_BmiSummary", typeof(RectTransform), typeof(Image));
            bmiCardGO.transform.SetParent(cardGO.transform, false);
            RectTransform bcRect = bmiCardGO.GetComponent<RectTransform>();
            bcRect.anchorMin = new Vector2(0f, 1f);
            bcRect.anchorMax = new Vector2(1f, 1f);
            bcRect.pivot = new Vector2(0.5f, 1f);
            bcRect.anchoredPosition = new Vector2(0f, -254f);
            bcRect.sizeDelta = new Vector2(-32f, 54f);

            Image bcImg = bmiCardGO.GetComponent<Image>();
            bcImg.color = ModernUITheme.ResolveCardBg;
            ModernUITheme.ApplyCardOutline(bmiCardGO, ModernUITheme.ResolveBorder);

            // BMI Logo Icon
            GameObject bmiIconGO = new GameObject("Icon_Bmi", typeof(RectTransform), typeof(Image));
            bmiIconGO.transform.SetParent(bmiCardGO.transform, false);
            RectTransform biRect = bmiIconGO.GetComponent<RectTransform>();
            biRect.anchorMin = biRect.anchorMax = biRect.pivot = new Vector2(0f, 0.5f);
            biRect.anchoredPosition = new Vector2(20f, 0f);
            biRect.sizeDelta = new Vector2(22f, 22f);
            Image biImg = bmiIconGO.GetComponent<Image>();
            biImg.sprite = LoadBiometricSprite("icon_biometric_bmi");
            biImg.color = ModernUITheme.TextAccentMint;
            biImg.raycastTarget = false;

            GameObject bmiTxtGO = new GameObject("Text_Bmi", typeof(RectTransform), typeof(TextMeshProUGUI));
            bmiTxtGO.transform.SetParent(bmiCardGO.transform, false);
            RectTransform btRect = bmiTxtGO.GetComponent<RectTransform>();
            btRect.anchorMin = Vector2.zero;
            btRect.anchorMax = Vector2.one;
            btRect.offsetMin = new Vector2(38f, 4f);
            btRect.offsetMax = new Vector2(-10f, -4f);
            TextMeshProUGUI btTmp = bmiTxtGO.GetComponent<TextMeshProUGUI>();
            btTmp.fontSize = 11;
            btTmp.alignment = TextAlignmentOptions.Center;
            btTmp.text = "<b>BMI:</b> 22.9 kg/m² (Normal / Healthy)  •  <b>Age:</b> 24 yrs  •  <b>Height:</b> 175 cm";
            controller.biometricsBmiText = btTmp;

            // Section 5: Action Row (Cancel, Save)
            GameObject actionRow = new GameObject("Action_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actionRow.transform.SetParent(cardGO.transform, false);
            RectTransform arRect = actionRow.GetComponent<RectTransform>();
            arRect.anchorMin = new Vector2(0f, 0f);
            arRect.anchorMax = new Vector2(1f, 0f);
            arRect.pivot = new Vector2(0.5f, 0f);
            arRect.anchoredPosition = new Vector2(0f, 16f);
            arRect.sizeDelta = new Vector2(-32f, 40f);
            HorizontalLayoutGroup ahlg = actionRow.GetComponent<HorizontalLayoutGroup>();
            ahlg.childControlWidth = true; ahlg.childControlHeight = true;
            ahlg.childForceExpandWidth = false; ahlg.childForceExpandHeight = true;
            ahlg.spacing = 14;

            GameObject cancelGO = CreateButton("Btn_Cancel", "CANCEL", actionRow.transform, Vector2.zero, ModernUITheme.BtnSlateDark);
            LayoutElement cLE = cancelGO.AddComponent<LayoutElement>();
            cLE.preferredWidth = 130f;
            cLE.preferredHeight = 40f;
            cLE.flexibleWidth = 0f;
            TextMeshProUGUI cTmp = cancelGO.GetComponentInChildren<TextMeshProUGUI>();
            if (cTmp != null)
            {
                cTmp.enableWordWrapping = false;
                cTmp.fontSize = 12;
                cTmp.fontStyle = FontStyles.Bold;
                cTmp.alignment = TextAlignmentOptions.Center;
                cTmp.raycastTarget = false;
            }
            controller.heightPopupCancelBtn = cancelGO.GetComponent<Button>();

            GameObject saveGO = CreateButton("Btn_Save", "SAVE & APPLY BIOMETRICS", actionRow.transform, Vector2.zero, ModernUITheme.BtnPlay);
            LayoutElement sLE = saveGO.AddComponent<LayoutElement>();
            sLE.preferredWidth = 280f;
            sLE.preferredHeight = 40f;
            sLE.flexibleWidth = 1f;
            TextMeshProUGUI sTmp = saveGO.GetComponentInChildren<TextMeshProUGUI>();
            if (sTmp != null)
            {
                sTmp.enableWordWrapping = false;
                sTmp.fontSize = 12;
                sTmp.fontStyle = FontStyles.Bold;
                sTmp.alignment = TextAlignmentOptions.Center;
                sTmp.raycastTarget = false;
            }
            ModernUITheme.ApplyButtonOutline(saveGO, ModernUITheme.TextAccentMint);
            controller.heightPopupSaveBtn = saveGO.GetComponent<Button>();

            controller.heightInputPopup = overlayGO;
            overlayGO.SetActive(false);
        }

        private static Sprite LoadBiometricSprite(string iconName)
        {
            return CoachTraineeSplitScreenController.LoadIconSprite(iconName);
        }

        private static void BuildBiometricSection(
            string sectionName,
            string labelText,
            string iconName,
            Color iconColor,
            string inputName,
            string defaultVal,
            string unitText,
            float topY,
            Transform parent,
            out TMP_InputField inputField,
            out Button minus5Btn,
            out Button minus1Btn,
            out Button plus1Btn,
            out Button plus5Btn)
        {
            GameObject secGO = new GameObject(sectionName, typeof(RectTransform));
            secGO.transform.SetParent(parent, false);
            RectTransform sRect = secGO.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(0.5f, 1f);
            sRect.anchoredPosition = new Vector2(0f, topY);
            sRect.sizeDelta = new Vector2(-28f, 58f);

            // Label Row (Icon Logo + Text)
            GameObject lblRowGO = new GameObject("Label_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            lblRowGO.transform.SetParent(secGO.transform, false);
            RectTransform lrRect = lblRowGO.GetComponent<RectTransform>();
            lrRect.anchorMin = new Vector2(0f, 1f);
            lrRect.anchorMax = new Vector2(1f, 1f);
            lrRect.pivot = new Vector2(0f, 1f);
            lrRect.anchoredPosition = new Vector2(0f, 0f);
            lrRect.sizeDelta = new Vector2(0f, 18f);

            HorizontalLayoutGroup lhlg = lblRowGO.GetComponent<HorizontalLayoutGroup>();
            lhlg.childControlWidth = false;
            lhlg.childControlHeight = false;
            lhlg.childForceExpandWidth = false;
            lhlg.childForceExpandHeight = false;
            lhlg.spacing = 7;
            lhlg.childAlignment = TextAnchor.MiddleLeft;

            // Icon Logo
            GameObject iconGO = new GameObject("Icon_Logo", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(lblRowGO.transform, false);
            RectTransform iRect = iconGO.GetComponent<RectTransform>();
            iRect.sizeDelta = new Vector2(16f, 16f);
            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.sprite = LoadBiometricSprite(iconName);
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;

            // Text Label
            GameObject lblGO = new GameObject("Text_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGO.transform.SetParent(lblRowGO.transform, false);
            RectTransform lRect = lblGO.GetComponent<RectTransform>();
            lRect.sizeDelta = new Vector2(300f, 18f);
            TextMeshProUGUI lTmp = lblGO.GetComponent<TextMeshProUGUI>();
            lTmp.text = labelText;
            lTmp.fontSize = 11;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.color = ModernUITheme.TextSecondary;
            lTmp.alignment = TextAlignmentOptions.MidlineLeft;
            lTmp.enableWordWrapping = false;
            lTmp.raycastTarget = false;

            // Row for Input + Unit + Steppers
            GameObject rowGO = new GameObject("Input_Row", typeof(RectTransform));
            rowGO.transform.SetParent(secGO.transform, false);
            RectTransform rRect = rowGO.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0f, 0f);
            rRect.anchorMax = new Vector2(1f, 0f);
            rRect.pivot = new Vector2(0.5f, 0f);
            rRect.anchoredPosition = new Vector2(0f, 2f);
            rRect.sizeDelta = new Vector2(0f, 32f);

            // Input Field
            inputField = CreateInputField(inputName, defaultVal, rowGO.transform, new Vector2(85f, 30f));
            RectTransform ifRect = inputField.GetComponent<RectTransform>();
            ifRect.anchorMin = ifRect.anchorMax = ifRect.pivot = new Vector2(0f, 0.5f);
            ifRect.anchoredPosition = new Vector2(42.5f, 0f);

            // Unit Label
            GameObject unitGO = new GameObject("Text_Unit", typeof(RectTransform), typeof(TextMeshProUGUI));
            unitGO.transform.SetParent(rowGO.transform, false);
            RectTransform uRect = unitGO.GetComponent<RectTransform>();
            uRect.anchorMin = uRect.anchorMax = uRect.pivot = new Vector2(0f, 0.5f);
            uRect.anchoredPosition = new Vector2(105f, 0f);
            uRect.sizeDelta = new Vector2(34f, 30f);
            TextMeshProUGUI uTmp = unitGO.GetComponent<TextMeshProUGUI>();
            uTmp.text = unitText;
            uTmp.fontSize = 13;
            uTmp.fontStyle = FontStyles.Bold;
            uTmp.color = ModernUITheme.TextAccentCyan;
            uTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // Steppers Row
            GameObject stepRow = new GameObject("Stepper_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            stepRow.transform.SetParent(rowGO.transform, false);
            RectTransform srRect = stepRow.GetComponent<RectTransform>();
            srRect.anchorMin = srRect.anchorMax = srRect.pivot = new Vector2(1f, 0.5f);
            srRect.anchoredPosition = new Vector2(0f, 0f);
            srRect.sizeDelta = new Vector2(230f, 26f);

            HorizontalLayoutGroup shlg = stepRow.GetComponent<HorizontalLayoutGroup>();
            shlg.childControlWidth = true; shlg.childControlHeight = true;
            shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;
            shlg.spacing = 6;

            minus5Btn = CreateButton("Btn_Minus5", "-5", stepRow.transform, Vector2.zero, ModernUITheme.ResolveCardBg).GetComponent<Button>();
            minus1Btn = CreateButton("Btn_Minus1", "-1", stepRow.transform, Vector2.zero, ModernUITheme.ResolveCardBg).GetComponent<Button>();
            plus1Btn = CreateButton("Btn_Plus1", "+1", stepRow.transform, Vector2.zero, ModernUITheme.ResolveCardBg).GetComponent<Button>();
            plus5Btn = CreateButton("Btn_Plus5", "+5", stepRow.transform, Vector2.zero, ModernUITheme.ResolveCardBg).GetComponent<Button>();
        }

        private static TMP_InputField CreateInputField(string name, string placeholder, Transform parent, Vector2 size)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGO.transform.SetParent(parent, false);
            RectTransform rect = inputGO.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            Image img = inputGO.GetComponent<Image>();
            img.color = ModernUITheme.InputBg;
            ModernUITheme.ApplyCardOutline(inputGO, ModernUITheme.InputBorder);

            TMP_InputField tmpInput = inputGO.GetComponent<TMP_InputField>();

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(inputGO.transform, false);
            RectTransform tr = textGO.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(8, 0); tr.offsetMax = new Vector2(-8, 0);
            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = "";
            tmp.fontSize = 16;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmpInput.textComponent = tmp;

            GameObject phGO = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            phGO.transform.SetParent(inputGO.transform, false);
            RectTransform phr = phGO.GetComponent<RectTransform>();
            phr.anchorMin = Vector2.zero; phr.anchorMax = Vector2.one;
            phr.offsetMin = new Vector2(8, 0); phr.offsetMax = new Vector2(-8, 0);
            TextMeshProUGUI phTmp = phGO.GetComponent<TextMeshProUGUI>();
            phTmp.text = placeholder;
            phTmp.fontSize = 16;
            phTmp.color = ModernUITheme.TextMuted;
            phTmp.alignment = TextAlignmentOptions.Center;
            tmpInput.placeholder = phTmp;

            return tmpInput;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes)
            {
                if (s.path == scenePath)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[CoachTraineeSplitScreenBuilder] Added '{scenePath}' to EditorBuildSettings.");
        }

        #endregion
    }
}
