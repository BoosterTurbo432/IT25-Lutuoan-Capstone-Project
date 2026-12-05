using System.IO;
using CookingSystem.Core.Responsive;
using CookingSystem.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CookingSystem.EditorTools
{
    /// <summary>
    /// Builds and registers Assets/Scenes/UpgradeShopScene.unity with 3 active upgrades
    /// and 3 locked silhouette preview cards ("Soon in Full Version").
    /// </summary>
    [InitializeOnLoad]
    public static class UpgradeShopSceneBuilder
    {
        public const string UpgradeShopScenePath = "Assets/Scenes/UpgradeShopScene.unity";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string FallbackFontPath = "Assets/Fonts/Stay With Me SDF.asset";

        private static Sprite roundedSprite;
        private static Sprite cozyModalSprite;
        private static Sprite cozyWoodPanelSprite;
        private static Sprite cozyWoodHeaderSprite;
        private static Sprite cozyCardSprite;
        private static Sprite cozyButtonSprite;
        private static Sprite cozyButtonPressedSprite;
        private static Sprite cozyLabelYellowSprite;
        private static Sprite cozyLabelGreenSprite;
        private static Sprite cozyLabelBlueSprite;
        private static Sprite wallBackdropSprite;
        private static Sprite woodTableSprite;
        private static Sprite riceCookerIconSprite;
        private static Sprite sinkWashIconSprite;
        private static Sprite prepBoardSprite;
        private static Sprite hospitalityEmojiSprite;
        private static Sprite coffeeDispenserSprite;
        private static Sprite fiestaTrayIconSprite;
        private static TMP_FontAsset displayFont;
        private static TMP_FontAsset bodyFont;

        static UpgradeShopSceneBuilder()
        {
            EditorApplication.delayCall += EnsureSceneCreated;
        }

        private static void EnsureSceneCreated()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(UpgradeShopScenePath))
            {
                string raw = File.ReadAllText(UpgradeShopScenePath);
                if (raw.Contains("Card_FastRiceCooker") && raw.Contains("Card_ExtraTrayCapacity") && raw.Contains("SafeAreaRoot"))
                {
                    BuildSceneListSetup.AddGameScenes();
                    return;
                }
            }

            CreateUpgradeShopSceneInternal(openAfterSave: false);
        }

        [MenuItem("Tools/Upgrade Shop/Build Upgrade Shop Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            CreateUpgradeShopSceneInternal(openAfterSave: true);
        }

        public static void BuildFromCommandLine()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            bool ok = CreateUpgradeShopSceneInternal(openAfterSave: true);
            AssetDatabase.SaveAssets();
            Debug.Log(ok ? "[UpgradeShopSceneBuilder] BUILD OK" : "[UpgradeShopSceneBuilder] BUILD FAILED");
            if (!ok) EditorApplication.Exit(1);
        }

        public static bool RebuildSilently(bool openAfterSave = false)
        {
            return CreateUpgradeShopSceneInternal(openAfterSave);
        }

        private static bool CreateUpgradeShopSceneInternal(bool openAfterSave)
        {
            CarinderiaAssetGenerator.EnsureAllGeneratedAssets();
            LoadResources();

            Scene prevScene = SceneManager.GetActiveScene();
            string prevScenePath = prevScene.path;
            bool replaceActiveShop = !openAfterSave && prevScenePath == UpgradeShopScenePath;

            Scene shopScene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                (openAfterSave || replaceActiveShop) ? NewSceneMode.Single : NewSceneMode.Additive);

            EnsureCamera(shopScene);
            EnsureEventSystem(shopScene);
            BuildSceneContents(shopScene);

            bool saved = EditorSceneManager.SaveScene(shopScene, UpgradeShopScenePath);
            if (!openAfterSave && !replaceActiveShop && !string.IsNullOrEmpty(prevScenePath) && prevScenePath != UpgradeShopScenePath)
            {
                EditorSceneManager.CloseScene(shopScene, true);
            }

            BuildSceneListSetup.AddGameScenes();
            Debug.Log($"[UpgradeShopSceneBuilder] UpgradeShopScene saved cleanly at {UpgradeShopScenePath}");
            return saved;
        }

        private static void BuildSceneContents(Scene scene)
        {
            GameObject canvasGo = new GameObject("Canvas") { layer = LayerMask.NameToLayer("UI") };
            SceneManager.MoveGameObjectToScene(canvasGo, scene);

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();

            RectTransform canvasRect = (RectTransform)canvasGo.transform;

            // Tiled wall + wooden table background matching Carinderia identity
            RectTransform bgWall = CreateRect("BackgroundWall", canvasRect);
            Stretch(bgWall);
            AddImage(bgWall, Hex("221814"), wallBackdropSprite).raycastTarget = false;

            RectTransform woodFloor = CreateRect("WoodCounterBg", canvasRect);
            woodFloor.anchorMin = new Vector2(0f, 0f);
            woodFloor.anchorMax = new Vector2(1f, 0.68f);
            woodFloor.offsetMin = Vector2.zero;
            woodFloor.offsetMax = Vector2.zero;
            AddImage(woodFloor, Color.white, woodTableSprite).raycastTarget = false;

            // Mobile & Notch Safe-Area Root (backgrounds stay full-bleed behind notches!)
            RectTransform safeAreaRoot = CreateRect("SafeAreaRoot", canvasRect);
            Stretch(safeAreaRoot);
            safeAreaRoot.gameObject.AddComponent<SafeAreaFitter>();

            // Main CozyUI Wooden Panel
            RectTransform mainPanel = CreateRect("UpgradeShopPanel", safeAreaRoot);
            mainPanel.sizeDelta = new Vector2(1820f, 1010f);
            AddImage(mainPanel, Color.white, cozyWoodPanelSprite != null ? cozyWoodPanelSprite : roundedSprite, 0.42f).raycastTarget = false;

            RectTransform innerPanel = CreateRect("InnerSurface", mainPanel);
            Stretch(innerPanel);
            innerPanel.offsetMin = new Vector2(34f, 24f);
            innerPanel.offsetMax = new Vector2(-34f, -24f);
            AddImage(innerPanel, new Color(0.14f, 0.08f, 0.06f, 0.58f), roundedSprite, 0.38f).raycastTarget = false;

            // Header (Generous interior padding so nothing touches wooden frame borders!)
            RectTransform headerBar = CreateRect("HeaderBar", innerPanel);
            headerBar.anchoredPosition = new Vector2(0f, 396f);
            headerBar.sizeDelta = new Vector2(1710f, 158f);
            AddImage(headerBar, Color.white, cozyWoodHeaderSprite != null ? cozyWoodHeaderSprite : roundedSprite, 0.52f).raycastTarget = false;

            CreateAnchoredLabel("ShopTitle", headerBar, new Vector2(0.03f, 0.56f), new Vector2(0.68f, 0.91f),
                "Karinderya Star Upgrade Shop", 48f, FontStyles.Bold, Hex("5A2D14"), TextAlignmentOptions.Left, 28f, useDisplayFont: true);
            TMP_Text subtitleTmp = CreateAnchoredLabel("ShopSubtitle", headerBar, new Vector2(0.03f, 0.32f), new Vector2(0.68f, 0.56f),
                "Top Row: Kitchen Phase Upgrades  •  Bottom Row: Serving Phase Upgrades",
                23f, FontStyles.Bold, Hex("5A2D14"), TextAlignmentOptions.Left, 16f, useDisplayFont: false);
            TMP_Text feedbackTmp = CreateAnchoredLabel("FeedbackBanner", headerBar, new Vector2(0.03f, 0.11f), new Vector2(0.68f, 0.32f),
                "Earn 1–3 Stars per shift (24-Dish Quota) to spend Skill Points here!",
                21f, FontStyles.Bold, Hex("14532D"), TextAlignmentOptions.Left, 15f, useDisplayFont: false);

            RectTransform spPill = CreateRect("SkillPointsPill", headerBar);
            spPill.anchorMin = new Vector2(0.70f, 0.50f);
            spPill.anchorMax = new Vector2(0.97f, 0.90f);
            spPill.offsetMin = Vector2.zero;
            spPill.offsetMax = Vector2.zero;
            AddImage(spPill, Color.white, cozyLabelYellowSprite != null ? cozyLabelYellowSprite : roundedSprite, 0.45f).raycastTarget = false;
            TMP_Text spTmp = CreateAnchoredLabel("SkillPointsText", spPill, Vector2.zero, Vector2.one,
                "Skill Points: 0 SP", 34f, FontStyles.Bold, Hex("4A2508"), TextAlignmentOptions.Center, 20f, useDisplayFont: true);

            RectTransform summaryPill = CreateRect("SaveSummaryPill", headerBar);
            summaryPill.anchorMin = new Vector2(0.70f, 0.13f);
            summaryPill.anchorMax = new Vector2(0.97f, 0.45f);
            summaryPill.offsetMin = Vector2.zero;
            summaryPill.offsetMax = Vector2.zero;
            AddImage(summaryPill, new Color(0.16f, 0.09f, 0.06f, 0.94f), roundedSprite, 0.5f).raycastTarget = false;
            TMP_Text summaryTmp = CreateAnchoredLabel("SaveSummaryText", summaryPill, Vector2.zero, Vector2.one,
                "Stars: 0/9  |  Shifts: 0/3  |  Served: 0", 20f, FontStyles.Bold, Hex("FFF3D6"), TextAlignmentOptions.Center, 14f, useDisplayFont: false);

            // 6 Active Two-Phase Karinderya Upgrade Cards Grid (Row 1 = 3 Kitchen, Row 2 = 3 Serving)
            RectTransform cardsRow = CreateRect("UpgradeCardsRow", innerPanel);
            cardsRow.anchoredPosition = new Vector2(0f, -18f);
            cardsRow.sizeDelta = new Vector2(1710f, 654f);
            GridLayoutGroup grid = cardsRow.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.cellSize = new Vector2(554f, 316f);
            grid.spacing = new Vector2(24f, 22f);
            grid.childAlignment = TextAnchor.MiddleCenter;

            // Row 1: Kitchen Phase Upgrades
            UpgradeCardRefs card1 = BuildUpgradeCard(
                cardsRow,
                "Card_FastRiceCooker",
                KarinderyaUpgradeId.FastRiceCooker,
                "KITCHEN • 1. Turbo Rice Cooker",
                "Cuts safe auto-cook timer & needs only 1 cup Tubig.",
                riceCookerIconSprite,
                cozyLabelYellowSprite,
                Hex("D97706"));

            UpgradeCardRefs card2 = BuildUpgradeCard(
                cardsRow,
                "Card_FastDishwashing",
                KarinderyaUpgradeId.FastDishwashing,
                "KITCHEN • 2. Power Lababo Scrub",
                "Boosts sink dishwashing & rice rinsing speed (+85%).",
                sinkWashIconSprite,
                cozyLabelBlueSprite,
                Hex("0284C7"));

            UpgradeCardRefs card3 = BuildUpgradeCard(
                cardsRow,
                "Card_WidePrepSweetSpot",
                KarinderyaUpgradeId.WidePrepSweetSpot,
                "KITCHEN • 3. Precision Prep Board",
                "Widens Chop/Mix safety zone & slows timing cursor.",
                prepBoardSprite,
                cozyLabelGreenSprite,
                Hex("15803D"));

            // Row 2: Serving Phase Upgrades
            UpgradeCardRefs card4 = BuildUpgradeCard(
                cardsRow,
                "Card_PatienceBuffer",
                KarinderyaUpgradeId.PatienceBuffer,
                "SERVING • 4. Warm Suki Hospitality",
                "Boosts customer patience buffer & drink freeze time.",
                hospitalityEmojiSprite,
                cozyLabelGreenSprite,
                Hex("16A34A"));

            UpgradeCardRefs card5 = BuildUpgradeCard(
                cardsRow,
                "Card_FastDrinkPour",
                KarinderyaUpgradeId.FastDrinkPour,
                "SERVING • 5. Quick-Pour Dispenser",
                "Turbo-pours Kape, Kalamansi & Berry in 0.35s!",
                coffeeDispenserSprite,
                cozyLabelYellowSprite,
                Hex("B45309"));

            UpgradeCardRefs card6 = BuildUpgradeCard(
                cardsRow,
                "Card_ExtraTrayCapacity",
                KarinderyaUpgradeId.ExtraTrayCapacity,
                "SERVING • 6. Large Fiesta Tray",
                "Holds 3 dishes + 2 drinks with Smart Split Serve!",
                fiestaTrayIconSprite,
                cozyLabelBlueSprite,
                Hex("2563EB"));

            // Footer Navigation
            RectTransform footerBar = CreateRect("FooterBar", innerPanel);
            footerBar.anchoredPosition = new Vector2(0f, -422f);
            footerBar.sizeDelta = new Vector2(1710f, 84f);
            HorizontalLayoutGroup footerHlg = footerBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 28f;
            footerHlg.childAlignment = TextAnchor.MiddleCenter;
            footerHlg.childControlWidth = false;
            footerHlg.childControlHeight = false;
            footerHlg.childForceExpandWidth = false;
            footerHlg.childForceExpandHeight = false;

            Button resetBtn = CreateActionButton("ResetUpgradesButton", footerBar, "Reset Build (Refund SP)",
                Vector2.zero, new Vector2(340f, 68f), Hex("9A3412"), 24f);
            Button menuBtn = CreateActionButton("MainMenuButton", footerBar, "Main Menu",
                Vector2.zero, new Vector2(250f, 68f), Hex("7F1D1D"), 25f);
            Button nextBtn = CreateActionButton("NextShiftButton", footerBar, "Select Shift",
                Vector2.zero, new Vector2(470f, 72f), Hex("15803D"), 28f);
            TMP_Text nextBtnLbl = nextBtn.GetComponentInChildren<TMP_Text>();

            // Optional modal kept harmlessly wired
            BuildSoonPopupModal(canvasRect, out GameObject soonRoot, out TMP_Text soonTitle, out TMP_Text soonMessage,
                out Button soonCloseBtn, out Button soonBackdropBtn);

            // Manager Wiring
            UpgradeShopManager manager = canvasGo.AddComponent<UpgradeShopManager>();
            var so = new SerializedObject(manager);
            SetRef(so, "subtitleText", subtitleTmp);
            SetRef(so, "skillPointsText", spTmp);
            SetRef(so, "saveSummaryText", summaryTmp);
            SetRef(so, "feedbackBannerText", feedbackTmp);
            SetRef(so, "soonPopupRoot", soonRoot);
            SetRef(so, "soonPopupTitleText", soonTitle);
            SetRef(so, "soonPopupMessageText", soonMessage);
            SetRef(so, "soonPopupCloseButton", soonCloseBtn);
            SetRef(so, "soonPopupBackdropButton", soonBackdropBtn);
            SetRef(so, "resetUpgradesButton", resetBtn);
            SetRef(so, "mainMenuButton", menuBtn);
            SetRef(so, "nextShiftButton", nextBtn);
            SetRef(so, "nextShiftButtonLabel", nextBtnLbl);
            SetRef(so, "mainPanelRect", mainPanel);
            SetRef(so, "cardsRowRect", cardsRow);
            SetRef(so, "headerBarRect", headerBar);
            SetRef(so, "footerBarRect", footerBar);

            SerializedProperty cardsProp = so.FindProperty("upgradeCards");
            cardsProp.arraySize = 6;
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(0), card1);
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(1), card2);
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(2), card3);
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(3), card4);
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(4), card5);
            AssignCardProperty(cardsProp.GetArrayElementAtIndex(5), card6);

            SerializedProperty lockedProp = so.FindProperty("lockedCards");
            lockedProp.arraySize = 0;

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static UpgradeCardRefs BuildUpgradeCard(
            RectTransform parent,
            string name,
            KarinderyaUpgradeId upgradeId,
            string title,
            string description,
            Sprite iconSprite,
            Sprite bannerSprite,
            Color accentColor)
        {
            RectTransform card = CreateRect(name, parent);
            AddImage(card, Color.white, cozyCardSprite != null ? cozyCardSprite : roundedSprite, 0.55f).raycastTarget = false;

            RectTransform banner = CreateRect("TitleBanner", card);
            banner.anchorMin = new Vector2(0.04f, 0.79f);
            banner.anchorMax = new Vector2(0.96f, 0.95f);
            banner.offsetMin = Vector2.zero;
            banner.offsetMax = Vector2.zero;
            AddImage(banner, bannerSprite != null ? Color.white : accentColor, bannerSprite != null ? bannerSprite : roundedSprite, 0.45f).raycastTarget = false;
            CreateAnchoredLabel("TitleText", banner, Vector2.zero, Vector2.one,
                title, 24f, FontStyles.Bold, bannerSprite != null ? Hex("3B1E08") : Color.white, TextAlignmentOptions.Center, 16f, useDisplayFont: false);

            // Side-by-side Icon Tile (left) + Roomy Readable Description & Stats (right)
            RectTransform iconBox = CreateRect("IconBox", card);
            iconBox.anchorMin = new Vector2(0.05f, 0.37f);
            iconBox.anchorMax = new Vector2(0.31f, 0.76f);
            iconBox.offsetMin = Vector2.zero;
            iconBox.offsetMax = Vector2.zero;
            AddImage(iconBox, Hex("FFF6E5"), roundedSprite, 0.45f).raycastTarget = false;

            if (iconSprite != null)
            {
                RectTransform imgRect = CreateRect("Icon", iconBox);
                Stretch(imgRect);
                imgRect.offsetMin = new Vector2(10f, 10f);
                imgRect.offsetMax = new Vector2(-10f, -10f);
                Image iconImg = AddImage(imgRect, Color.white, iconSprite);
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            CreateAnchoredLabel("DescriptionText", card, new Vector2(0.33f, 0.55f), new Vector2(0.96f, 0.76f),
                description, 22f, FontStyles.Bold, Hex("FFF7E6"), TextAlignmentOptions.Left, 16f, useDisplayFont: false);

            TMP_Text statsTmp = CreateAnchoredLabel("StatsText", card, new Vector2(0.33f, 0.37f), new Vector2(0.96f, 0.55f),
                "Bonus Info", 20f, FontStyles.Bold, Hex("FDE68A"), TextAlignmentOptions.Left, 15f, useDisplayFont: false);

            TMP_Text statusBadgeTmp = CreateAnchoredLabel("StatusBadgeText", card, new Vector2(0.05f, 0.23f), new Vector2(0.95f, 0.35f),
                "AVAILABLE (1 SP)", 20f, FontStyles.Bold, Hex("FDE047"), TextAlignmentOptions.Center, 15f, useDisplayFont: false);

            RectTransform btnHolder = CreateRect("UpgradeBtnHolder", card);
            btnHolder.anchorMin = new Vector2(0.06f, 0.04f);
            btnHolder.anchorMax = new Vector2(0.94f, 0.21f);
            btnHolder.offsetMin = Vector2.zero;
            btnHolder.offsetMax = Vector2.zero;

            Button upgBtn = CreateActionButton("UpgradeButton", btnHolder, "Unlock (1 SP)",
                Vector2.zero, new Vector2(460f, 52f), Hex("16A34A"), 24f);
            Stretch((RectTransform)upgBtn.transform);
            TMP_Text upgBtnLbl = upgBtn.GetComponentInChildren<TMP_Text>();

            return new UpgradeCardRefs
            {
                upgradeId = upgradeId,
                statusBadgeText = statusBadgeTmp,
                statsText = statsTmp,
                upgradeButton = upgBtn,
                upgradeButtonLabel = upgBtnLbl
            };
        }

        private static LockedUpgradeCardRefs BuildLockedSilhouetteCard(
            RectTransform parent,
            string name,
            string title,
            string description,
            Sprite silhouetteSource)
        {
            RectTransform card = CreateRect(name, parent);
            Image cardBg = AddImage(card, new Color(0.10f, 0.08f, 0.08f, 0.96f), roundedSprite, 0.42f);
            cardBg.raycastTarget = true;
            Button cardBtn = card.gameObject.AddComponent<Button>();
            cardBtn.targetGraphic = cardBg;

            RectTransform banner = CreateRect("TitleBanner", card);
            banner.anchorMin = new Vector2(0.05f, 0.84f);
            banner.anchorMax = new Vector2(0.95f, 0.96f);
            banner.offsetMin = Vector2.zero;
            banner.offsetMax = Vector2.zero;
            AddImage(banner, Hex("4B4440"), roundedSprite, 0.5f).raycastTarget = false;
            CreateAnchoredLabel("TitleText", banner, Vector2.zero, Vector2.one,
                title, 20f, FontStyles.Bold, Hex("E5E7EB"), TextAlignmentOptions.Center, 13f);

            // Light muted warm backdrop so the dark charcoal silhouette figure reads clearly (not too dark!)
            RectTransform iconBox = CreateRect("IconBox", card);
            iconBox.anchorMin = new Vector2(0.10f, 0.48f);
            iconBox.anchorMax = new Vector2(0.90f, 0.82f);
            iconBox.offsetMin = Vector2.zero;
            iconBox.offsetMax = Vector2.zero;
            AddImage(iconBox, Hex("CEC2B2"), roundedSprite, 0.45f).raycastTarget = false;

            if (silhouetteSource != null)
            {
                RectTransform imgRect = CreateRect("SilhouetteIcon", iconBox);
                Stretch(imgRect);
                imgRect.offsetMin = new Vector2(14f, 8f);
                imgRect.offsetMax = new Vector2(-14f, -8f);
                // Charcoal silhouette (#242429 at 86% opacity) - visible outline, not pure pitch black
                Image silImg = AddImage(imgRect, new Color(0.14f, 0.14f, 0.16f, 0.86f), silhouetteSource);
                silImg.preserveAspect = true;
                silImg.raycastTarget = false;
            }

            RectTransform lockTag = CreateRect("LockedTag", iconBox);
            lockTag.anchorMin = new Vector2(0.64f, 0.72f);
            lockTag.anchorMax = new Vector2(0.97f, 0.94f);
            lockTag.offsetMin = Vector2.zero;
            lockTag.offsetMax = Vector2.zero;
            AddImage(lockTag, new Color(0.12f, 0.11f, 0.12f, 0.90f), roundedSprite, 0.5f).raycastTarget = false;
            CreateAnchoredLabel("LockTagText", lockTag, Vector2.zero, Vector2.one,
                "LOCKED", 12f, FontStyles.Bold, Hex("FBBF24"), TextAlignmentOptions.Center, 9f);

            CreateAnchoredLabel("DescriptionText", card, new Vector2(0.06f, 0.25f), new Vector2(0.94f, 0.46f),
                description, 15f, FontStyles.Normal, Hex("D6CFC7"), TextAlignmentOptions.Center, 11f);

            RectTransform btnHolder = CreateRect("PreviewBtnHolder", card);
            btnHolder.anchorMin = new Vector2(0.12f, 0.04f);
            btnHolder.anchorMax = new Vector2(0.88f, 0.18f);
            btnHolder.offsetMin = Vector2.zero;
            btnHolder.offsetMax = Vector2.zero;

            Button previewBtn = CreateActionButton("SoonPreviewButton", btnHolder, "Soon in Full Version",
                Vector2.zero, new Vector2(360f, 40f), Hex("475569"), 17f);
            Stretch((RectTransform)previewBtn.transform);

            return new LockedUpgradeCardRefs
            {
                upgradeTitle = title,
                cardButton = cardBtn,
                previewButton = previewBtn
            };
        }

        private static void BuildSoonPopupModal(
            RectTransform canvasRect,
            out GameObject root,
            out TMP_Text titleText,
            out TMP_Text messageText,
            out Button closeButton,
            out Button backdropButton)
        {
            RectTransform overlay = CreateRect("SoonPopupModal", canvasRect);
            Stretch(overlay);
            Image bgImg = AddImage(overlay, new Color(0.03f, 0.03f, 0.04f, 0.78f), null);
            bgImg.raycastTarget = true;
            backdropButton = overlay.gameObject.AddComponent<Button>();
            backdropButton.targetGraphic = bgImg;

            RectTransform card = CreateRect("SoonCard", overlay);
            card.sizeDelta = new Vector2(720f, 360f);
            AddImage(card, Hex("5A2D14"), roundedSprite, 0.35f).raycastTarget = true;

            RectTransform inner = CreateRect("Inner", card);
            Stretch(inner);
            inner.offsetMin = new Vector2(10f, 10f);
            inner.offsetMax = new Vector2(-10f, -10f);
            AddImage(inner, Hex("2B1A10"), roundedSprite, 0.38f).raycastTarget = false;

            titleText = CreateAnchoredLabel("SoonTitleText", inner, new Vector2(0.06f, 0.62f), new Vector2(0.94f, 0.88f),
                "Soon in Full Version", 42f, FontStyles.Bold, Hex("FBBF24"), TextAlignmentOptions.Center, 24f);

            messageText = CreateAnchoredLabel("SoonMessageText", inner, new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.60f),
                "This upgrade is locked in the Showcase Demo.\nComing Soon in Full Version!",
                22f, FontStyles.Normal, Hex("FFF3D6"), TextAlignmentOptions.Center, 14f);

            RectTransform btnRow = CreateRect("CloseBtnHolder", inner);
            btnRow.anchorMin = new Vector2(0.30f, 0.06f);
            btnRow.anchorMax = new Vector2(0.70f, 0.24f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;

            closeButton = CreateActionButton("SoonCloseButton", btnRow, "Got It",
                Vector2.zero, new Vector2(240f, 54f), Hex("16A34A"), 22f);
            Stretch((RectTransform)closeButton.transform);

            root = overlay.gameObject;
            root.SetActive(false);
        }

        private static void AssignCardProperty(SerializedProperty prop, UpgradeCardRefs card)
        {
            prop.FindPropertyRelative("upgradeId").enumValueIndex = (int)card.upgradeId;
            prop.FindPropertyRelative("statusBadgeText").objectReferenceValue = card.statusBadgeText;
            prop.FindPropertyRelative("statsText").objectReferenceValue = card.statsText;
            prop.FindPropertyRelative("upgradeButton").objectReferenceValue = card.upgradeButton;
            prop.FindPropertyRelative("upgradeButtonLabel").objectReferenceValue = card.upgradeButtonLabel;
        }

        private static void AssignLockedCardProperty(SerializedProperty prop, LockedUpgradeCardRefs card)
        {
            prop.FindPropertyRelative("upgradeTitle").stringValue = card.upgradeTitle;
            prop.FindPropertyRelative("cardButton").objectReferenceValue = card.cardButton;
            prop.FindPropertyRelative("previewButton").objectReferenceValue = card.previewButton;
        }

        private static void EnsureCamera(Scene scene)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            SceneManager.MoveGameObjectToScene(camGo, scene);
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("1E1916");
            cam.depth = -1f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.transform.position = new Vector3(0f, 0f, -10f);
        }

        private static void EnsureEventSystem(Scene scene)
        {
            var esGo = new GameObject("EventSystem");
            SceneManager.MoveGameObjectToScene(esGo, scene);
            esGo.AddComponent<EventSystem>();
            InputSystemUIInputModule module = esGo.AddComponent<InputSystemUIInputModule>();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            if (actions != null) module.actionsAsset = actions;
        }

        private static void LoadResources()
        {
            SpriteSheetAssetConfigurator.EnsureAllSpriteSheetsAndPortraitsReady();

            roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            cozyModalSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Modals/WoodenModals/WoodenModal.png");
            cozyWoodPanelSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer3.png");
            cozyWoodHeaderSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer1.png");
            cozyCardSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer3.png");
            cozyButtonSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/SquareButton1_wood.png");
            cozyButtonPressedSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/IsPressed/SquarePressedButton1_wood.png");
            cozyLabelYellowSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_yellow.png");
            cozyLabelGreenSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_green.png");
            cozyLabelBlueSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_blue.png");

            bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
                       ?? TMP_Settings.defaultFontAsset;
            displayFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath)
                          ?? bodyFont;

            string gen = CarinderiaAssetGenerator.GeneratedDir;
            wallBackdropSprite = LoadLargestSprite($"{gen}/Carinderia_WallBackdrop.png");
            woodTableSprite = LoadLargestSprite($"{gen}/Carinderia_WoodenTable.png");
            riceCookerIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GeneratedCarinderia/KarinderyaMode/UI_RiceCooker_Cooking.png")
                                   ?? LoadLargestSprite("Assets/2D Kitchen/Pots w state/2.png");
            sinkWashIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GeneratedCarinderia/KarinderyaMode/UI_Lababo_Sink.png")
                                 ?? SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Sprite Sheet/Foam.png", "_1");
            prepBoardSprite = LoadLargestSprite($"{gen}/Prep_WoodBoard.png");
            Sprite[] satFrames = SpriteSheetAssetConfigurator.LoadOrderedFrames("Satisfaction.png");
            hospitalityEmojiSprite = satFrames.Length > 0 ? satFrames[0] : LoadLargestSprite("Assets/2D Kitchen/Drink Dispenser/2.png");
            coffeeDispenserSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Coffee Dispenser/Coffee.png", "_0")
                                    ?? LoadLargestSprite("Assets/2D Kitchen/Drink Dispenser/1.png");
            fiestaTrayIconSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Dishes/Dinner (Kanin, Adobo, Bicol Express, Sinigang).png", "_10")
                                   ?? LoadLargestSprite("Assets/2D Kitchen/Serving Tray/with dish.png");
        }

        private static Sprite LoadLargestSprite(string assetPath)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            Sprite best = null;
            float bestArea = -1f;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Sprite s)
                {
                    float area = s.rect.width * s.rect.height;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        best = s;
                    }
                }
            }
            return best;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image AddImage(RectTransform rect, Color color, Sprite sprite, float pixelsPerUnitMultiplier = 1f)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            }
            return image;
        }

        private static TMP_Text CreateAnchoredLabel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            float minFontSize,
            bool useDisplayFont = false)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(8f, 3f);
            rect.offsetMax = new Vector2(-8f, -3f);

            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset chosenFont = useDisplayFont ? (displayFont ?? bodyFont) : (bodyFont ?? displayFont);
            if (chosenFont != null) tmp.font = chosenFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(14f, minFontSize);
            tmp.fontSizeMax = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateActionButton(
            string name,
            Transform parent,
            string text,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Color color,
            float fontSize)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            Image img = AddImage(rect, color, cozyButtonSprite != null ? cozyButtonSprite : roundedSprite, 0.55f);
            img.raycastTarget = true;
            Button btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (cozyButtonPressedSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = btn.spriteState;
                st.pressedSprite = cozyButtonPressedSprite;
                btn.spriteState = st;
            }

            UIButtonHoverEffect fx = rect.gameObject.AddComponent<UIButtonHoverEffect>();
            SerializedObject fxSo = new SerializedObject(fx);
            fxSo.FindProperty("hoverScale").floatValue = 1.04f;
            fxSo.FindProperty("pressedScale").floatValue = 0.96f;
            fxSo.FindProperty("useColorTint").boolValue = false;
            fxSo.FindProperty("animationSpeed").floatValue = 16f;
            fxSo.FindProperty("highlightOnSelect").boolValue = false;
            fxSo.ApplyModifiedPropertiesWithoutUndo();

            TMP_Text lbl = CreateAnchoredLabel("Text", rect, Vector2.zero, Vector2.one,
                text, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Mathf.Max(16f, fontSize - 6f), useDisplayFont: false);
            lbl.raycastTarget = false;
            return btn;
        }

        private static void SetRef(SerializedObject so, string propertyName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString("#" + hex, out Color color) ? color : Color.magenta;
        }
    }
}
