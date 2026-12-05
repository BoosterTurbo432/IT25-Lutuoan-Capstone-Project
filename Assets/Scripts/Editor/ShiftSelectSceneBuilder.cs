#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using CookingSystem.Core.Responsive;
using CookingSystem.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace CookingSystem.EditorTools
{
    /// <summary>
    /// Idempotent Editor builder that generates:
    /// 1. Assets/Resources/ShiftProgressionCatalog.asset (ScriptableObject with Breakfast, Lunch, Dinner & 12 dishes)
    /// 2. Clean temporary placeholder lock/check/card icons under Assets/GeneratedCarinderia/ProgressionPlaceholders/
    /// 3. Assets/Scenes/ShiftSelectScene.unity with modular placeholder UI panels for Select Time of Day + Sequential Dish Prep
    /// 4. Registers ShiftSelectScene.unity in ProjectSettings/EditorBuildSettings.asset
    /// </summary>
    [InitializeOnLoad]
    public static class ShiftSelectSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/ShiftSelectScene.unity";
        public const string CatalogAssetPath = "Assets/Resources/ShiftProgressionCatalog.asset";
        private const string PlaceholderSpriteFolder = "Assets/GeneratedCarinderia/ProgressionPlaceholders";
        private const string LockSpritePath = PlaceholderSpriteFolder + "/UI_Placeholder_Lock.png";
        private const string CheckSpritePath = PlaceholderSpriteFolder + "/UI_Placeholder_Check.png";
        private const string DishPlaceholderSpritePath = PlaceholderSpriteFolder + "/UI_Placeholder_DishFrame.png";
        private const string FontPath = "Assets/Fonts/Stay With Me SDF.asset";
        private const string BodyFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static TMP_FontAsset cachedFont;
        private static TMP_FontAsset bodyFont;
        private static Sprite lockSprite;
        private static Sprite checkSprite;
        private static Sprite dishFrameSprite;
        private static Sprite starFilledSprite;
        private static Sprite starEmptySprite;
        private static Sprite cozyHeaderSprite;
        private static Sprite cozyWoodCardSprite;
        private static Sprite cozyButtonSprite;
        private static Sprite cozyButtonPressedSprite;
        private static Sprite wallBackdropSprite;
        private static Sprite woodTableSprite;
        private static Sprite breakfastPreviewSprite;
        private static Sprite lunchPreviewSprite;
        private static Sprite dinnerPreviewSprite;

        static ShiftSelectSceneBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfMissing;
        }

        private static void AutoBuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            bool needsCatalog = !File.Exists(CatalogAssetPath);
            bool needsScene = !File.Exists(ScenePath);
            if (!needsCatalog && !needsScene) return;

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.isDirty)
            {
                Debug.Log("[ShiftSelectSceneBuilder] Active scene has unsaved changes. Save and run Tools > Progression > Build Shift Select Scene & Catalog.");
                return;
            }

            string previousScenePath = activeScene.IsValid() ? activeScene.path : string.Empty;
            BuildAllSilent();

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath) && previousScenePath != ScenePath)
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[ShiftSelectSceneBuilder] Auto-generated ShiftProgressionCatalog.asset and ShiftSelectScene.unity and registered it in Build Settings.");
        }

        [MenuItem("Tools/Progression/Build Shift Select Scene & Catalog")]
        public static void BuildAllFromMenu()
        {
            BuildAllSilent();
            Debug.Log("[ShiftSelectSceneBuilder] Built ShiftProgressionCatalog.asset, ShiftSelectScene.unity, and updated Build Settings.");
        }

        public static void BuildAllSilent()
        {
            EnsureCatalogAsset();
            EnsurePlaceholderSprites();
            BuildScene();
            RegisterSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        public static ShiftProgressionCatalog EnsureCatalogAsset()
        {
            if (!Directory.Exists("Assets/Resources"))
            {
                Directory.CreateDirectory("Assets/Resources");
            }

            ShiftProgressionCatalog catalog = AssetDatabase.LoadAssetAtPath<ShiftProgressionCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ShiftProgressionCatalog>();
                catalog.PopulateDefaults();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }
            else if (catalog.Shifts == null || catalog.Shifts.Count == 0)
            {
                catalog.PopulateDefaults();
                EditorUtility.SetDirty(catalog);
            }

            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static void EnsurePlaceholderSprites()
        {
            SpriteSheetAssetConfigurator.EnsureAllSpriteSheetsAndPortraitsReady();
            CarinderiaAssetGenerator.EnsureAllGeneratedAssets();

            if (!Directory.Exists(PlaceholderSpriteFolder))
            {
                Directory.CreateDirectory(PlaceholderSpriteFolder);
            }

            GenerateLockIconTexture(LockSpritePath);
            GenerateCheckIconTexture(CheckSpritePath);
            GenerateDishPlaceholderTexture(DishPlaceholderSpritePath);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            lockSprite = ConfigureAsSprite(LockSpritePath);
            checkSprite = ConfigureAsSprite(CheckSpritePath);
            dishFrameSprite = ConfigureAsSprite(DishPlaceholderSpritePath);
            cachedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath) ?? cachedFont;

            starFilledSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2D Kitchen/Generated/UI_StarFilled.png");
            starEmptySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2D Kitchen/Generated/UI_StarEmpty.png");
            cozyHeaderSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer1.png");
            cozyWoodCardSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer3.png");
            cozyButtonSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/SquareButton1_wood.png");
            cozyButtonPressedSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/IsPressed/SquarePressedButton1_wood.png");
            wallBackdropSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2D Kitchen/Generated/Carinderia_WallBackdrop.png");
            woodTableSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2D Kitchen/Generated/Carinderia_WoodenTable.png");
            breakfastPreviewSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Dishes/Breakfast (Sinangag, Sarciadong Itlog, Longganisa).png", "_2");
            lunchPreviewSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Dishes/Lunch (Kanin, Pancit Guisado, Lumpiang Shanghai).png", "_2");
            dinnerPreviewSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Dishes/Dinner (Kanin, Adobo, Bicol Express, Sinigang).png", "_4");
        }

        private static Sprite ConfigureAsSprite(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera
            GameObject camGo = new GameObject("Main Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.08f, 0.06f, 1f);
            cam.orthographic = true;
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();

            // EventSystem
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif

            // Root Canvas (Adaptive PC + Mobile Scaling via ScreenMatchMode.Expand)
            GameObject canvasGo = new GameObject("ShiftSelectCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Warm Carinderia Wall + Wood Table Backdrop
            GameObject bg = CreatePanel("Background_Placeholder", canvasGo.transform, wallBackdropSprite != null ? new Color(0.88f, 0.84f, 0.78f, 1f) : new Color(0.14f, 0.10f, 0.08f, 1f));
            StretchFull(bg.GetComponent<RectTransform>());
            if (wallBackdropSprite != null) bg.GetComponent<Image>().sprite = wallBackdropSprite;

            if (woodTableSprite != null)
            {
                GameObject tableBg = CreatePanel("WoodCounterBackdrop", canvasGo.transform, Color.white);
                RectTransform tRt = tableBg.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0f);
                tRt.anchorMax = new Vector2(1f, 0.42f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                tableBg.GetComponent<Image>().sprite = woodTableSprite;
                tableBg.GetComponent<Image>().raycastTarget = false;
            }

            // Persistent Progression Manager in scene (also auto-bootstrapped if entering from Main Menu)
            GameObject progGo = new GameObject("GameProgressionManager");
            GameProgressionManager progMgr = progGo.AddComponent<GameProgressionManager>();
            SerializedObject progSo = new SerializedObject(progMgr);
            progSo.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ShiftProgressionCatalog>(CatalogAssetPath);
            progSo.ApplyModifiedPropertiesWithoutUndo();

            // UI Controller
            ShiftProgressionUIController controller = canvasGo.AddComponent<ShiftProgressionUIController>();
            SerializedObject ctrlSo = new SerializedObject(controller);

            // Safe-Area Root so phone notches & gesture bars never clip Shift Select UI
            GameObject safeRootGo = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safeRootGo.transform.SetParent(canvasGo.transform, false);
            StretchFull(safeRootGo.GetComponent<RectTransform>());
            safeRootGo.AddComponent<SafeAreaFitter>();
            Transform uiRoot = safeRootGo.transform;

            // =========================================================
            // PANEL A: SELECT TIME OF DAY
            // =========================================================
            GameObject timePanel = CreatePanel("Panel_SelectTimeOfDay", uiRoot, new Color(0f, 0f, 0f, 0f));
            StretchFull(timePanel.GetComponent<RectTransform>());
            ctrlSo.FindProperty("timeOfDayPanelRoot").objectReferenceValue = timePanel;

            // Header Bar (CozyUI Wooden Banner)
            GameObject todHeader = CreateCozyPanel("HeaderBar", timePanel.transform, cozyWoodCardSprite, Color.white, 0.48f);
            SetAnchoredBox(todHeader.GetComponent<RectTransform>(), new Vector2(0f, 456f), new Vector2(1800f, 122f));

            TMP_Text todTitle = CreateAutoText("TitleText", todHeader.transform, "Select Shift to start Preppin & Cooking", 40f, 22f, FontStyles.Bold, new Color(1f, 0.93f, 0.78f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(todTitle.rectTransform, new Vector2(-40f, 18f), new Vector2(940f, 52f));

            TMP_Text overallProgress = CreateAutoText("OverallProgressText", todHeader.transform, "Daily Progress: 0/3 Shifts  •  Stars: 0/9★  •  Skill Points: 0 SP", 23f, 13f, FontStyles.Bold, new Color(0.98f, 0.84f, 0.40f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(overallProgress.rectTransform, new Vector2(-40f, -30f), new Vector2(960f, 36f));
            ctrlSo.FindProperty("overallProgressText").objectReferenceValue = overallProgress;

            Button backMainBtn = CreateButton("BackToMainMenuButton", todHeader.transform, "<- Main Menu", new Vector2(-745f, 0f), new Vector2(220f, 64f), new Color(0.64f, 0.46f, 0.34f, 1f), out _);
            ctrlSo.FindProperty("backToMainMenuButton").objectReferenceValue = backMainBtn;

            Button upgradeShopBtn = CreateButton("UpgradeShopButton", todHeader.transform, "Upgrade Shop", new Vector2(540f, 0f), new Vector2(250f, 66f), new Color(0.90f, 0.68f, 0.22f, 1f), out TMP_Text shopBtnLbl);
            ctrlSo.FindProperty("upgradeShopButton").objectReferenceValue = upgradeShopBtn;
            ctrlSo.FindProperty("upgradeShopButtonLabel").objectReferenceValue = shopBtnLbl;

            Button resetBtn = CreateButton("ResetProgressButton", todHeader.transform, "Reset Progress", new Vector2(775f, 0f), new Vector2(195f, 64f), new Color(0.76f, 0.32f, 0.28f, 1f), out _);
            ctrlSo.FindProperty("resetProgressButton").objectReferenceValue = resetBtn;
            ctrlSo.FindProperty("starFilledSprite").objectReferenceValue = starFilledSprite;
            ctrlSo.FindProperty("starEmptySprite").objectReferenceValue = starEmptySprite;

            // 3 Shift Cards Row
            GameObject shiftsRow = new GameObject("ShiftCardsRow", typeof(RectTransform));
            shiftsRow.transform.SetParent(timePanel.transform, false);
            SetAnchoredBox(shiftsRow.GetComponent<RectTransform>(), new Vector2(0f, 20f), new Vector2(1780f, 680f));
            HorizontalLayoutGroup shiftHlg = shiftsRow.AddComponent<HorizontalLayoutGroup>();
            shiftHlg.spacing = 36f;
            shiftHlg.childAlignment = TextAnchor.MiddleCenter;
            shiftHlg.childControlWidth = true;
            shiftHlg.childControlHeight = true;
            shiftHlg.childForceExpandWidth = true;
            shiftHlg.childForceExpandHeight = true;

            SerializedProperty shiftCardsProp = ctrlSo.FindProperty("shiftCards");
            shiftCardsProp.arraySize = 3;

            TimeOfDay[] shiftOrder = { TimeOfDay.Breakfast, TimeOfDay.Lunch, TimeOfDay.Dinner };
            string[] defaultTitles = { "Breakfast", "Lunch", "Dinner" };
            Color[] defaultAccents =
            {
                new Color(0.96f, 0.68f, 0.24f, 1f),
                new Color(0.24f, 0.76f, 0.46f, 1f),
                new Color(0.42f, 0.48f, 0.92f, 1f)
            };

            for (int i = 0; i < 3; i++)
            {
                BuildShiftCard(shiftsRow.transform, shiftOrder[i], defaultTitles[i], defaultAccents[i], shiftCardsProp.GetArrayElementAtIndex(i));
            }

            // Footer Hint Banner + Demo Unlock Toggle
            GameObject todFooter = CreateCozyPanel("FooterFeedbackBanner", timePanel.transform, cozyWoodCardSprite, Color.white, 0.48f);
            SetAnchoredBox(todFooter.GetComponent<RectTransform>(), new Vector2(0f, -430f), new Vector2(1800f, 94f));
            TMP_Text todFeedback = CreateAutoText("FeedbackText", todFooter.transform, "Select a shift: 3m Kitchen Mode -> Serve 24 Dishes in Serving Mode to earn 1-3 Stars & Skill Points!", 23f, 14f, FontStyles.Normal, new Color(0.96f, 0.92f, 0.84f, 1f), TextAlignmentOptions.Left);
            SetAnchoredBox(todFeedback.rectTransform, new Vector2(-240f, 0f), new Vector2(1220f, 64f));
            ctrlSo.FindProperty("timeOfDayFeedbackText").objectReferenceValue = todFeedback;

            Button karinderyaBtn = CreateButton("UnlockAllDemoButton", todFooter.transform, "Unlock All Shifts (Demo)", new Vector2(645f, 0f), new Vector2(400f, 64f), new Color(0.32f, 0.64f, 0.90f, 1f), out _);
            ctrlSo.FindProperty("karinderyaTwoPhaseModeButton").objectReferenceValue = karinderyaBtn;

            // =========================================================
            // PANEL B: SEQUENTIAL DISH PREP (COOKING MAMA-STYLE PHASE)
            // =========================================================
            GameObject prepPanel = CreatePanel("Panel_SequentialDishPrep", uiRoot, new Color(0f, 0f, 0f, 0f));
            StretchFull(prepPanel.GetComponent<RectTransform>());
            ctrlSo.FindProperty("dishPrepPanelRoot").objectReferenceValue = prepPanel;

            // Prep Header
            GameObject prepHeader = CreatePanel("PrepHeaderBar", prepPanel.transform, new Color(0.21f, 0.14f, 0.10f, 0.96f));
            SetAnchoredBox(prepHeader.GetComponent<RectTransform>(), new Vector2(0f, 456f), new Vector2(1780f, 124f));

            Button backToTodBtn = CreateButton("BackToTimeOfDayButton", prepHeader.transform, "<- Shifts", new Vector2(-765f, 0f), new Vector2(200f, 64f), new Color(0.38f, 0.25f, 0.18f, 1f), out _);
            ctrlSo.FindProperty("backToTimeOfDayButton").objectReferenceValue = backToTodBtn;

            TMP_Text prepTitle = CreateAutoText("PrepShiftTitleText", prepHeader.transform, "Breakfast Shift — Sequential Dish Preparation", 38f, 20f, FontStyles.Bold, new Color(1f, 0.93f, 0.78f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(prepTitle.rectTransform, new Vector2(-60f, 20f), new Vector2(1100f, 48f));
            ctrlSo.FindProperty("prepShiftTitleText").objectReferenceValue = prepTitle;

            TMP_Text prepSub = CreateAutoText("PrepShiftSubtitleText", prepHeader.transform, "Prepare each dish in order (1 -> 4) to unlock START SERVING.", 22f, 13f, FontStyles.Normal, new Color(0.88f, 0.84f, 0.76f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(prepSub.rectTransform, new Vector2(-60f, -28f), new Vector2(1100f, 36f));
            ctrlSo.FindProperty("prepShiftSubtitleText").objectReferenceValue = prepSub;

            // Prep Progress Bar (right side of header)
            GameObject progWrap = CreatePanel("PrepProgressWrapper", prepHeader.transform, new Color(0.11f, 0.08f, 0.06f, 0.95f));
            SetAnchoredBox(progWrap.GetComponent<RectTransform>(), new Vector2(690f, 0f), new Vector2(340f, 76f));

            TMP_Text progLbl = CreateAutoText("PrepProgressLabel", progWrap.transform, "Prepared: 0 / 4", 22f, 13f, FontStyles.Bold, new Color(0.98f, 0.82f, 0.36f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(progLbl.rectTransform, new Vector2(0f, 18f), new Vector2(310f, 28f));
            ctrlSo.FindProperty("prepProgressLabelText").objectReferenceValue = progLbl;

            GameObject barBg = CreatePanel("ProgressBarTrack", progWrap.transform, new Color(0.24f, 0.20f, 0.18f, 1f));
            SetAnchoredBox(barBg.GetComponent<RectTransform>(), new Vector2(0f, -16f), new Vector2(296f, 20f));
            GameObject barFillGo = CreatePanel("ProgressBarFill", barBg.transform, new Color(0.22f, 0.80f, 0.45f, 1f));
            StretchFull(barFillGo.GetComponent<RectTransform>());
            Image barFillImg = barFillGo.GetComponent<Image>();
            barFillImg.sprite = dishFrameSprite;
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillAmount = 0f;
            ctrlSo.FindProperty("prepProgressBarFill").objectReferenceValue = barFillImg;

            // 4 Sequential Prep Station Cards Row
            GameObject stationsRow = new GameObject("PrepStationsRow", typeof(RectTransform));
            stationsRow.transform.SetParent(prepPanel.transform, false);
            SetAnchoredBox(stationsRow.GetComponent<RectTransform>(), new Vector2(0f, 44f), new Vector2(1780f, 590f));
            HorizontalLayoutGroup stHlg = stationsRow.AddComponent<HorizontalLayoutGroup>();
            stHlg.spacing = 26f;
            stHlg.childAlignment = TextAnchor.MiddleCenter;
            stHlg.childControlWidth = true;
            stHlg.childControlHeight = true;
            stHlg.childForceExpandWidth = true;
            stHlg.childForceExpandHeight = true;

            SerializedProperty stationsProp = ctrlSo.FindProperty("prepStationCards");
            stationsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                BuildPrepStationCard(stationsRow.transform, i, stationsProp.GetArrayElementAtIndex(i));
            }

            // Bottom Footer: START SERVING Button (Gated until 4/4)
            GameObject prepFooter = CreatePanel("StartServingFooter", prepPanel.transform, new Color(0.18f, 0.13f, 0.10f, 0.96f));
            SetAnchoredBox(prepFooter.GetComponent<RectTransform>(), new Vector2(0f, -402f), new Vector2(1780f, 152f));

            Button startServingBtn = CreateButton("StartServingButton", prepFooter.transform, "START SERVING (LOCKED 0/4)", new Vector2(0f, 18f), new Vector2(640f, 78f), new Color(0.32f, 0.32f, 0.34f, 0.9f), out TMP_Text startServingLabel);
            ctrlSo.FindProperty("startServingButton").objectReferenceValue = startServingBtn;
            ctrlSo.FindProperty("startServingButtonImage").objectReferenceValue = startServingBtn.GetComponent<Image>();
            ctrlSo.FindProperty("startServingButtonLabel").objectReferenceValue = startServingLabel;

            GameObject startLockGo = CreateIcon("StartServingLockIcon", startServingBtn.transform, lockSprite, new Vector2(-278f, 0f), new Vector2(44f, 44f), new Color(1f, 0.85f, 0.40f, 1f));
            ctrlSo.FindProperty("startServingLockIcon").objectReferenceValue = startLockGo;

            TMP_Text servingHint = CreateAutoText("StartServingHintText", prepFooter.transform, "Complete all 4 prep tasks above to unlock serving.", 22f, 13f, FontStyles.Normal, new Color(0.88f, 0.85f, 0.78f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(servingHint.rectTransform, new Vector2(0f, -44f), new Vector2(1400f, 36f));
            ctrlSo.FindProperty("startServingHintText").objectReferenceValue = servingHint;

            prepPanel.SetActive(false);

            // =========================================================
            // PANEL C: PLACEHOLDER PREP MINIGAME MODAL
            // =========================================================
            GameObject modalBackdrop = CreatePanel("Modal_PlaceholderPrepStation", uiRoot, new Color(0f, 0f, 0f, 0.74f));
            StretchFull(modalBackdrop.GetComponent<RectTransform>());
            ctrlSo.FindProperty("prepMinigameModalRoot").objectReferenceValue = modalBackdrop;

            GameObject modalCard = CreatePanel("PrepModalCard", modalBackdrop.transform, new Color(0.18f, 0.14f, 0.11f, 0.99f));
            SetAnchoredBox(modalCard.GetComponent<RectTransform>(), Vector2.zero, new Vector2(920f, 640f));

            TMP_Text modalTitle = CreateAutoText("ModalDishTitle", modalCard.transform, "Prepare Dish", 40f, 22f, FontStyles.Bold, new Color(1f, 0.90f, 0.56f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(modalTitle.rectTransform, new Vector2(0f, 250f), new Vector2(840f, 56f));
            ctrlSo.FindProperty("modalDishTitleText").objectReferenceValue = modalTitle;

            TMP_Text modalSub = CreateAutoText("ModalStepSubtitle", modalCard.transform, "Breakfast • Station 1/4", 24f, 14f, FontStyles.Normal, new Color(0.84f, 0.82f, 0.78f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(modalSub.rectTransform, new Vector2(0f, 198f), new Vector2(840f, 36f));
            ctrlSo.FindProperty("modalStepSubtitleText").objectReferenceValue = modalSub;

            // Placeholder Work Area Box
            GameObject workArea = CreatePanel("PlaceholderMinigameArea", modalCard.transform, new Color(0.12f, 0.09f, 0.07f, 0.95f));
            SetAnchoredBox(workArea.GetComponent<RectTransform>(), new Vector2(0f, 30f), new Vector2(820f, 240f));

            TMP_Text modalInst = CreateAutoText("ModalInstructions", workArea.transform, "Prep instructions appear here.", 24f, 14f, FontStyles.Normal, new Color(0.96f, 0.93f, 0.88f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(modalInst.rectTransform, new Vector2(0f, 36f), new Vector2(760f, 120f));
            ctrlSo.FindProperty("modalInstructionsText").objectReferenceValue = modalInst;

            GameObject modalTrack = CreatePanel("ModalProgressTrack", workArea.transform, new Color(0.26f, 0.22f, 0.19f, 1f));
            SetAnchoredBox(modalTrack.GetComponent<RectTransform>(), new Vector2(0f, -54f), new Vector2(680f, 28f));
            GameObject modalFillGo = CreatePanel("ModalProgressFill", modalTrack.transform, new Color(0.96f, 0.72f, 0.22f, 1f));
            StretchFull(modalFillGo.GetComponent<RectTransform>());
            Image modalFillImg = modalFillGo.GetComponent<Image>();
            modalFillImg.sprite = dishFrameSprite;
            modalFillImg.type = Image.Type.Filled;
            modalFillImg.fillMethod = Image.FillMethod.Horizontal;
            modalFillImg.fillAmount = 0f;
            ctrlSo.FindProperty("modalPrepProgressFill").objectReferenceValue = modalFillImg;

            TMP_Text modalProgText = CreateAutoText("ModalProgressText", workArea.transform, "Prep Steps: 0 / 3", 22f, 13f, FontStyles.Bold, new Color(1f, 0.94f, 0.76f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(modalProgText.rectTransform, new Vector2(0f, -92f), new Vector2(680f, 30f));
            ctrlSo.FindProperty("modalPrepProgressText").objectReferenceValue = modalProgText;

            Button tapPrepBtn = CreateButton("TapToPrepButton", modalCard.transform, "Tap to Prep (0/3)", new Vector2(0f, -150f), new Vector2(520f, 76f), new Color(0.88f, 0.48f, 0.16f, 1f), out TMP_Text tapPrepLbl);
            ctrlSo.FindProperty("modalTapPrepButton").objectReferenceValue = tapPrepBtn;
            ctrlSo.FindProperty("modalTapPrepButtonLabel").objectReferenceValue = tapPrepLbl;

            Button quickBtn = CreateButton("QuickCompleteButton", modalCard.transform, "Complete Prep (Quick)", new Vector2(180f, -248f), new Vector2(320f, 58f), new Color(0.18f, 0.62f, 0.34f, 1f), out _);
            ctrlSo.FindProperty("modalQuickCompleteButton").objectReferenceValue = quickBtn;

            Button cancelBtn = CreateButton("CancelPrepButton", modalCard.transform, "Cancel", new Vector2(-180f, -248f), new Vector2(280f, 58f), new Color(0.36f, 0.28f, 0.24f, 1f), out _);
            ctrlSo.FindProperty("modalCancelButton").objectReferenceValue = cancelBtn;

            modalBackdrop.SetActive(false);

            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void BuildShiftCard(Transform parent, TimeOfDay shift, string title, Color accent, SerializedProperty prop)
        {
            GameObject cardGo = CreateCozyPanel($"ShiftCard_{shift}", parent, cozyWoodCardSprite, new Color(0.92f, 0.88f, 0.84f, 1f), 0.50f);
            Button cardBtn = cardGo.AddComponent<Button>();
            cardBtn.targetGraphic = cardGo.GetComponent<Image>();

            // Top Accent Banner
            GameObject strip = CreatePanel("AccentStrip", cardGo.transform, accent);
            RectTransform stripRt = strip.GetComponent<RectTransform>();
            stripRt.anchorMin = new Vector2(0.06f, 0.95f);
            stripRt.anchorMax = new Vector2(0.94f, 0.975f);
            stripRt.offsetMin = Vector2.zero;
            stripRt.offsetMax = Vector2.zero;

            // Real 2D Kitchen Shift Combo Dish Art Box
            Sprite shiftArt = shift switch
            {
                TimeOfDay.Lunch => lunchPreviewSprite,
                TimeOfDay.Dinner => dinnerPreviewSprite,
                _ => breakfastPreviewSprite
            };
            GameObject iconBox = CreateCozyPanel("PlaceholderArtBox", cardGo.transform, cozyHeaderSprite, Color.white, 0.50f);
            SetAnchoredBox(iconBox.GetComponent<RectTransform>(), new Vector2(0f, 178f), new Vector2(260f, 174f));
            GameObject iconGo = CreateIcon("ArtIcon", iconBox.transform, shiftArt != null ? shiftArt : dishFrameSprite, Vector2.zero, new Vector2(204f, 134f), shiftArt != null ? Color.white : accent);

            // 3 Best Star Icons Row
            SerializedProperty starsProp = prop.FindPropertyRelative("bestStarImages");
            starsProp.arraySize = 3;
            for (int s = 0; s < 3; s++)
            {
                GameObject starGo = CreateIcon($"BestStar_{s + 1}", cardGo.transform, starEmptySprite, new Vector2((s - 1) * 58f, 64f), new Vector2(46f, 46f), new Color(0.6f, 0.6f, 0.6f, 0.6f));
                starsProp.GetArrayElementAtIndex(s).objectReferenceValue = starGo.GetComponent<Image>();
            }

            TMP_Text titleTxt = CreateAutoText("ShiftTitleText", cardGo.transform, title, 38f, 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetAnchoredBox(titleTxt.rectTransform, new Vector2(0f, 6f), new Vector2(500f, 48f));

            TMP_Text subTxt = CreateAutoText("ShiftSubtitleText", cardGo.transform, "Phase 1: 3m Kitchen -> Phase 2: 24-Dish Serving", 21f, 12f, FontStyles.Normal, new Color(0.95f, 0.88f, 0.72f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(subTxt.rectTransform, new Vector2(0f, -38f), new Vector2(490f, 34f));

            TMP_Text menuTxt = CreateAutoText("MenuPreviewText", cardGo.transform, "Dish 1 • Dish 2 • Dish 3 • Dish 4", 20f, 12f, FontStyles.Normal, new Color(0.86f, 0.88f, 0.92f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(menuTxt.rectTransform, new Vector2(0f, -104f), new Vector2(480f, 78f));

            TMP_Text statusTxt = CreateAutoText("StatusBadgeText", cardGo.transform, "UNLOCKED", 21f, 12f, FontStyles.Bold, new Color(0.98f, 0.84f, 0.34f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(statusTxt.rectTransform, new Vector2(0f, -174f), new Vector2(470f, 36f));

            GameObject ctaPill = CreateCozyPanel("ActionPill", cardGo.transform, cozyButtonSprite, new Color(0.92f, 0.58f, 0.22f, 1f), 0.55f);
            SetAnchoredBox(ctaPill.GetComponent<RectTransform>(), new Vector2(0f, -246f), new Vector2(360f, 66f));
            TMP_Text ctaLbl = CreateAutoText("ButtonLabel", ctaPill.transform, "SELECT SHIFT", 25f, 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(ctaLbl.rectTransform);

            // Completed Badge (top-right)
            GameObject doneBadge = CreatePanel("CompletedBadge", cardGo.transform, new Color(0.14f, 0.64f, 0.32f, 0.96f));
            SetAnchoredBox(doneBadge.GetComponent<RectTransform>(), new Vector2(180f, 280f), new Vector2(150f, 44f));
            CreateIcon("CheckIcon", doneBadge.transform, checkSprite, new Vector2(-48f, 0f), new Vector2(28f, 28f), Color.white);
            TMP_Text doneLbl = CreateAutoText("DoneText", doneBadge.transform, "CLEARED", 20f, 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetAnchoredBox(doneLbl.rectTransform, new Vector2(16f, 0f), new Vector2(100f, 34f));
            doneBadge.SetActive(false);

            // Lock Overlay
            GameObject lockOv = CreatePanel("LockOverlay", cardGo.transform, new Color(0.06f, 0.06f, 0.08f, 0.78f));
            StretchFull(lockOv.GetComponent<RectTransform>());
            CreateIcon("LockIcon", lockOv.transform, lockSprite, new Vector2(0f, 48f), new Vector2(96f, 96f), new Color(0.95f, 0.78f, 0.30f, 1f));
            TMP_Text lockReason = CreateAutoText("LockReasonText", lockOv.transform, "Complete previous shift to unlock", 24f, 14f, FontStyles.Bold, new Color(0.95f, 0.90f, 0.80f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(lockReason.rectTransform, new Vector2(0f, -48f), new Vector2(460f, 76f));
            lockOv.SetActive(false);

            prop.FindPropertyRelative("shift").enumValueIndex = (int)shift;
            prop.FindPropertyRelative("selectButton").objectReferenceValue = cardBtn;
            prop.FindPropertyRelative("cardBackground").objectReferenceValue = cardGo.GetComponent<Image>();
            prop.FindPropertyRelative("accentStrip").objectReferenceValue = strip.GetComponent<Image>();
            prop.FindPropertyRelative("placeholderArtIcon").objectReferenceValue = iconGo.GetComponent<Image>();
            prop.FindPropertyRelative("titleText").objectReferenceValue = titleTxt;
            prop.FindPropertyRelative("subtitleText").objectReferenceValue = subTxt;
            prop.FindPropertyRelative("menuPreviewText").objectReferenceValue = menuTxt;
            prop.FindPropertyRelative("statusBadgeText").objectReferenceValue = statusTxt;
            prop.FindPropertyRelative("buttonLabelText").objectReferenceValue = ctaLbl;
            prop.FindPropertyRelative("lockOverlay").objectReferenceValue = lockOv;
            prop.FindPropertyRelative("lockReasonText").objectReferenceValue = lockReason;
            prop.FindPropertyRelative("completedBadge").objectReferenceValue = doneBadge;
        }

        private static void BuildPrepStationCard(Transform parent, int index, SerializedProperty prop)
        {
            GameObject cardGo = CreatePanel($"PrepStationCard_{index + 1}", parent, new Color(0.20f, 0.16f, 0.13f, 0.96f));
            Button cardBtn = cardGo.AddComponent<Button>();
            cardBtn.targetGraphic = cardGo.GetComponent<Image>();

            TMP_Text stepTxt = CreateAutoText("StepNumberText", cardGo.transform, $"STEP {index + 1}", 22f, 13f, FontStyles.Bold, new Color(0.98f, 0.78f, 0.32f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(stepTxt.rectTransform, new Vector2(0f, 242f), new Vector2(360f, 36f));

            GameObject iconBox = CreatePanel("PlaceholderDishArtBox", cardGo.transform, new Color(0.13f, 0.10f, 0.08f, 0.92f));
            SetAnchoredBox(iconBox.GetComponent<RectTransform>(), new Vector2(0f, 110f), new Vector2(180f, 180f));
            GameObject iconGo = CreateIcon("DishIcon", iconBox.transform, dishFrameSprite, Vector2.zero, new Vector2(130f, 130f), new Color(0.95f, 0.74f, 0.36f, 1f));

            TMP_Text catTxt = CreateAutoText("CategoryBadgeText", cardGo.transform, "MAIN DISH", 18f, 11f, FontStyles.Bold, new Color(0.68f, 0.86f, 0.98f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(catTxt.rectTransform, new Vector2(0f, -10f), new Vector2(360f, 30f));

            TMP_Text dishTxt = CreateAutoText("DishActionTitleText", cardGo.transform, $"Prepare Dish {index + 1}", 28f, 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetAnchoredBox(dishTxt.rectTransform, new Vector2(0f, -72f), new Vector2(380f, 78f));

            TMP_Text statusTxt = CreateAutoText("StatusText", cardGo.transform, "READY — Tap to Start Prep", 20f, 12f, FontStyles.Bold, new Color(0.98f, 0.84f, 0.34f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(statusTxt.rectTransform, new Vector2(0f, -184f), new Vector2(380f, 62f));

            // Completed Checkmark Badge
            GameObject doneBadge = CreatePanel("CompletedBadge", cardGo.transform, new Color(0.14f, 0.68f, 0.34f, 0.96f));
            SetAnchoredBox(doneBadge.GetComponent<RectTransform>(), new Vector2(136f, 242f), new Vector2(118f, 38f));
            CreateIcon("CheckIcon", doneBadge.transform, checkSprite, new Vector2(-36f, 0f), new Vector2(24f, 24f), Color.white);
            TMP_Text doneTxt = CreateAutoText("DoneLabel", doneBadge.transform, "DONE", 18f, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetAnchoredBox(doneTxt.rectTransform, new Vector2(14f, 0f), new Vector2(72f, 28f));
            doneBadge.SetActive(false);

            // Lock Overlay
            GameObject lockOv = CreatePanel("LockOverlay", cardGo.transform, new Color(0.06f, 0.06f, 0.08f, 0.80f));
            StretchFull(lockOv.GetComponent<RectTransform>());
            CreateIcon("LockIcon", lockOv.transform, lockSprite, new Vector2(0f, 38f), new Vector2(78f, 78f), new Color(0.95f, 0.78f, 0.30f, 1f));
            TMP_Text lockHint = CreateAutoText("LockHintText", lockOv.transform, "Finish the previous dish to unlock", 20f, 12f, FontStyles.Bold, new Color(0.94f, 0.90f, 0.82f, 1f), TextAlignmentOptions.Center);
            SetAnchoredBox(lockHint.rectTransform, new Vector2(0f, -44f), new Vector2(350f, 70f));
            lockOv.SetActive(false);

            prop.FindPropertyRelative("stationButton").objectReferenceValue = cardBtn;
            prop.FindPropertyRelative("cardBackground").objectReferenceValue = cardGo.GetComponent<Image>();
            prop.FindPropertyRelative("placeholderDishIcon").objectReferenceValue = iconGo.GetComponent<Image>();
            prop.FindPropertyRelative("stepNumberText").objectReferenceValue = stepTxt;
            prop.FindPropertyRelative("dishActionTitleText").objectReferenceValue = dishTxt;
            prop.FindPropertyRelative("categoryBadgeText").objectReferenceValue = catTxt;
            prop.FindPropertyRelative("statusText").objectReferenceValue = statusTxt;
            prop.FindPropertyRelative("lockOverlay").objectReferenceValue = lockOv;
            prop.FindPropertyRelative("lockHintText").objectReferenceValue = lockHint;
            prop.FindPropertyRelative("completedBadge").objectReferenceValue = doneBadge;
        }

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                // Place ShiftSelectScene cleanly right after mainmenuscene
                int insertIndex = scenes.Count;
                for (int i = 0; i < scenes.Count; i++)
                {
                    if (scenes[i].path.EndsWith("mainmenuscene.unity"))
                    {
                        insertIndex = i + 1;
                        break;
                    }
                }
                scenes.Insert(insertIndex, new EditorBuildSettingsScene(ScenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #region UI Factory Helpers

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            return go;
        }

        private static GameObject CreateCozyPanel(string name, Transform parent, Sprite sprite, Color color, float ppuMultiplier = 0.5f)
        {
            GameObject go = CreatePanel(name, parent, color);
            Image img = go.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.pixelsPerUnitMultiplier = ppuMultiplier;
            }
            return go;
        }

        private static GameObject CreateIcon(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color tint)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchoredBox(go.GetComponent<RectTransform>(), pos, size);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateAutoText(
            string name,
            Transform parent,
            string text,
            float maxSize,
            float minSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();

            bool useDisplayFont = maxSize >= 32f;
            TMP_FontAsset chosenFont = useDisplayFont ? (cachedFont ?? bodyFont) : (bodyFont ?? cachedFont);
            if (chosenFont != null) tmp.font = chosenFont;

            float boostedMax = useDisplayFont ? Mathf.Max(maxSize, 32f) : Mathf.Max(maxSize + 2f, 21f);
            float boostedMin = useDisplayFont
                ? Mathf.Clamp(Mathf.Max(minSize, 20f), 20f, boostedMax)
                : Mathf.Clamp(Mathf.Max(minSize + 3f, 15f), 15f, boostedMax);

            tmp.text = text;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = boostedMax;
            tmp.fontSizeMin = boostedMin;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            out TMP_Text labelOut)
        {
            GameObject go = CreateCozyPanel(name, parent, cozyButtonSprite, bgColor, 0.55f);
            SetAnchoredBox(go.GetComponent<RectTransform>(), pos, size);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            if (cozyButtonPressedSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = btn.spriteState;
                st.pressedSprite = cozyButtonPressedSprite;
                btn.spriteState = st;
            }

            UIButtonHoverEffect fx = go.AddComponent<UIButtonHoverEffect>();
            SerializedObject fxSo = new SerializedObject(fx);
            fxSo.FindProperty("hoverScale").floatValue = 1.04f;
            fxSo.FindProperty("pressedScale").floatValue = 0.96f;
            fxSo.FindProperty("useColorTint").boolValue = false;
            fxSo.FindProperty("animationSpeed").floatValue = 16f;
            fxSo.FindProperty("highlightOnSelect").boolValue = false;
            fxSo.ApplyModifiedPropertiesWithoutUndo();

            labelOut = CreateAutoText("Label", go.transform, label, 25f, 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform lblRt = labelOut.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(14f, 6f);
            lblRt.offsetMax = new Vector2(-14f, -6f);

            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchoredBox(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        #endregion

        #region Procedural Placeholder Icons

        private static void GenerateLockIconTexture(string path)
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color white = Color.white;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    tex.SetPixel(x, y, clear);
                }
            }

            // Lock body (rounded rect lower half)
            for (int y = 18; y <= 70; y++)
            {
                for (int x = 28; x <= 100; x++)
                {
                    tex.SetPixel(x, y, white);
                }
            }

            // Keyhole cutout
            for (int y = 32; y <= 54; y++)
            {
                for (int x = 58; x <= 70; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 48f));
                    if (dist <= 7f || (y < 46 && Mathf.Abs(x - 64) <= 3))
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            // Shackle arch (upper half)
            Vector2 archCenter = new Vector2(64f, 70f);
            for (int y = 70; y <= 112; y++)
            {
                for (int x = 32; x <= 96; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), archCenter);
                    if (d >= 18f && d <= 28f)
                    {
                        tex.SetPixel(x, y, white);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateCheckIconTexture(string path)
        {
            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color white = Color.white;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    tex.SetPixel(x, y, clear);
                }
            }

            Vector2 a = new Vector2(20f, 48f);
            Vector2 b = new Vector2(40f, 26f);
            Vector2 c = new Vector2(78f, 70f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    if (DistanceToSegment(p, a, b) <= 6.5f || DistanceToSegment(p, b, c) <= 6.5f)
                    {
                        tex.SetPixel(x, y, white);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateDishPlaceholderTexture(string path)
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color ring = Color.white;
            Color inner = new Color(1f, 1f, 1f, 0.28f);
            Vector2 center = new Vector2(64f, 64f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d <= 54f && d >= 44f) tex.SetPixel(x, y, ring);
                    else if (d < 44f) tex.SetPixel(x, y, inner);
                    else tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + t * ab);
        }

        #endregion
    }
}
#endif
