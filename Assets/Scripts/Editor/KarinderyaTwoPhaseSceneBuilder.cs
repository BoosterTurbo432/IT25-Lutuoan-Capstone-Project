#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CookingSystem.Core.Responsive;
using CookingSystem.KarinderyaMode;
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
    /// Idempotent Editor builder for Lutoan's standalone Two-Phase Karinderya Mode:
    /// 1. Generates FilipinoIngredientCatalog.asset & KarinderyaRecipeCatalog.asset in Assets/Resources/KarinderyaMode/
    /// 2. Generates clean placeholder icons for new Filipino ingredients, Kape, Plato, Serving Tray, and Lababo Sink
    /// 3. Builds Assets/Scenes/KarinderyaTwoPhaseScene.unity (reusing existing Carinderia 2D art & half-body portraits)
    /// 4. Registers KarinderyaTwoPhaseScene.unity in EditorBuildSettings and refreshes ShiftSelectScene entry button
    /// </summary>
    [InitializeOnLoad]
    public static class KarinderyaTwoPhaseSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/KarinderyaTwoPhaseScene.unity";
        public const string ResourceFolder = "Assets/Resources/KarinderyaMode";
        public const string IngredientCatalogPath = ResourceFolder + "/FilipinoIngredientCatalog.asset";
        public const string RecipeCatalogPath = ResourceFolder + "/KarinderyaRecipeCatalog.asset";
        private const string PlaceholderFolder = "Assets/GeneratedCarinderia/KarinderyaMode";
        private const string FontPath = "Assets/Fonts/Stay With Me SDF.asset";
        private const string BodyFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static TMP_FontAsset font;
        private static TMP_FontAsset bodyFont;
        private static Sprite whitePillSprite;
        private static Sprite plateSprite;
        private static Sprite kapeSprite;
        private static Sprite coffeeMachineSprite;
        private static Sprite kalamansiCupSprite;
        private static Sprite berryCupSprite;
        private static Sprite orderBubbleSprite;
        private static Sprite bandehadoEmptySprite;
        private static Sprite sinkBasinSprite;
        private static Sprite lockSprite;
        private static Sprite checkSprite;
        private static Sprite riceCookerEmptySprite;
        private static Sprite riceCookerRinsingSprite;
        private static Sprite riceCookerWaterSprite;
        private static Sprite riceCookerCookingSprite;
        private static Sprite riceCookerDoneSprite;
        private static Sprite riceCookerDirtySprite;

        // Prepared 2D Kitchen interactive prop sprites
        private static Sprite fireExtinguisherSprite;
        private static Sprite trashClosedSprite;
        private static Sprite trashOpenSprite;
        private static Sprite juiceDispenserMachineSprite;
        private static Sprite waterGlassSprite;

        // CozyUI 9-sliced UI theme sprites
        private static Sprite cozyWoodContainerSprite;
        private static Sprite cozyWoodBannerSprite;
        private static Sprite cozyWoodModalSprite;
        private static Sprite cozySimpleWoodSprite;
        private static Sprite cozyCreamPanelSprite;
        private static Sprite cozySlotDefaultSprite;
        private static Sprite cozySlotHoverSprite;
        private static Sprite cozyButtonSprite;
        private static Sprite cozyButtonPressedSprite;
        private static Sprite cozyLabelYellowSprite;
        private static Sprite cozyLabelGreenSprite;
        private static Sprite cozyLabelBlueSprite;
        private static Sprite cozyFrameYellowSprite;

        private const string MajorRevisionBuildPrefKey = "Lutoan.KarinderyaTwoPhase.RemadeCustomerOrderV10";

        static KarinderyaTwoPhaseSceneBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfMissing;
        }

        private static void AutoBuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool needsScene = !File.Exists(ScenePath);
            bool needsIngredients = !File.Exists(IngredientCatalogPath);
            bool needsRecipes = !File.Exists(RecipeCatalogPath);
            bool needsMajorRevisionRefresh = !EditorPrefs.GetBool(MajorRevisionBuildPrefKey, false);
            if (!needsScene && !needsIngredients && !needsRecipes && !needsMajorRevisionRefresh) return;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.isDirty)
            {
                Debug.Log("[KarinderyaTwoPhaseSceneBuilder] Active scene has unsaved changes. Save and run Tools > Karinderya Mode > Build Two-Phase Karinderya Scene & Catalogs.");
                return;
            }

            string prevPath = active.IsValid() ? active.path : string.Empty;
            BuildAllSilent();

            // Refresh ShiftSelectScene & UpgradeShopScene so CozyUI, Stars, and 6-Upgrade Shop stay in sync
            ShiftSelectSceneBuilder.BuildAllSilent();
            UpgradeShopSceneBuilder.RebuildSilently(openAfterSave: false);
            EditorPrefs.SetBool(MajorRevisionBuildPrefKey, true);

            if (!string.IsNullOrEmpty(prevPath) && File.Exists(prevPath) && prevPath != ScenePath)
            {
                EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
            }
            Debug.Log("[KarinderyaTwoPhaseSceneBuilder] Rebuilt KarinderyaTwoPhaseScene, ShiftSelectScene, and UpgradeShopScene with CozyUI, 2D Kitchen art, 24-Dish Quota & Star Shop.");
        }

        [MenuItem("Tools/Karinderya Mode/Build Two-Phase Karinderya Scene & Catalogs")]
        public static void BuildFromMenu()
        {
            BuildAllSilent();
            ShiftSelectSceneBuilder.BuildAllSilent();
            UpgradeShopSceneBuilder.RebuildSilently(openAfterSave: false);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[KarinderyaTwoPhaseSceneBuilder] Built Two-Phase Karinderya Mode scene, ShiftSelectScene, UpgradeShopScene, and Filipino catalogs.");
        }

        public static void BuildAllSilent()
        {
            SpriteSheetAssetConfigurator.EnsureAllSpriteSheetsAndPortraitsReady();
            EnsurePlaceholderSprites();
            FilipinoIngredientCatalog ingCatalog = EnsureIngredientCatalog();
            KarinderyaRecipeCatalog recCatalog = EnsureRecipeCatalog();
            BuildScene(ingCatalog, recCatalog);
            RegisterInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void EnsurePlaceholderSprites()
        {
            if (!Directory.Exists(PlaceholderFolder)) Directory.CreateDirectory(PlaceholderFolder);

            GenerateSolidCircleOrBadge(PlaceholderFolder + "/UI_WhitePill.png", new Color(1f, 1f, 1f, 1f), isSquare: true);
            GeneratePlateTexture(PlaceholderFolder + "/UI_Plato_Clean.png");
            GenerateKapeCupTexture(PlaceholderFolder + "/UI_Kape_Mug.png");
            GenerateSinkBasinTexture(PlaceholderFolder + "/UI_Lababo_Sink.png");

            // Placeholder sprites for the 6 Rice Cooker states (easily swappable with official 2D art)
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_Empty.png", new Color(0.84f, 0.86f, 0.90f, 1f), new Color(0.55f, 0.60f, 0.66f, 1f), lidClosed: false, steam: false);
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_Rinsing.png", new Color(0.32f, 0.72f, 0.95f, 1f), new Color(0.85f, 0.94f, 1f, 1f), lidClosed: false, steam: false);
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_WaterAdded.png", new Color(0.84f, 0.88f, 0.94f, 1f), new Color(0.28f, 0.68f, 0.96f, 1f), lidClosed: false, steam: false);
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_Cooking.png", new Color(0.92f, 0.82f, 0.64f, 1f), new Color(0.98f, 0.68f, 0.16f, 1f), lidClosed: true, steam: true);
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_Done.png", new Color(0.86f, 0.96f, 0.88f, 1f), new Color(0.20f, 0.82f, 0.44f, 1f), lidClosed: false, steam: true);
            GenerateRiceCookerStateTexture(PlaceholderFolder + "/UI_RiceCooker_DirtyPot.png", new Color(0.64f, 0.54f, 0.46f, 1f), new Color(0.46f, 0.34f, 0.24f, 1f), lidClosed: false, steam: false);

            // Placeholder icons for Filipino ingredients not yet drawn in Assets/2D Kitchen
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Itlog.png", new Color(0.98f, 0.90f, 0.62f, 1f), new Color(0.96f, 0.68f, 0.16f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Longganisa.png", new Color(0.78f, 0.24f, 0.20f, 1f), new Color(0.96f, 0.56f, 0.36f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Toyo.png", new Color(0.24f, 0.14f, 0.10f, 1f), new Color(0.62f, 0.42f, 0.26f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Suka.png", new Color(0.92f, 0.90f, 0.72f, 1f), new Color(0.72f, 0.68f, 0.42f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Bigas.png", new Color(0.98f, 0.97f, 0.92f, 1f), new Color(0.82f, 0.76f, 0.64f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Gata.png", new Color(0.96f, 0.95f, 0.90f, 1f), new Color(0.56f, 0.40f, 0.24f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Sampalok.png", new Color(0.58f, 0.34f, 0.18f, 1f), new Color(0.82f, 0.58f, 0.32f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_Bihon.png", new Color(0.96f, 0.86f, 0.52f, 1f), new Color(0.84f, 0.66f, 0.26f, 1f));
            GenerateIngredientBadge(PlaceholderFolder + "/Ing_BalotNgLumpia.png", new Color(0.92f, 0.80f, 0.56f, 1f), new Color(0.78f, 0.60f, 0.34f, 1f));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            whitePillSprite = LoadSprite(PlaceholderFolder + "/UI_WhitePill.png");
            plateSprite = LoadSprite(PlaceholderFolder + "/UI_Plato_Clean.png");
            kapeSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Coffee Dispenser/Coffee.png", "_5")
                         ?? LoadSprite(PlaceholderFolder + "/UI_Kape_Mug.png");
            coffeeMachineSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Coffee Dispenser/Coffee.png", "_0")
                                  ?? kapeSprite;
            Sprite[] calFrames = SpriteSheetAssetConfigurator.LoadOrderedFrames("Calamansi.png");
            kalamansiCupSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Drink Dispenser/2.png", "_1")
                                 ?? (calFrames.Length > 0 ? calFrames[calFrames.Length - 1] : null);
            Sprite[] berFrames = SpriteSheetAssetConfigurator.LoadOrderedFrames("berry.png");
            berryCupSprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Drink Dispenser/2.png", "_0")
                             ?? (berFrames.Length > 0 ? berFrames[berFrames.Length - 1] : null);
            orderBubbleSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Customer Order.png")
                                ?? SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Customer Order list.png", "_0")
                                ?? SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Customer Order list.png");
            bandehadoEmptySprite = SpriteSheetAssetConfigurator.LoadNamedSubSprite("Assets/2D Kitchen/Serving Tray/empty.png", "_0")
                                   ?? SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Serving Tray/empty.png");
            fireExtinguisherSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/FireExtinguisher_Draggable.png");
            trashClosedSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Trash Can W State/closed.png");
            trashOpenSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Trash Can W State/open.png");
            juiceDispenserMachineSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Drink Dispenser/1.png");
            waterGlassSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Drink Dispenser/3.png");
            sinkBasinSprite = LoadSprite(PlaceholderFolder + "/UI_Lababo_Sink.png");
            riceCookerEmptySprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_Empty.png");
            riceCookerRinsingSprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_Rinsing.png");
            riceCookerWaterSprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_WaterAdded.png");
            riceCookerCookingSprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_Cooking.png");
            riceCookerDoneSprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_Done.png");
            riceCookerDirtySprite = LoadSprite(PlaceholderFolder + "/UI_RiceCooker_DirtyPot.png");
            lockSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GeneratedCarinderia/ProgressionPlaceholders/UI_Placeholder_Lock.png");
            checkSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GeneratedCarinderia/ProgressionPlaceholders/UI_Placeholder_Check.png");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath) ?? font;

            // Load 9-sliced CozyUI sprites (safe for both Single and Multiple sprite modes!)
            cozyWoodContainerSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer3.png");
            cozyWoodBannerSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/WoodenContainers/WoodenContainer1.png");
            cozyWoodModalSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Modals/WoodenModals/WoodenModal.png");
            cozySimpleWoodSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/SimpleColorContainers/SimpleColorContainer1_wood.png");
            cozyCreamPanelSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Containers/DoubleStripeContainer/DoubleStripeContainer1_cream.png");
            cozySlotDefaultSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Inventory/ItemSlots/ItemSlotsDefault/SlotDefaultl1_cream.png");
            cozySlotHoverSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Inventory/ItemSlots/ItemSlotsSelected/SlotHover1_cream.png");
            cozyButtonSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/SquareButton1_wood.png");
            cozyButtonPressedSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Buttons/Square/IsPressed/SquarePressedButton1_wood.png");
            cozyLabelYellowSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_yellow.png");
            cozyLabelGreenSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_green.png");
            cozyLabelBlueSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Labels/Label1_blue.png");
            cozyFrameYellowSprite = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/CozyUI/Frames/Frame1_yellow.png");
        }

        private static FilipinoIngredientCatalog EnsureIngredientCatalog()
        {
            if (!Directory.Exists(ResourceFolder)) Directory.CreateDirectory(ResourceFolder);

            // If a legacy asset exists with a broken m_Script GUID (before class-to-file split), recreate it cleanly.
            if (File.Exists(IngredientCatalogPath))
            {
                string rawYaml = File.ReadAllText(IngredientCatalogPath);
                if (rawYaml.Contains("m_Script: {fileID: 0}"))
                {
                    AssetDatabase.DeleteAsset(IngredientCatalogPath);
                }
            }

            FilipinoIngredientCatalog catalog = AssetDatabase.LoadAssetAtPath<FilipinoIngredientCatalog>(IngredientCatalogPath);
            bool isNewAsset = catalog == null;
            if (isNewAsset)
            {
                catalog = ScriptableObject.CreateInstance<FilipinoIngredientCatalog>();
            }
            catalog.PopulateDefaults();

            // Map ALL 17 Filipino Ingredients directly to the official 2D Kitchen sprite sheets!
            const string almusalSheet = "Assets/2D Kitchen/Ingridients/Almusal at Pancit (Longganisa, Bigas, Bihon, Balot ng Lumpia).png";
            const string gulaySheet = "Assets/2D Kitchen/Ingridients/Gulay at Pampalasa (Sibuyas, Kamatis, Repolyo, Karot).png";
            const string sarsaSheet = "Assets/2D Kitchen/Ingridients/Sarsa at Pang-Asim (Toyo, Suka, Gata, Sampalok).png";
            const string karneSheet = "Assets/2D Kitchen/Ingridients/Sili at Karne (Sili, Manok, Baboy, Itlog).png";
            const string bawangPath = "Assets/2D Kitchen/Coffee Dispenser/Ingridients 2/2.png";

            Sprite[] almusal = SpriteSheetAssetConfigurator.LoadOrderedFramesByPath(almusalSheet);
            Sprite[] gulay = SpriteSheetAssetConfigurator.LoadOrderedFramesByPath(gulaySheet);
            Sprite[] sarsa = SpriteSheetAssetConfigurator.LoadOrderedFramesByPath(sarsaSheet);
            Sprite[] karne = SpriteSheetAssetConfigurator.LoadOrderedFramesByPath(karneSheet);

            catalog.SetIcon(FilipinoIngredientId.Longganisa, almusal.Length > 0 ? almusal[0] : LoadSprite(PlaceholderFolder + "/Ing_Longganisa.png"));
            catalog.SetIcon(FilipinoIngredientId.Bigas, almusal.Length > 1 ? almusal[1] : LoadSprite(PlaceholderFolder + "/Ing_Bigas.png"));
            catalog.SetIcon(FilipinoIngredientId.Bihon, almusal.Length > 2 ? almusal[2] : LoadSprite(PlaceholderFolder + "/Ing_Bihon.png"));
            catalog.SetIcon(FilipinoIngredientId.BalotNgLumpia, almusal.Length > 3 ? almusal[3] : LoadSprite(PlaceholderFolder + "/Ing_BalotNgLumpia.png"));

            catalog.SetIcon(FilipinoIngredientId.Sibuyas, gulay.Length > 0 ? gulay[0] : null);
            catalog.SetIcon(FilipinoIngredientId.Kamatis, gulay.Length > 1 ? gulay[1] : null);
            catalog.SetIcon(FilipinoIngredientId.Repolyo, gulay.Length > 2 ? gulay[2] : null);
            catalog.SetIcon(FilipinoIngredientId.Karot, gulay.Length > 3 ? gulay[3] : null);

            catalog.SetIcon(FilipinoIngredientId.Toyo, sarsa.Length > 0 ? sarsa[0] : LoadSprite(PlaceholderFolder + "/Ing_Toyo.png"));
            catalog.SetIcon(FilipinoIngredientId.Suka, sarsa.Length > 1 ? sarsa[1] : LoadSprite(PlaceholderFolder + "/Ing_Suka.png"));
            catalog.SetIcon(FilipinoIngredientId.Gata, sarsa.Length > 2 ? sarsa[2] : LoadSprite(PlaceholderFolder + "/Ing_Gata.png"));
            catalog.SetIcon(FilipinoIngredientId.Sampalok, sarsa.Length > 3 ? sarsa[3] : LoadSprite(PlaceholderFolder + "/Ing_Sampalok.png"));

            catalog.SetIcon(FilipinoIngredientId.Sili, karne.Length > 0 ? karne[0] : null);
            catalog.SetIcon(FilipinoIngredientId.Manok, karne.Length > 1 ? karne[1] : null);
            catalog.SetIcon(FilipinoIngredientId.Baboy, karne.Length > 2 ? karne[2] : null);
            catalog.SetIcon(FilipinoIngredientId.Itlog, karne.Length > 3 ? karne[3] : LoadSprite(PlaceholderFolder + "/Ing_Itlog.png"));

            Sprite bawangSpr = SpriteSheetAssetConfigurator.LoadNamedSubSprite(bawangPath, "_0")
                               ?? SpriteSheetAssetConfigurator.LoadFirstSprite(bawangPath);
            catalog.SetIcon(FilipinoIngredientId.Bawang, bawangSpr);

            if (isNewAsset)
            {
                AssetDatabase.CreateAsset(catalog, IngredientCatalogPath);
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static KarinderyaRecipeCatalog EnsureRecipeCatalog()
        {
            if (!Directory.Exists(ResourceFolder)) Directory.CreateDirectory(ResourceFolder);

            // If a legacy asset exists with a broken m_Script GUID (before class-to-file split), recreate it cleanly.
            if (File.Exists(RecipeCatalogPath))
            {
                string rawYaml = File.ReadAllText(RecipeCatalogPath);
                if (rawYaml.Contains("m_Script: {fileID: 0}"))
                {
                    AssetDatabase.DeleteAsset(RecipeCatalogPath);
                }
            }

            KarinderyaRecipeCatalog catalog = AssetDatabase.LoadAssetAtPath<KarinderyaRecipeCatalog>(RecipeCatalogPath);
            bool isNewAsset = catalog == null;
            if (isNewAsset)
            {
                catalog = ScriptableObject.CreateInstance<KarinderyaRecipeCatalog>();
            }
            catalog.PopulateDefaults();

            // Map ALL 10 Karinderya Shift Dishes to the official 2D Kitchen Dish sprite sheets!
            const string breakfastDishes = "Assets/2D Kitchen/Dishes/Breakfast (Sinangag, Sarciadong Itlog, Longganisa).png";
            const string lunchDishes = "Assets/2D Kitchen/Dishes/Lunch (Kanin, Pancit Guisado, Lumpiang Shanghai).png";
            const string dinnerDishes = "Assets/2D Kitchen/Dishes/Dinner (Kanin, Adobo, Bicol Express, Sinigang).png";

            catalog.SetDishSprites("karinderya_almusal_sinangag",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_0"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_1"));
            catalog.SetDishSprites("karinderya_almusal_sarciadong_itlog",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_3"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_4"));
            catalog.SetDishSprites("karinderya_almusal_longganisa",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_6"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(breakfastDishes, "_7"));

            catalog.SetDishSprites("karinderya_tanghalian_kanin",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_0"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_1"));
            catalog.SetDishSprites("karinderya_tanghalian_pancit_guisado",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_3"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_4"));
            catalog.SetDishSprites("karinderya_tanghalian_lumpiang_shanghai",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_6"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(lunchDishes, "_7"));

            catalog.SetDishSprites("karinderya_hapunan_kanin",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_0"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_1"));
            catalog.SetDishSprites("karinderya_hapunan_adobo",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_2"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_3"));
            catalog.SetDishSprites("karinderya_hapunan_bicol_express",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_5"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_6"));
            catalog.SetDishSprites("karinderya_hapunan_sinigang",
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_8"),
                SpriteSheetAssetConfigurator.LoadNamedSubSprite(dinnerDishes, "_9"));

            if (isNewAsset)
            {
                AssetDatabase.CreateAsset(catalog, RecipeCatalogPath);
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static void BuildScene(FilipinoIngredientCatalog ingCatalog, KarinderyaRecipeCatalog recCatalog)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera + AudioListener
            GameObject camGo = new GameObject("Main Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.09f, 0.07f, 1f);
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
            GameObject canvasGo = new GameObject("KarinderyaTwoPhaseCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Warm Carinderia Backdrop (Full-bleed behind phone notches & ultrawide margins!)
            GameObject wallBg = CreatePanel("CarinderiaBackdrop", canvasGo.transform, new Color(0.18f, 0.13f, 0.10f, 1f));
            StretchFull(wallBg.GetComponent<RectTransform>());
            Sprite wallSpr = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/Carinderia_WallBackdrop.png");
            if (wallSpr != null)
            {
                wallBg.GetComponent<Image>().sprite = wallSpr;
                wallBg.GetComponent<Image>().color = new Color(0.85f, 0.80f, 0.74f, 1f);
            }

            // Safe-Area Root so phone notches, punch-holes & gesture bars never clip gameplay or HUD
            GameObject safeRootGo = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safeRootGo.transform.SetParent(canvasGo.transform, false);
            StretchFull(safeRootGo.GetComponent<RectTransform>());
            safeRootGo.AddComponent<SafeAreaFitter>();
            Transform uiRoot = safeRootGo.transform;

            // Master Mode Manager
            KarinderyaModeManager manager = canvasGo.AddComponent<KarinderyaModeManager>();
            SerializedObject mgrSo = new SerializedObject(manager);
            mgrSo.FindProperty("ingredientCatalog").objectReferenceValue = ingCatalog;
            mgrSo.FindProperty("recipeCatalog").objectReferenceValue = recCatalog;

            // =================================================================
            // LAYER 1: PHASE 1 (KITCHEN MODE) & PHASE 2 (SERVING MODE)
            // =================================================================
            GameObject kitchenRoot = CreatePanel("Phase1_KitchenModeRoot", uiRoot, new Color(0f, 0f, 0f, 0f));
            SetBox(kitchenRoot.GetComponent<RectTransform>(), new Vector2(0f, -38f), new Vector2(1880f, 990f));
            mgrSo.FindProperty("kitchenPhaseRoot").objectReferenceValue = kitchenRoot;

            KarinderyaKitchenController kitchenCtrl = BuildKitchenPhaseUI(kitchenRoot.transform);
            mgrSo.FindProperty("kitchenController").objectReferenceValue = kitchenCtrl;

            GameObject servingRoot = CreatePanel("Phase2_ServingModeRoot", uiRoot, new Color(0f, 0f, 0f, 0f));
            SetBox(servingRoot.GetComponent<RectTransform>(), new Vector2(0f, -38f), new Vector2(1880f, 990f));
            mgrSo.FindProperty("servingPhaseRoot").objectReferenceValue = servingRoot;

            // Dedicated Layer above Gameplay & HUD for Dragged Serving Tray so it NEVER clips!
            GameObject dragLayer = new GameObject("DragOverlayLayer", typeof(RectTransform));
            dragLayer.transform.SetParent(uiRoot, false);
            StretchFull(dragLayer.GetComponent<RectTransform>());

            KarinderyaServingController servingCtrl = BuildServingPhaseUI(servingRoot.transform, dragLayer.GetComponent<RectTransform>());
            mgrSo.FindProperty("servingController").objectReferenceValue = servingCtrl;

            // =================================================================
            // LAYER 2: SHARED TOP HUD BAR (COZYUI WOODEN FRAME + 24-DISH QUOTA)
            // =================================================================
            GameObject hudBar = CreateCozyPanel("TopHudBar", uiRoot, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(hudBar.GetComponent<RectTransform>(), new Vector2(0f, 502f), new Vector2(1880f, 70f));

            TMP_Text hudPhase = CreateText("PhaseBadgeText", hudBar.transform, "Select Shift to start Preppin & Cooking", 22f, 14f, FontStyles.Bold, new Color(1f, 0.90f, 0.52f, 1f), TextAlignmentOptions.Left);
            hudPhase.textWrappingMode = TextWrappingModes.NoWrap;
            SetBox(hudPhase.rectTransform, new Vector2(-655f, 0f), new Vector2(510f, 46f));
            mgrSo.FindProperty("hudPhaseBadgeText").objectReferenceValue = hudPhase;

            // Center-Left Timer Pill
            GameObject timerTrack = CreateCozyPanel("TimerTrack", hudBar.transform, cozySimpleWoodSprite, new Color(0.28f, 0.22f, 0.18f, 1f), 0.55f);
            SetBox(timerTrack.GetComponent<RectTransform>(), new Vector2(-240f, 0f), new Vector2(240f, 42f));
            GameObject timerFillGo = CreatePanel("TimerFill", timerTrack.transform, new Color(0.22f, 0.80f, 0.44f, 1f));
            StretchFull(timerFillGo.GetComponent<RectTransform>());
            timerFillGo.GetComponent<RectTransform>().offsetMin = new Vector2(4f, 4f);
            timerFillGo.GetComponent<RectTransform>().offsetMax = new Vector2(-4f, -4f);
            Image timerFill = timerFillGo.GetComponent<Image>();
            timerFill.sprite = whitePillSprite;
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Horizontal;
            mgrSo.FindProperty("hudTimerBarFill").objectReferenceValue = timerFill;

            TMP_Text hudTimer = CreateText("TimerText", timerTrack.transform, "03:00", 25f, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(hudTimer.rectTransform);
            mgrSo.FindProperty("hudTimerText").objectReferenceValue = hudTimer;

            // Center-Right 24-Dish Quota Pill (Visible in Serving Mode)
            GameObject quotaPill = CreateCozyPanel("DishQuotaPill", hudBar.transform, cozySimpleWoodSprite, new Color(0.28f, 0.22f, 0.18f, 1f), 0.55f);
            SetBox(quotaPill.GetComponent<RectTransform>(), new Vector2(30f, 0f), new Vector2(260f, 42f));
            GameObject quotaFillGo = CreatePanel("QuotaFill", quotaPill.transform, new Color(0.96f, 0.72f, 0.16f, 0.92f));
            StretchFull(quotaFillGo.GetComponent<RectTransform>());
            quotaFillGo.GetComponent<RectTransform>().offsetMin = new Vector2(4f, 4f);
            quotaFillGo.GetComponent<RectTransform>().offsetMax = new Vector2(-4f, -4f);
            Image quotaFill = quotaFillGo.GetComponent<Image>();
            quotaFill.sprite = whitePillSprite;
            quotaFill.type = Image.Type.Filled;
            quotaFill.fillMethod = Image.FillMethod.Horizontal;
            quotaFill.fillAmount = 0f;
            TMP_Text hudQuota = CreateText("QuotaText", quotaPill.transform, "Dishes: 0 / 24", 22f, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(hudQuota.rectTransform);
            quotaPill.SetActive(false);
            mgrSo.FindProperty("hudQuotaPillRoot").objectReferenceValue = quotaPill;
            mgrSo.FindProperty("hudQuotaText").objectReferenceValue = hudQuota;
            mgrSo.FindProperty("hudQuotaBarFill").objectReferenceValue = quotaFill;

            TMP_Text hudScore = CreateText("ScoreText", hudBar.transform, "Score: 0", 24f, 13f, FontStyles.Bold, new Color(0.48f, 0.95f, 0.64f, 1f), TextAlignmentOptions.Right);
            SetBox(hudScore.rectTransform, new Vector2(308f, 0f), new Vector2(240f, 46f));
            mgrSo.FindProperty("hudScoreText").objectReferenceValue = hudScore;

            Button tutToggleBtn = CreateButton("HudTutorialToggleButton", hudBar.transform, "Guide: ON", new Vector2(528f, 0f), new Vector2(152f, 48f), new Color(0.88f, 0.62f, 0.16f, 1f), out TMP_Text tutToggleLbl);
            mgrSo.FindProperty("hudTutorialToggleButton").objectReferenceValue = tutToggleBtn;
            mgrSo.FindProperty("hudTutorialToggleLabel").objectReferenceValue = tutToggleLbl;

            Button helpBtn = CreateButton("HudHelpButton", hudBar.transform, "? Help", new Vector2(684f, 0f), new Vector2(132f, 48f), new Color(0.24f, 0.58f, 0.86f, 1f), out _);
            mgrSo.FindProperty("hudHelpButton").objectReferenceValue = helpBtn;

            Button pauseBtn = CreateButton("HudPauseButton", hudBar.transform, "|| Pause", new Vector2(838f, 0f), new Vector2(148f, 48f), new Color(0.74f, 0.42f, 0.24f, 1f), out _);
            mgrSo.FindProperty("hudPauseButton").objectReferenceValue = pauseBtn;

            // Keep DragOverlayLayer strictly above Gameplay & TopHudBar, below Modals & Guided Tutorial
            dragLayer.transform.SetAsLastSibling();

            // =================================================================
            // LAYER 4: MODALS & OVERLAYS (SHIFT SELECT, TRANSITION, RESULTS, PAUSE, HELP)
            // =================================================================
            GameObject shiftOverlay = BuildShiftSelectOverlay(uiRoot, mgrSo);
            mgrSo.FindProperty("shiftSelectOverlayRoot").objectReferenceValue = shiftOverlay;

            GameObject transOverlay = BuildPhaseTransitionCard(uiRoot, mgrSo);
            mgrSo.FindProperty("phaseTransitionRoot").objectReferenceValue = transOverlay;

            GameObject resultsModal = BuildResultsModal(uiRoot, mgrSo);
            mgrSo.FindProperty("resultsModalRoot").objectReferenceValue = resultsModal;

            GameObject pauseModal = BuildPauseModal(uiRoot, mgrSo);
            mgrSo.FindProperty("pauseModalRoot").objectReferenceValue = pauseModal;

            GameObject helpModal = BuildHelpModal(uiRoot, mgrSo);
            mgrSo.FindProperty("helpModalRoot").objectReferenceValue = helpModal;

            // =================================================================
            // LAYER 5: GUIDED TUTORIAL OVERLAY (ALWAYS ABOVE GAMEPLAY & HUD)
            // =================================================================
            KarinderyaGuidedTutorialController tutorialCtrl = BuildGuidedTutorialLayer(uiRoot, kitchenCtrl, servingCtrl);
            mgrSo.FindProperty("guidedTutorial").objectReferenceValue = tutorialCtrl;

            kitchenRoot.SetActive(false);
            servingRoot.SetActive(false);
            transOverlay.SetActive(false);
            resultsModal.SetActive(false);
            pauseModal.SetActive(false);
            helpModal.SetActive(false);

            mgrSo.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static KarinderyaKitchenController BuildKitchenPhaseUI(Transform parent)
        {
            KarinderyaKitchenController ctrl = parent.gameObject.AddComponent<KarinderyaKitchenController>();
            SerializedObject so = new SerializedObject(ctrl);

            // Top Banner + Step Guide Rail (CozyUI Wooden Frame)
            GameObject guideHeader = CreateCozyPanel("KitchenGuideBanner", parent, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(guideHeader.GetComponent<RectTransform>(), new Vector2(0f, 434f), new Vector2(1840f, 114f));

            TMP_Text dishBanner = CreateText("ActiveDishBanner", guideHeader.transform, "Niluluto (1/3): Sinangag — Kawali (Pan)", 30f, 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            SetBox(dishBanner.rectTransform, new Vector2(-340f, 24f), new Vector2(1100f, 42f));
            so.FindProperty("activeDishBannerText").objectReferenceValue = dishBanner;

            TMP_Text stepInst = CreateText("StepInstructionText", guideHeader.transform, "STEP 1: Tap the glowing Filipino ingredients!", 22f, 13f, FontStyles.Normal, new Color(0.95f, 0.92f, 0.84f, 1f), TextAlignmentOptions.Left);
            SetBox(stepInst.rectTransform, new Vector2(-340f, -24f), new Vector2(1100f, 38f));
            so.FindProperty("stepGuideInstructionText").objectReferenceValue = stepInst;

            // 4 Step Pills (1. Sangkap -> 2. Hiwa/Halo -> 3. Luto -> 4. Hugas)
            string[] pillLabels = { "1. Sangkap", "2. Hiwa/Halo", "3. Luto", "4. Hugas" };
            SerializedProperty pillsProp = so.FindProperty("stepRailPills");
            pillsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                GameObject pill = CreatePanel($"StepPill_{i + 1}", guideHeader.transform, new Color(0.24f, 0.20f, 0.18f, 0.9f));
                SetBox(pill.GetComponent<RectTransform>(), new Vector2(300f + i * 165f, 0f), new Vector2(152f, 64f));
                TMP_Text lbl = CreateText("Label", pill.transform, pillLabels[i], 20f, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(lbl.rectTransform);
                pillsProp.GetArrayElementAtIndex(i).objectReferenceValue = pill.GetComponent<Image>();
            }

            // Dish Queue Strip (4 slots max for Dinner)
            GameObject queueBar = CreatePanel("ShiftDishQueueBar", parent, new Color(0.13f, 0.10f, 0.08f, 0.92f));
            SetBox(queueBar.GetComponent<RectTransform>(), new Vector2(0f, 330f), new Vector2(1840f, 76f));
            HorizontalLayoutGroup qHlg = queueBar.AddComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 18f;
            qHlg.padding = new RectOffset(16, 16, 8, 8);
            qHlg.childControlWidth = true;
            qHlg.childControlHeight = true;
            qHlg.childForceExpandWidth = true;
            qHlg.childForceExpandHeight = true;

            SerializedProperty qProp = so.FindProperty("dishQueueSlots");
            qProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                GameObject slotGo = CreatePanel($"QueueSlot_{i + 1}", queueBar.transform, new Color(0.18f, 0.14f, 0.12f, 0.95f));
                TMP_Text nameTxt = CreateText("DishName", slotGo.transform, $"Dish {i + 1}", 22f, 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
                SetBox(nameTxt.rectTransform, new Vector2(-80f, 0f), new Vector2(230f, 44f));
                TMP_Text stTxt = CreateText("Status", slotGo.transform, "SUSUNOD", 18f, 11f, FontStyles.Bold, new Color(0.7f, 0.75f, 0.8f, 1f), TextAlignmentOptions.Right);
                SetBox(stTxt.rectTransform, new Vector2(120f, 0f), new Vector2(150f, 44f));

                SerializedProperty el = qProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("root").objectReferenceValue = slotGo;
                el.FindPropertyRelative("background").objectReferenceValue = slotGo.GetComponent<Image>();
                el.FindPropertyRelative("dishNameText").objectReferenceValue = nameTxt;
                el.FindPropertyRelative("statusText").objectReferenceValue = stTxt;
            }

            // =================================================================
            // LEFT COLUMN: FILIPINO PANTRY (SANGKAP — COZYUI WOODEN FRAME & SLOTS)
            // =================================================================
            GameObject pantryPanel = CreateCozyPanel("Zone_FilipinoPantry", parent, cozyWoodContainerSprite, Color.white, 0.52f);
            SetBox(pantryPanel.GetComponent<RectTransform>(), new Vector2(-625f, -108f), new Vector2(590f, 770f));

            TMP_Text pantryTitle = CreateText("PantryHeader", pantryPanel.transform, "MGA SANGKAP (FILIPINO PANTRY)", 24f, 14f, FontStyles.Bold, new Color(1f, 0.86f, 0.44f, 1f), TextAlignmentOptions.Center);
            SetBox(pantryTitle.rectTransform, new Vector2(0f, 352f), new Vector2(560f, 40f));

            GameObject pantryGridGo = new GameObject("PantryGrid", typeof(RectTransform));
            pantryGridGo.transform.SetParent(pantryPanel.transform, false);
            SetBox(pantryGridGo.GetComponent<RectTransform>(), new Vector2(0f, -18f), new Vector2(556f, 686f));
            GridLayoutGroup pGrid = pantryGridGo.AddComponent<GridLayoutGroup>();
            pGrid.cellSize = new Vector2(174f, 158f);
            pGrid.spacing = new Vector2(14f, 14f);
            pGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            pGrid.constraintCount = 3;
            pGrid.childAlignment = TextAnchor.UpperCenter;

            SerializedProperty pantryProp = so.FindProperty("pantrySlots");
            pantryProp.arraySize = 12;
            for (int i = 0; i < 12; i++)
            {
                GameObject card = CreateCozyPanel($"SangkapSlot_{i + 1}", pantryGridGo.transform, cozySlotDefaultSprite, Color.white, 0.55f);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = card.GetComponent<Image>();
                AttachButtonHoverEffect(card, 1.05f, 0.94f);

                GameObject ring = CreateCozyPanel("GlowRing", card.transform, cozyFrameYellowSprite, new Color(0.98f, 0.82f, 0.22f, 0.95f), 0.55f);
                StretchFull(ring.GetComponent<RectTransform>());
                ring.GetComponent<Image>().raycastTarget = false;
                ring.GetComponent<Image>().enabled = false;

                GameObject inner = CreateCozyPanel("InnerBody", card.transform, cozySimpleWoodSprite, new Color(0.24f, 0.18f, 0.14f, 0.96f), 0.55f);
                RectTransform inRt = inner.GetComponent<RectTransform>();
                inRt.anchorMin = Vector2.zero;
                inRt.anchorMax = Vector2.one;
                inRt.offsetMin = new Vector2(6f, 6f);
                inRt.offsetMax = new Vector2(-6f, -6f);
                inner.GetComponent<Image>().raycastTarget = false;

                GameObject icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(inner.transform, false);
                SetBox(icoGo.GetComponent<RectTransform>(), new Vector2(0f, 22f), new Vector2(78f, 78f));
                Image ico = icoGo.GetComponent<Image>();
                ico.preserveAspect = true;
                ico.raycastTarget = false;

                TMP_Text filName = CreateText("FilipinoName", inner.transform, "Sangkap", 20f, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                SetBox(filName.rectTransform, new Vector2(0f, -34f), new Vector2(154f, 30f));

                TMP_Text engHint = CreateText("HelperHint", inner.transform, "Hint", 15f, 10f, FontStyles.Normal, new Color(0.78f, 0.82f, 0.86f, 1f), TextAlignmentOptions.Center);
                SetBox(engHint.rectTransform, new Vector2(0f, -56f), new Vector2(154f, 22f));

                GameObject chk = CreatePanel("AddedBadge", inner.transform, new Color(0.16f, 0.68f, 0.36f, 0.95f));
                SetBox(chk.GetComponent<RectTransform>(), new Vector2(56f, 52f), new Vector2(36f, 36f));
                if (checkSprite != null)
                {
                    GameObject cIco = new GameObject("Check", typeof(RectTransform), typeof(Image));
                    cIco.transform.SetParent(chk.transform, false);
                    SetBox(cIco.GetComponent<RectTransform>(), Vector2.zero, new Vector2(24f, 24f));
                    cIco.GetComponent<Image>().sprite = checkSprite;
                }
                chk.SetActive(false);

                SerializedProperty el = pantryProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("button").objectReferenceValue = btn;
                el.FindPropertyRelative("background").objectReferenceValue = inner.GetComponent<Image>();
                el.FindPropertyRelative("highlightRing").objectReferenceValue = ring.GetComponent<Image>();
                el.FindPropertyRelative("iconImage").objectReferenceValue = ico;
                el.FindPropertyRelative("filipinoNameText").objectReferenceValue = filName;
                el.FindPropertyRelative("helperHintText").objectReferenceValue = engHint;
                el.FindPropertyRelative("addedCheckBadge").objectReferenceValue = chk;
            }

            // =================================================================
            // CENTER COLUMN: PREP BOARD (HIWA/HALO + KNIFE SAFETY) & STOVE
            // =================================================================
            GameObject centerCol = CreateCozyPanel("Zone_PrepAndStove", parent, cozyWoodContainerSprite, Color.white, 0.52f);
            SetBox(centerCol.GetComponent<RectTransform>(), new Vector2(45f, -108f), new Vector2(710f, 770f));

            // Top Half: Prep Board
            GameObject prepBox = CreatePanel("PrepBoardArea", centerCol.transform, new Color(0.24f, 0.18f, 0.13f, 0.96f));
            SetBox(prepBox.GetComponent<RectTransform>(), new Vector2(0f, 196f), new Vector2(674f, 344f));
            Sprite woodBoard = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/Prep_WoodBoard.png");
            if (woodBoard != null) prepBox.GetComponent<Image>().sprite = woodBoard;

            TMP_Text prepTitle = CreateText("PrepStatusText", prepBox.transform, "Sangkalan (Prep Board)", 24f, 14f, FontStyles.Bold, new Color(0.20f, 0.12f, 0.06f, 1f), TextAlignmentOptions.Center);
            SetBox(prepTitle.rectTransform, new Vector2(0f, 142f), new Vector2(620f, 34f));
            so.FindProperty("prepBoardStatusText").objectReferenceValue = prepTitle;

            // Chop & Mix Sprite Animators (reusing existing sprite sheets!)
            UISpriteSheetAnimator chopAnim = CreateSpriteAnimator("ChopAnimator", prepBox.transform, "Assets/2D Kitchen/Sprite Sheet/Chopping.png", new Vector2(0f, 44f), new Vector2(150f, 150f), 10f);
            UISpriteSheetAnimator mixAnim = CreateSpriteAnimator("MixAnimator", prepBox.transform, "Assets/2D Kitchen/Sprite Sheet/Mixing 1.png", new Vector2(0f, 44f), new Vector2(150f, 150f), 10f);
            so.FindProperty("chopAnimator").objectReferenceValue = chopAnim;
            so.FindProperty("mixAnimator").objectReferenceValue = mixAnim;

            // Knife Safety Hazard Flash Banner
            GameObject knifeWarn = CreatePanel("KnifeSafetyHazardBanner", prepBox.transform, new Color(0.86f, 0.16f, 0.16f, 0.96f));
            SetBox(knifeWarn.GetComponent<RectTransform>(), new Vector2(0f, 52f), new Vector2(540f, 54f));
            TMP_Text kwTxt = CreateText("WarnText", knifeWarn.transform, "MAG-INGAT! BLADE GUARD — WAIT!", 24f, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(kwTxt.rectTransform);
            knifeWarn.SetActive(false);
            so.FindProperty("prepKnifeHazardBanner").objectReferenceValue = knifeWarn.GetComponent<Image>();

            // Timing Track + Safe Green Zone + Cursor
            GameObject track = CreatePanel("PrepTimingTrack", prepBox.transform, new Color(0.12f, 0.10f, 0.09f, 0.95f));
            SetBox(track.GetComponent<RectTransform>(), new Vector2(0f, -20f), new Vector2(520f, 34f));
            so.FindProperty("prepTimingTrack").objectReferenceValue = track.GetComponent<Image>();

            GameObject greenZone = CreatePanel("SafeGreenZone", track.transform, new Color(0.18f, 0.78f, 0.40f, 0.95f));
            SetBox(greenZone.GetComponent<RectTransform>(), Vector2.zero, new Vector2(248f, 30f));
            so.FindProperty("prepSafeGreenZone").objectReferenceValue = greenZone.GetComponent<RectTransform>();

            GameObject cursor = CreatePanel("TimingCursor", track.transform, Color.white);
            SetBox(cursor.GetComponent<RectTransform>(), Vector2.zero, new Vector2(14f, 44f));
            so.FindProperty("prepCursorRect").objectReferenceValue = cursor.GetComponent<RectTransform>();

            // Prep Progress Bar
            GameObject pProgTrack = CreatePanel("PrepProgressTrack", prepBox.transform, new Color(0.14f, 0.10f, 0.08f, 0.95f));
            SetBox(pProgTrack.GetComponent<RectTransform>(), new Vector2(0f, -62f), new Vector2(520f, 16f));
            GameObject pProgFillGo = CreatePanel("PrepProgressFill", pProgTrack.transform, new Color(0.96f, 0.74f, 0.22f, 1f));
            StretchFull(pProgFillGo.GetComponent<RectTransform>());
            Image pProgFill = pProgFillGo.GetComponent<Image>();
            pProgFill.sprite = whitePillSprite;
            pProgFill.type = Image.Type.Filled;
            pProgFill.fillMethod = Image.FillMethod.Horizontal;
            so.FindProperty("prepStepProgressFill").objectReferenceValue = pProgFill;

            TMP_Text safetyAlert = CreateText("SafetyAlertText", prepBox.transform, "Select glowing Sangkap on the left to begin!", 19f, 11f, FontStyles.Bold, new Color(0.16f, 0.09f, 0.04f, 1f), TextAlignmentOptions.Center);
            SetBox(safetyAlert.rectTransform, new Vector2(0f, -92f), new Vector2(620f, 30f));
            so.FindProperty("prepSafetyAlertText").objectReferenceValue = safetyAlert;

            Button prepBtn = CreateButton("PrepActionButton", prepBox.transform, "HIWA! / HALO!", new Vector2(0f, -138f), new Vector2(360f, 52f), new Color(0.88f, 0.44f, 0.14f, 1f), out TMP_Text prepBtnLbl);
            so.FindProperty("prepActionButton").objectReferenceValue = prepBtn;
            so.FindProperty("prepActionButtonLabel").objectReferenceValue = prepBtnLbl;

            // Bottom Half: Stove Station (Kawali / Kaldero + Fire Safety)
            GameObject stoveBox = CreatePanel("StoveCookingArea", centerCol.transform, new Color(0.14f, 0.11f, 0.09f, 0.98f));
            SetBox(stoveBox.GetComponent<RectTransform>(), new Vector2(0f, -186f), new Vector2(674f, 382f));

            GameObject stoveArt = new GameObject("StoveBackdrop", typeof(RectTransform), typeof(Image));
            stoveArt.transform.SetParent(stoveBox.transform, false);
            SetBox(stoveArt.GetComponent<RectTransform>(), new Vector2(-155f, 32f), new Vector2(280f, 220f));
            Sprite stoveSpr = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/burnerstove.png");
            if (stoveSpr != null)
            {
                stoveArt.GetComponent<Image>().sprite = stoveSpr;
                stoveArt.GetComponent<Image>().preserveAspect = true;
            }

            Sprite cleanPan = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pans W State/empty.png");
            Sprite cookedPan = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pans W State/cooked.png");
            Sprite overcookedPan = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pans W State/overcooked.png");
            Sprite cleanPot = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pots w state/1.png");
            Sprite cookedPot = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pots w state/2.png");
            Sprite overcookedPot = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Pots w state/3.png");
            so.FindProperty("cleanPanSprite").objectReferenceValue = cleanPan;
            so.FindProperty("cookedPanSprite").objectReferenceValue = cookedPan;
            so.FindProperty("overcookedPanSprite").objectReferenceValue = overcookedPan;
            so.FindProperty("cleanPotSprite").objectReferenceValue = cleanPot;
            so.FindProperty("cookedPotSprite").objectReferenceValue = cookedPot;
            so.FindProperty("overcookedPotSprite").objectReferenceValue = overcookedPot;

            GameObject wareGo = new GameObject("ActiveCookware", typeof(RectTransform), typeof(Image));
            wareGo.transform.SetParent(stoveBox.transform, false);
            SetBox(wareGo.GetComponent<RectTransform>(), new Vector2(-155f, 52f), new Vector2(180f, 180f));
            Image wareImg = wareGo.GetComponent<Image>();
            wareImg.sprite = cleanPan;
            wareImg.preserveAspect = true;
            so.FindProperty("stoveCookwareImage").objectReferenceValue = wareImg;

            GameObject dirtyBadge = CreatePanel("DirtyCookwareBadge", wareGo.transform, new Color(0.68f, 0.24f, 0.16f, 0.95f));
            SetBox(dirtyBadge.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(170f, 44f));
            TMP_Text dirtyLbl = CreateText("DirtyText", dirtyBadge.transform, "MARUMI (DIRTY)", 18f, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(dirtyLbl.rectTransform);
            dirtyBadge.SetActive(false);
            so.FindProperty("stoveDirtyBadge").objectReferenceValue = dirtyBadge;

            // Fire & Foam Sprite Animators
            UISpriteSheetAnimator fireAnim = CreateSpriteAnimator("StoveFireOverlay", wareGo.transform, "Assets/2D Kitchen/Sprite Sheet/Flames.png", new Vector2(0f, 16f), new Vector2(180f, 180f), 12f);
            fireAnim.gameObject.SetActive(false);
            so.FindProperty("stoveFireOverlay").objectReferenceValue = fireAnim.gameObject;
            so.FindProperty("stoveFireAnimator").objectReferenceValue = fireAnim;

            UISpriteSheetAnimator foamAnim = CreateSpriteAnimator("StoveFoamVFX", wareGo.transform, "Assets/2D Kitchen/Sprite Sheet/Foam.png", new Vector2(0f, 16f), new Vector2(190f, 190f), 12f);
            so.FindProperty("stoveFoamAnimator").objectReferenceValue = foamAnim;

            // Right Side of Stove: Cook Progress, Heat Safety Meter & Action Buttons
            TMP_Text stoveStatus = CreateText("StoveStatusText", stoveBox.transform, "Stove Idle — Prep ingredients first.", 21f, 12f, FontStyles.Bold, new Color(0.96f, 0.92f, 0.84f, 1f), TextAlignmentOptions.Left);
            SetBox(stoveStatus.rectTransform, new Vector2(160f, 134f), new Vector2(330f, 64f));
            so.FindProperty("stoveStatusText").objectReferenceValue = stoveStatus;

            TMP_Text cookLbl = CreateText("CookBarLabel", stoveBox.transform, "Cook Progress:", 17f, 10f, FontStyles.Bold, new Color(0.82f, 0.86f, 0.90f, 1f), TextAlignmentOptions.Left);
            SetBox(cookLbl.rectTransform, new Vector2(160f, 82f), new Vector2(320f, 24f));
            GameObject cTrack = CreatePanel("CookTrack", stoveBox.transform, new Color(0.24f, 0.20f, 0.18f, 1f));
            SetBox(cTrack.GetComponent<RectTransform>(), new Vector2(160f, 56f), new Vector2(320f, 24f));
            GameObject cFillGo = CreatePanel("CookFill", cTrack.transform, new Color(0.24f, 0.80f, 0.46f, 1f));
            StretchFull(cFillGo.GetComponent<RectTransform>());
            Image cFill = cFillGo.GetComponent<Image>();
            cFill.sprite = whitePillSprite;
            cFill.type = Image.Type.Filled;
            cFill.fillMethod = Image.FillMethod.Horizontal;
            cFill.fillAmount = 0f;
            so.FindProperty("stoveCookProgressFill").objectReferenceValue = cFill;

            TMP_Text heatLbl = CreateText("HeatBarLabel", stoveBox.transform, "Apoy / Heat Safety:", 17f, 10f, FontStyles.Bold, new Color(0.98f, 0.76f, 0.34f, 1f), TextAlignmentOptions.Left);
            SetBox(heatLbl.rectTransform, new Vector2(160f, 22f), new Vector2(320f, 24f));
            GameObject hTrack = CreatePanel("HeatTrack", stoveBox.transform, new Color(0.24f, 0.20f, 0.18f, 1f));
            SetBox(hTrack.GetComponent<RectTransform>(), new Vector2(160f, -4f), new Vector2(320f, 24f));
            GameObject hFillGo = CreatePanel("HeatFill", hTrack.transform, new Color(0.96f, 0.72f, 0.14f, 1f));
            StretchFull(hFillGo.GetComponent<RectTransform>());
            Image hFill = hFillGo.GetComponent<Image>();
            hFill.sprite = whitePillSprite;
            hFill.type = Image.Type.Filled;
            hFill.fillMethod = Image.FillMethod.Horizontal;
            hFill.fillAmount = 0f;
            so.FindProperty("stoveHeatBarFill").objectReferenceValue = hFill;

            Button cookBtn = CreateButton("StartCookButton", stoveBox.transform, "Lutuin (Cook)", new Vector2(160f, -66f), new Vector2(320f, 56f), new Color(0.18f, 0.64f, 0.36f, 1f), out TMP_Text cookBtnLbl);
            so.FindProperty("startCookButton").objectReferenceValue = cookBtn;
            so.FindProperty("startCookButtonLabel").objectReferenceValue = cookBtnLbl;

            Button lowerHeatBtn = CreateButton("LowerHeatSafetyButton", stoveBox.transform, "HINAAN ANG APOY! (Lower Heat)", new Vector2(160f, -134f), new Vector2(320f, 54f), new Color(0.92f, 0.42f, 0.12f, 1f), out _);
            lowerHeatBtn.gameObject.SetActive(false);
            so.FindProperty("lowerHeatSafetyButton").objectReferenceValue = lowerHeatBtn;

            Button extBtn = CreateButton("FireExtinguisherButton", stoveBox.transform, "EXTINGUISH FIRE!", new Vector2(-155f, -134f), new Vector2(280f, 56f), new Color(0.84f, 0.16f, 0.16f, 1f), out TMP_Text extLbl);
            if (fireExtinguisherSprite != null)
            {
                GameObject extIco = new GameObject("FireExtinguisherIcon", typeof(RectTransform), typeof(Image));
                extIco.transform.SetParent(extBtn.transform, false);
                SetBox(extIco.GetComponent<RectTransform>(), new Vector2(-106f, 0f), new Vector2(44f, 48f));
                Image extImg = extIco.GetComponent<Image>();
                extImg.sprite = fireExtinguisherSprite;
                extImg.preserveAspect = true;
                extImg.raycastTarget = false;
                extLbl.rectTransform.offsetMin = new Vector2(56f, 6f);
            }
            extBtn.gameObject.SetActive(false);
            so.FindProperty("fireExtinguisherButton").objectReferenceValue = extBtn;

            Button sendSinkBtn = CreateButton("SendDirtyToSinkButton", stoveBox.transform, "Send Dirty Pan to Sink ->", new Vector2(-155f, -134f), new Vector2(280f, 56f), new Color(0.14f, 0.56f, 0.84f, 1f), out _);
            sendSinkBtn.gameObject.SetActive(false);
            so.FindProperty("sendToSinkButton").objectReferenceValue = sendSinkBtn;

            // =================================================================
            // RIGHT COLUMN (BOTTOM): DISHWASHING & RINSE SINK STATION (LABABO)
            // =================================================================
            GameObject sinkPanel = CreateCozyPanel("Zone_DishwashingSink_Lababo", parent, cozyWoodContainerSprite, new Color(0.84f, 0.92f, 1.0f, 1f), 0.55f);
            SetBox(sinkPanel.GetComponent<RectTransform>(), new Vector2(675f, -304f), new Vector2(490f, 378f));

            DishwashingSinkStation sinkStation = sinkPanel.AddComponent<DishwashingSinkStation>();
            SerializedObject sinkSo = new SerializedObject(sinkStation);
            sinkSo.FindProperty("dirtyPanSprite").objectReferenceValue = cleanPan;
            sinkSo.FindProperty("dirtyPotSprite").objectReferenceValue = cleanPot;
            sinkSo.FindProperty("ricePotSprite").objectReferenceValue = riceCookerEmptySprite;

            GameObject sinkGlow = CreatePanel("SinkHighlightBorder", sinkPanel.transform, new Color(0.24f, 0.80f, 0.98f, 0.9f));
            StretchFull(sinkGlow.GetComponent<RectTransform>());
            sinkGlow.GetComponent<Image>().raycastTarget = false;
            sinkGlow.GetComponent<Image>().enabled = false;
            sinkSo.FindProperty("sinkHighlightBorder").objectReferenceValue = sinkGlow.GetComponent<Image>();

            GameObject sinkInner = CreatePanel("SinkInnerBody", sinkPanel.transform, new Color(0.12f, 0.15f, 0.19f, 0.98f));
            RectTransform siRt = sinkInner.GetComponent<RectTransform>();
            siRt.anchorMin = Vector2.zero;
            siRt.anchorMax = Vector2.one;
            siRt.offsetMin = new Vector2(6f, 6f);
            siRt.offsetMax = new Vector2(-6f, -6f);

            TMP_Text sinkHeader = CreateText("SinkTitle", sinkInner.transform, "LABABO (RINSE RICE & WASH PANS)", 20f, 12f, FontStyles.Bold, new Color(0.45f, 0.86f, 1f, 1f), TextAlignmentOptions.Center);
            SetBox(sinkHeader.rectTransform, new Vector2(0f, 158f), new Vector2(450f, 32f));

            GameObject basinGo = CreatePanel("SinkBasinGraphic", sinkInner.transform, Color.white);
            SetBox(basinGo.GetComponent<RectTransform>(), new Vector2(-132f, 30f), new Vector2(180f, 154f));
            basinGo.GetComponent<Image>().sprite = sinkBasinSprite;

            GameObject dirtyWareGo = new GameObject("DirtyCookwarePreview", typeof(RectTransform), typeof(Image));
            dirtyWareGo.transform.SetParent(basinGo.transform, false);
            SetBox(dirtyWareGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(124f, 124f));
            Image dwImg = dirtyWareGo.GetComponent<Image>();
            dwImg.preserveAspect = true;
            dwImg.raycastTarget = false;
            sinkSo.FindProperty("cookwarePreviewImage").objectReferenceValue = dwImg;

            GameObject grimeTint = CreatePanel("GrimeOverlay", dirtyWareGo.transform, new Color(0.36f, 0.24f, 0.14f, 0.65f));
            StretchFull(grimeTint.GetComponent<RectTransform>());
            grimeTint.GetComponent<Image>().raycastTarget = false;
            sinkSo.FindProperty("dirtyOverlayTint").objectReferenceValue = grimeTint.GetComponent<Image>();

            GameObject bubbles = CreatePanel("SoapBubblesOverlay", dirtyWareGo.transform, new Color(0.75f, 0.95f, 1f, 0.45f));
            StretchFull(bubbles.GetComponent<RectTransform>());
            bubbles.GetComponent<Image>().sprite = plateSprite;
            bubbles.GetComponent<Image>().raycastTarget = false;
            sinkSo.FindProperty("soapBubblesOverlay").objectReferenceValue = bubbles.GetComponent<Image>();

            UISpriteSheetAnimator sinkFoamAnim = CreateSpriteAnimator("SinkSoapFoamAnim", dirtyWareGo.transform, "Assets/2D Kitchen/Sprite Sheet/Foam.png", Vector2.zero, new Vector2(138f, 138f), 10f);
            sinkSo.FindProperty("soapFoamAnimator").objectReferenceValue = sinkFoamAnim;

            TMP_Text sinkStatus = CreateText("SinkStatusText", sinkInner.transform, "Lababo Idle", 19f, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            SetBox(sinkStatus.rectTransform, new Vector2(96f, 52f), new Vector2(246f, 84f));
            sinkSo.FindProperty("sinkStatusText").objectReferenceValue = sinkStatus;

            GameObject wTrack = CreatePanel("WashProgressTrack", sinkInner.transform, new Color(0.20f, 0.24f, 0.28f, 1f));
            SetBox(wTrack.GetComponent<RectTransform>(), new Vector2(96f, -22f), new Vector2(246f, 28f));
            GameObject wFillGo = CreatePanel("WashProgressFill", wTrack.transform, new Color(0.24f, 0.80f, 0.98f, 1f));
            StretchFull(wFillGo.GetComponent<RectTransform>());
            Image wFill = wFillGo.GetComponent<Image>();
            wFill.sprite = whitePillSprite;
            wFill.type = Image.Type.Filled;
            wFill.fillMethod = Image.FillMethod.Horizontal;
            wFill.fillAmount = 0f;
            sinkSo.FindProperty("washProgressFill").objectReferenceValue = wFill;

            TMP_Text washPct = CreateText("WashPercentText", wTrack.transform, "Malinis", 17f, 10f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(washPct.rectTransform);
            sinkSo.FindProperty("washPercentText").objectReferenceValue = washPct;

            Button scrubBtn = CreateButton("ScrubButton", sinkInner.transform, "Sink Idle", new Vector2(0f, -124f), new Vector2(420f, 66f), new Color(0.14f, 0.62f, 0.86f, 1f), out TMP_Text scrubLbl);
            sinkSo.FindProperty("scrubActionButton").objectReferenceValue = scrubBtn;
            sinkSo.FindProperty("scrubButtonLabel").objectReferenceValue = scrubLbl;

            sinkSo.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("dishwashingSink").objectReferenceValue = sinkStation;

            // =================================================================
            // RIGHT COLUMN (TOP): DEDICATED 4-STEP RICE COOKER STATION (SAINGAN)
            // =================================================================
            GameObject rcPanel = CreateCozyPanel("Zone_RiceCookerStation", parent, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(rcPanel.GetComponent<RectTransform>(), new Vector2(675f, 88f), new Vector2(490f, 378f));

            RiceCookerStation rcStation = rcPanel.AddComponent<RiceCookerStation>();
            SerializedObject rcSo = new SerializedObject(rcStation);
            rcSo.FindProperty("dishwashingSink").objectReferenceValue = sinkStation;
            rcSo.FindProperty("spriteEmpty").objectReferenceValue = riceCookerEmptySprite;
            rcSo.FindProperty("spriteRinsing").objectReferenceValue = riceCookerRinsingSprite;
            rcSo.FindProperty("spriteWaterAdded").objectReferenceValue = riceCookerWaterSprite;
            rcSo.FindProperty("spriteCooking").objectReferenceValue = riceCookerCookingSprite;
            rcSo.FindProperty("spriteDone").objectReferenceValue = riceCookerDoneSprite;
            rcSo.FindProperty("spriteDirtyPot").objectReferenceValue = riceCookerDirtySprite;

            GameObject rcGlow = CreatePanel("RiceCookerHighlightBorder", rcPanel.transform, new Color(0.98f, 0.78f, 0.24f, 0.9f));
            StretchFull(rcGlow.GetComponent<RectTransform>());
            rcGlow.GetComponent<Image>().raycastTarget = false;
            rcGlow.GetComponent<Image>().enabled = false;
            rcSo.FindProperty("stationHighlightBorder").objectReferenceValue = rcGlow.GetComponent<Image>();

            GameObject rcInner = CreatePanel("RiceCookerInnerBody", rcPanel.transform, new Color(0.15f, 0.12f, 0.10f, 0.98f));
            RectTransform rcInRt = rcInner.GetComponent<RectTransform>();
            rcInRt.anchorMin = Vector2.zero;
            rcInRt.anchorMax = Vector2.one;
            rcInRt.offsetMin = new Vector2(6f, 6f);
            rcInRt.offsetMax = new Vector2(-6f, -6f);

            TMP_Text rcHeader = CreateText("RiceCookerTitle", rcInner.transform, "RICE COOKER (SAFE AUTO-COOK)", 20f, 12f, FontStyles.Bold, new Color(1f, 0.88f, 0.46f, 1f), TextAlignmentOptions.Center);
            SetBox(rcHeader.rectTransform, new Vector2(0f, 158f), new Vector2(450f, 30f));

            // 4 Mini Step Pills (1. Bigas -> 2. Hugas -> 3. Tubig -> 4. Auto-Cook)
            string[] rcStepNames = { "1.Bigas", "2.Hugas", "3.Tubig", "4.Cook" };
            SerializedProperty rcDotsProp = rcSo.FindProperty("stepIndicatorDots");
            rcDotsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                GameObject sPill = CreatePanel($"RcStep_{i + 1}", rcInner.transform, new Color(0.28f, 0.24f, 0.22f, 0.9f));
                SetBox(sPill.GetComponent<RectTransform>(), new Vector2(-162f + i * 108f, 120f), new Vector2(98f, 28f));
                TMP_Text spTxt = CreateText("Lbl", sPill.transform, rcStepNames[i], 14f, 9f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(spTxt.rectTransform);
                rcDotsProp.GetArrayElementAtIndex(i).objectReferenceValue = sPill.GetComponent<Image>();
            }

            // Placeholder Rice Cooker Visual (Left)
            GameObject rcArtGo = new GameObject("RiceCookerPlaceholderVisual", typeof(RectTransform), typeof(Image));
            rcArtGo.transform.SetParent(rcInner.transform, false);
            SetBox(rcArtGo.GetComponent<RectTransform>(), new Vector2(-142f, 12f), new Vector2(150f, 150f));
            Image rcArtImg = rcArtGo.GetComponent<Image>();
            rcArtImg.sprite = riceCookerEmptySprite;
            rcArtImg.preserveAspect = true;
            rcArtImg.raycastTarget = false;
            rcSo.FindProperty("cookerVisualImage").objectReferenceValue = rcArtImg;

            // State Badge + Detail + Progress Bar (Right)
            TMP_Text rcBadge = CreateText("StateBadgeText", rcInner.transform, "EMPTY (Clean Pot)", 18f, 11f, FontStyles.Bold, new Color(0.82f, 0.88f, 0.94f, 1f), TextAlignmentOptions.Left);
            SetBox(rcBadge.rectTransform, new Vector2(88f, 68f), new Vector2(266f, 30f));
            rcSo.FindProperty("stateBadgeText").objectReferenceValue = rcBadge;

            TMP_Text rcDetail = CreateText("StatusDetailText", rcInner.transform, "Step 1: Tap Bigas to load inner pot!", 17f, 10f, FontStyles.Normal, new Color(0.95f, 0.92f, 0.84f, 1f), TextAlignmentOptions.Left);
            SetBox(rcDetail.rectTransform, new Vector2(88f, 16f), new Vector2(266f, 68f));
            rcSo.FindProperty("statusDetailText").objectReferenceValue = rcDetail;

            GameObject rcTrack = CreatePanel("RcProgressTrack", rcInner.transform, new Color(0.24f, 0.20f, 0.18f, 1f));
            SetBox(rcTrack.GetComponent<RectTransform>(), new Vector2(88f, -40f), new Vector2(266f, 22f));
            GameObject rcFillGo = CreatePanel("RcProgressFill", rcTrack.transform, new Color(0.96f, 0.74f, 0.20f, 1f));
            StretchFull(rcFillGo.GetComponent<RectTransform>());
            Image rcFill = rcFillGo.GetComponent<Image>();
            rcFill.sprite = whitePillSprite;
            rcFill.type = Image.Type.Filled;
            rcFill.fillMethod = Image.FillMethod.Horizontal;
            rcFill.fillAmount = 0f;
            rcSo.FindProperty("cookProgressFill").objectReferenceValue = rcFill;

            Button rcBtn = CreateButton("RiceCookerActionButton", rcInner.transform, "1. Load Bigas into Pot", new Vector2(0f, -124f), new Vector2(420f, 66f), new Color(0.84f, 0.56f, 0.18f, 1f), out TMP_Text rcBtnLbl);
            rcSo.FindProperty("primaryActionButton").objectReferenceValue = rcBtn;
            rcSo.FindProperty("primaryActionButtonImage").objectReferenceValue = rcBtn.GetComponent<Image>();
            rcSo.FindProperty("primaryActionButtonLabel").objectReferenceValue = rcBtnLbl;

            rcSo.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("riceCookerStation").objectReferenceValue = rcStation;

            so.ApplyModifiedPropertiesWithoutUndo();
            return ctrl;
        }

        private static KarinderyaServingController BuildServingPhaseUI(Transform parent, RectTransform dragOverlayLayer)
        {
            KarinderyaServingController ctrl = parent.gameObject.AddComponent<KarinderyaServingController>();
            SerializedObject so = new SerializedObject(ctrl);

            // Serving Guide Banner (CozyUI Wooden Frame)
            GameObject guideBar = CreateCozyPanel("ServingGuideBanner", parent, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(guideBar.GetComponent<RectTransform>(), new Vector2(0f, 444f), new Vector2(1840f, 76f));

            TMP_Text guideTxt = CreateText("ServingGuideText", guideBar.transform, "SERVING QUOTA (0/24 Dishes): Assemble Plato + Ulam + Kape/Juice on your Serving Tray, then serve!", 22f, 13f, FontStyles.Bold, new Color(1f, 0.92f, 0.62f, 1f), TextAlignmentOptions.Left);
            SetBox(guideTxt.rectTransform, new Vector2(-260f, 0f), new Vector2(1240f, 52f));
            so.FindProperty("servingGuideBannerText").objectReferenceValue = guideTxt;

            TMP_Text statsTxt = CreateText("ServingStatsText", guideBar.transform, "Quota: 0/24 Dishes | Score: 0", 21f, 12f, FontStyles.Bold, new Color(0.45f, 0.94f, 0.60f, 1f), TextAlignmentOptions.Right);
            SetBox(statsTxt.rectTransform, new Vector2(620f, 0f), new Vector2(520f, 52f));
            so.FindProperty("servingStatsText").objectReferenceValue = statsTxt;

            // =================================================================
            // TOP HALF: 3 CUSTOMER SEATS (REUSING HALF-BODY PORTRAITS & EMOJIS)
            // =================================================================
            GameObject custZone = CreatePanel("Zone_CustomerCounter", parent, new Color(0.16f, 0.12f, 0.09f, 0.65f));
            SetBox(custZone.GetComponent<RectTransform>(), new Vector2(0f, 206f), new Vector2(1840f, 366f));
            HorizontalLayoutGroup cHlg = custZone.AddComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 32f;
            cHlg.padding = new RectOffset(24, 24, 16, 16);
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;
            cHlg.childForceExpandWidth = true;
            cHlg.childForceExpandHeight = true;

            // Load Satisfaction.png strictly ordered left-to-right (Happy -> Neutral -> Angry)
            Sprite[] satSprites = SpriteSheetAssetConfigurator.LoadOrderedFrames("Satisfaction.png");
            if (satSprites == null || satSprites.Length == 0)
            {
                satSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/2D Kitchen/Sprite Sheet/Satisfaction.png")
                    .OfType<Sprite>()
                    .OrderBy(s => s.rect.x)
                    .ToArray();
            }
            else
            {
                satSprites = satSprites.OrderBy(s => s.rect.x).ToArray();
            }
            Sprite happyEmoji = satSprites.Length > 0 ? satSprites[0] : null;
            Sprite neutralEmoji = satSprites.Length > 1 ? satSprites[1] : happyEmoji;
            Sprite angryEmoji = satSprites.Length > 2 ? satSprites[2] : neutralEmoji;

            SerializedProperty seatsProp = so.FindProperty("customerSeats");
            seatsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                KarinderyaCustomerSeat seat = BuildCustomerSeat(custZone.transform, i + 1, happyEmoji, neutralEmoji, angryEmoji);
                seatsProp.GetArrayElementAtIndex(i).objectReferenceValue = seat;
            }

            // Populate half-body portrait roster
            string[] portraitPaths =
            {
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Digitan.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Halo.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Macafe.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Scarlet.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Skye.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Spechan.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Teto.png",
                "Assets/GeneratedCarinderia/Portraits/HalfBody_Vulkan.png"
            };
            string[] sukiNames = { "Ate Digitan", "Kuya Halo", "Ate Macafe", "Ate Scarlet", "Kuya Skye", "Ate Spechan", "Ate Teto", "Kuya Vulkan" };
            SerializedProperty rosterProp = so.FindProperty("sukiRoster");
            rosterProp.arraySize = portraitPaths.Length;
            for (int i = 0; i < portraitPaths.Length; i++)
            {
                SerializedProperty el = rosterProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("sukiName").stringValue = sukiNames[i];
                el.FindPropertyRelative("portrait").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(portraitPaths[i]);
            }

            // =================================================================
            // BOTTOM HALF: CARINDERIA COUNTERTOP
            // =================================================================
            GameObject counterArea = CreatePanel("Zone_ServingCountertop", parent, new Color(0.24f, 0.16f, 0.10f, 0.96f));
            SetBox(counterArea.GetComponent<RectTransform>(), new Vector2(0f, -242f), new Vector2(1840f, 496f));
            Sprite matSpr = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/Carinderia_PlasticMat.png");
            if (matSpr != null)
            {
                GameObject mat = CreatePanel("PlasticMatBg", counterArea.transform, new Color(1f, 1f, 1f, 0.25f));
                StretchFull(mat.GetComponent<RectTransform>());
                mat.GetComponent<Image>().sprite = matSpr;
                mat.GetComponent<Image>().raycastTarget = false;
            }

            // LEFT: Warm Food Display Trays (Bandehado — Cooked Shift Dishes Only!)
            GameObject displayBox = CreateCozyPanel("Zone_FoodDisplayTrays", counterArea.transform, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(displayBox.GetComponent<RectTransform>(), new Vector2(-560f, 0f), new Vector2(680f, 456f));
            TMP_Text dispTitle = CreateText("DisplayTitle", displayBox.transform, "BANDEHADO (WARM FOOD DISPLAY TRAYS)", 21f, 13f, FontStyles.Bold, new Color(1f, 0.88f, 0.46f, 1f), TextAlignmentOptions.Center);
            SetBox(dispTitle.rectTransform, new Vector2(0f, 198f), new Vector2(640f, 36f));

            GameObject trayGrid = new GameObject("DisplayTrayGrid", typeof(RectTransform));
            trayGrid.transform.SetParent(displayBox.transform, false);
            SetBox(trayGrid.GetComponent<RectTransform>(), new Vector2(0f, -20f), new Vector2(640f, 384f));
            GridLayoutGroup dGrid = trayGrid.AddComponent<GridLayoutGroup>();
            dGrid.cellSize = new Vector2(306f, 180f);
            dGrid.spacing = new Vector2(18f, 18f);
            dGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            dGrid.constraintCount = 2;

            Sprite trayBaseSpr = bandehadoEmptySprite != null
                ? bandehadoEmptySprite
                : SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Serving Tray/with dish.png");
            SerializedProperty dispProp = so.FindProperty("displayTraySlots");
            dispProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                GameObject dSlot = CreateCozyPanel($"DisplayTraySlot_{i + 1}", trayGrid.transform, cozySimpleWoodSprite, new Color(0.46f, 0.31f, 0.20f, 0.98f), 0.55f);
                Button btn = dSlot.AddComponent<Button>();
                btn.targetGraphic = dSlot.GetComponent<Image>();
                AttachButtonHoverEffect(dSlot, 1.04f, 0.95f);

                GameObject art = new GameObject("TrayArt", typeof(RectTransform), typeof(Image));
                art.transform.SetParent(dSlot.transform, false);
                SetBox(art.GetComponent<RectTransform>(), new Vector2(-80f, 0f), new Vector2(124f, 124f));
                Image artImg = art.GetComponent<Image>();
                artImg.sprite = trayBaseSpr;
                artImg.preserveAspect = true;
                artImg.raycastTarget = false;

                // Real 2D Kitchen dish scoop sprite nestled directly inside the stainless Bandehado tray!
                GameObject badge = new GameObject("DishArtInsideTray", typeof(RectTransform), typeof(Image));
                badge.transform.SetParent(art.transform, false);
                SetBox(badge.GetComponent<RectTransform>(), new Vector2(0f, 4f), new Vector2(92f, 68f));
                Image badgeImg = badge.GetComponent<Image>();
                badgeImg.preserveAspect = true;
                badgeImg.raycastTarget = false;

                TMP_Text dName = CreateText("DishName", dSlot.transform, $"Dish {i + 1}", 23f, 15f, FontStyles.Bold, new Color(1f, 0.96f, 0.86f, 1f), TextAlignmentOptions.Center);
                SetBox(dName.rectTransform, new Vector2(68f, 20f), new Vector2(158f, 58f));

                TMP_Text dHint = CreateText("ScoopHint", dSlot.transform, "Tap to Scoop", 17f, 13f, FontStyles.Bold, new Color(0.56f, 0.98f, 0.68f, 1f), TextAlignmentOptions.Center);
                SetBox(dHint.rectTransform, new Vector2(68f, -40f), new Vector2(158f, 32f));

                SerializedProperty el = dispProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("scoopButton").objectReferenceValue = btn;
                el.FindPropertyRelative("background").objectReferenceValue = dSlot.GetComponent<Image>();
                el.FindPropertyRelative("dishBadgeImage").objectReferenceValue = badgeImg;
                el.FindPropertyRelative("dishNameText").objectReferenceValue = dName;
                el.FindPropertyRelative("scoopHintText").objectReferenceValue = dHint;
            }

            // CENTER: NEW PLATES (PLATO) & SERVING TRAY ASSEMBLY STATION
            GameObject trayZone = CreateCozyPanel("Zone_ServingTrayAndPlates", counterArea.transform, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(trayZone.GetComponent<RectTransform>(), new Vector2(115f, 0f), new Vector2(620f, 456f));
            ServingTrayAssemblyStation trayStation = BuildServingTrayAssembly(trayZone.transform, dragOverlayLayer);
            so.FindProperty("servingTrayAssembly").objectReferenceValue = trayStation;

            // RIGHT: INTERACTIVE VISUAL BEVERAGE DISPENSER COUNTER (Real 2D Kitchen Appliances!)
            GameObject drinkZone = CreateCozyPanel("Zone_ServingDrinkDispenser", counterArea.transform, cozyWoodContainerSprite, Color.white, 0.55f);
            SetBox(drinkZone.GetComponent<RectTransform>(), new Vector2(672f, 0f), new Vector2(456f, 456f));

            TMP_Text drinkTitle = CreateText("DrinkTitle", drinkZone.transform, "INUMIN (TAP DISPENSER)", 20f, 14f, FontStyles.Bold, new Color(0.55f, 0.88f, 1f, 1f), TextAlignmentOptions.Center);
            SetBox(drinkTitle.rectTransform, new Vector2(0f, 198f), new Vector2(420f, 34f));

            // Warm Dark Karinderya Beverage Countertop Shelf behind appliances
            GameObject drinkShelf = CreatePanel("DrinkCounterShelf", drinkZone.transform, new Color(0.16f, 0.11f, 0.08f, 0.90f));
            SetBox(drinkShelf.GetComponent<RectTransform>(), new Vector2(0f, 12f), new Vector2(416f, 296f));
            drinkShelf.GetComponent<Image>().raycastTarget = false;

            GameObject shelfTrim = CreatePanel("DrinkShelfCounterTrim", drinkShelf.transform, new Color(0.32f, 0.21f, 0.14f, 1f));
            SetBox(shelfTrim.GetComponent<RectTransform>(), new Vector2(0f, -108f), new Vector2(416f, 18f));
            shelfTrim.GetComponent<Image>().raycastTarget = false;

            // 1. LEFT APPLIANCE: Interactive Coffee Machine (Coffee.png + live Dispensing.png pour!)
            GameObject kapeGo = CreatePanel("KapeDispenserButton", drinkZone.transform, new Color(1f, 1f, 1f, 0.01f));
            SetBox(kapeGo.GetComponent<RectTransform>(), new Vector2(-138f, 14f), new Vector2(136f, 286f));
            Button kapeBtn = kapeGo.AddComponent<Button>();
            kapeBtn.targetGraphic = kapeGo.GetComponent<Image>();
            kapeBtn.transition = Selectable.Transition.None;
            AttachButtonHoverEffect(kapeGo, 1.06f, 0.94f);

            GameObject kapeIdleGo = new GameObject("KapeMachineVisual", typeof(RectTransform), typeof(Image));
            kapeIdleGo.transform.SetParent(kapeGo.transform, false);
            SetBox(kapeIdleGo.GetComponent<RectTransform>(), new Vector2(0f, 14f), new Vector2(130f, 196f));
            Image kapeIdleImg = kapeIdleGo.GetComponent<Image>();
            kapeIdleImg.sprite = coffeeMachineSprite != null ? coffeeMachineSprite : kapeSprite;
            kapeIdleImg.preserveAspect = true;
            kapeIdleImg.raycastTarget = false;

            UISpriteSheetAnimator kapePourAnim = CreateSpriteAnimator("KapePourAnim", kapeGo.transform, "Assets/2D Kitchen/Coffee Dispenser/Dispensing.png", new Vector2(0f, 12f), new Vector2(126f, 186f), 8f);

            GameObject kapeLabelTag = CreateCozyPanel("KapeLabelTag", kapeGo.transform, cozySimpleWoodSprite, new Color(0.36f, 0.20f, 0.11f, 0.98f), 0.55f);
            SetBox(kapeLabelTag.GetComponent<RectTransform>(), new Vector2(0f, -114f), new Vector2(126f, 38f));
            kapeLabelTag.GetComponent<Image>().raycastTarget = false;
            TMP_Text kapeLbl = CreateText("KapeTagText", kapeLabelTag.transform, "KAPE", 19f, 14f, FontStyles.Bold, new Color(1f, 0.94f, 0.80f, 1f), TextAlignmentOptions.Center);
            StretchFull(kapeLbl.rectTransform);

            GameObject kapeBadge = CreateCozyPanel("KapeFeaturedBadge", kapeGo.transform, cozyLabelYellowSprite, Color.white, 0.5f);
            SetBox(kapeBadge.GetComponent<RectTransform>(), new Vector2(0f, 128f), new Vector2(128f, 28f));
            kapeBadge.GetComponent<Image>().raycastTarget = false;
            TMP_Text kbTxt = CreateText("BadgeTxt", kapeBadge.transform, "ALMUSAL!", 15f, 12f, FontStyles.Bold, new Color(0.22f, 0.12f, 0.04f, 1f), TextAlignmentOptions.Center);
            StretchFull(kbTxt.rectTransform);

            so.FindProperty("kapeDispenserButton").objectReferenceValue = kapeBtn;
            so.FindProperty("kapeIdleVisual").objectReferenceValue = kapeIdleGo;
            so.FindProperty("kapePourAnimator").objectReferenceValue = kapePourAnim;
            so.FindProperty("kapeFeaturedBadge").objectReferenceValue = kapeBadge;

            // 2. RIGHT APPLIANCE: Official Twin Pink (Berry) + Green (Kalamansi) Juice Dispenser Machine!
            if (juiceDispenserMachineSprite != null)
            {
                GameObject twinDispGo = new GameObject("TwinJuiceDispenserMachine", typeof(RectTransform), typeof(Image));
                twinDispGo.transform.SetParent(drinkZone.transform, false);
                SetBox(twinDispGo.GetComponent<RectTransform>(), new Vector2(72f, 52f), new Vector2(266f, 224f));
                Image twinImg = twinDispGo.GetComponent<Image>();
                twinImg.sprite = juiceDispenserMachineSprite;
                twinImg.preserveAspect = true;
                twinImg.raycastTarget = false;
            }

            // 2A. BERRY (Left Pink Tank + Live Pouring Cup Spout!)
            GameObject berryGo = CreatePanel("BerryDispenserButton", drinkZone.transform, new Color(1f, 1f, 1f, 0.01f));
            SetBox(berryGo.GetComponent<RectTransform>(), new Vector2(6f, 14f), new Vector2(130f, 286f));
            Button berryBtn = berryGo.AddComponent<Button>();
            berryBtn.targetGraphic = berryGo.GetComponent<Image>();
            berryBtn.transition = Selectable.Transition.None;
            AttachButtonHoverEffect(berryGo, 1.06f, 0.94f);

            GameObject berryIdleGo = new GameObject("BerryCupIdleVisual", typeof(RectTransform), typeof(Image));
            berryIdleGo.transform.SetParent(berryGo.transform, false);
            SetBox(berryIdleGo.GetComponent<RectTransform>(), new Vector2(0f, -58f), new Vector2(68f, 76f));
            Image berryIdleImg = berryIdleGo.GetComponent<Image>();
            berryIdleImg.sprite = berryCupSprite != null ? berryCupSprite : waterGlassSprite;
            berryIdleImg.preserveAspect = true;
            berryIdleImg.raycastTarget = false;

            UISpriteSheetAnimator berPourAnim = CreateSpriteAnimator("BerryPourAnim", berryGo.transform, "Assets/2D Kitchen/Sprite Sheet/berry.png", new Vector2(0f, -22f), new Vector2(114f, 152f), 8f);

            GameObject berryTag = CreateCozyPanel("BerryLabelTag", berryGo.transform, cozySimpleWoodSprite, new Color(0.76f, 0.22f, 0.44f, 0.98f), 0.55f);
            SetBox(berryTag.GetComponent<RectTransform>(), new Vector2(0f, -114f), new Vector2(124f, 38f));
            berryTag.GetComponent<Image>().raycastTarget = false;
            TMP_Text berryLbl = CreateText("BerryTagText", berryTag.transform, "BERRY", 19f, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(berryLbl.rectTransform);

            so.FindProperty("berryDispenserButton").objectReferenceValue = berryBtn;
            so.FindProperty("berryIdleVisual").objectReferenceValue = berryIdleGo;
            so.FindProperty("berryPourAnimator").objectReferenceValue = berPourAnim;

            // 2B. KALAMANSI (Right Green Tank + Live Pouring Cup Spout!)
            GameObject calGo = CreatePanel("KalamansiDispenserButton", drinkZone.transform, new Color(1f, 1f, 1f, 0.01f));
            SetBox(calGo.GetComponent<RectTransform>(), new Vector2(140f, 14f), new Vector2(130f, 286f));
            Button kalamansiBtn = calGo.AddComponent<Button>();
            kalamansiBtn.targetGraphic = calGo.GetComponent<Image>();
            kalamansiBtn.transition = Selectable.Transition.None;
            AttachButtonHoverEffect(calGo, 1.06f, 0.94f);

            GameObject calIdleGo = new GameObject("KalamansiCupIdleVisual", typeof(RectTransform), typeof(Image));
            calIdleGo.transform.SetParent(calGo.transform, false);
            SetBox(calIdleGo.GetComponent<RectTransform>(), new Vector2(0f, -58f), new Vector2(68f, 76f));
            Image calIdleImg = calIdleGo.GetComponent<Image>();
            calIdleImg.sprite = kalamansiCupSprite != null ? kalamansiCupSprite : waterGlassSprite;
            calIdleImg.preserveAspect = true;
            calIdleImg.raycastTarget = false;

            UISpriteSheetAnimator calPourAnim = CreateSpriteAnimator("KalamansiPourAnim", calGo.transform, "Assets/2D Kitchen/Sprite Sheet/Calamansi.png", new Vector2(0f, -22f), new Vector2(114f, 152f), 8f);

            GameObject calTag = CreateCozyPanel("KalamansiLabelTag", calGo.transform, cozySimpleWoodSprite, new Color(0.16f, 0.54f, 0.28f, 0.98f), 0.55f);
            SetBox(calTag.GetComponent<RectTransform>(), new Vector2(0f, -114f), new Vector2(126f, 38f));
            calTag.GetComponent<Image>().raycastTarget = false;
            TMP_Text calLbl = CreateText("KalamansiTagText", calTag.transform, "KALAMANSI", 17f, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(calLbl.rectTransform);

            so.FindProperty("kalamansiDispenserButton").objectReferenceValue = kalamansiBtn;
            so.FindProperty("kalamansiIdleVisual").objectReferenceValue = calIdleGo;
            so.FindProperty("kalamansiPourAnimator").objectReferenceValue = calPourAnim;

            // Live Drink Pour Progress Bar (reflects Quick-Pour Dispenser upgrade!)
            GameObject pourTrack = CreatePanel("DrinkPourTrack", drinkZone.transform, new Color(0.20f, 0.16f, 0.14f, 1f));
            SetBox(pourTrack.GetComponent<RectTransform>(), new Vector2(0f, -180f), new Vector2(404f, 34f));
            GameObject pourFillGo = CreatePanel("DrinkPourFill", pourTrack.transform, new Color(0.26f, 0.78f, 0.96f, 1f));
            StretchFull(pourFillGo.GetComponent<RectTransform>());
            Image pourFill = pourFillGo.GetComponent<Image>();
            pourFill.sprite = whitePillSprite;
            pourFill.type = Image.Type.Filled;
            pourFill.fillMethod = Image.FillMethod.Horizontal;
            pourFill.fillAmount = 0f;
            so.FindProperty("drinkPourProgressFill").objectReferenceValue = pourFill;

            TMP_Text pourStatus = CreateText("DrinkPourStatusText", pourTrack.transform, "Tap a Dispenser to Pour", 18f, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(pourStatus.rectTransform);
            so.FindProperty("drinkPourStatusText").objectReferenceValue = pourStatus;

            so.ApplyModifiedPropertiesWithoutUndo();
            return ctrl;
        }

        private static ServingTrayAssemblyStation BuildServingTrayAssembly(Transform parent, RectTransform dragOverlayLayer)
        {
            ServingTrayAssemblyStation station = parent.gameObject.AddComponent<ServingTrayAssemblyStation>();
            SerializedObject so = new SerializedObject(station);
            so.FindProperty("dragOverlayLayer").objectReferenceValue = dragOverlayLayer;
            so.FindProperty("kapeMugSprite").objectReferenceValue = kapeSprite;
            so.FindProperty("kalamansiCupSprite").objectReferenceValue = kalamansiCupSprite;
            so.FindProperty("berryCupSprite").objectReferenceValue = berryCupSprite;

            TMP_Text title = CreateText("AssemblyTitle", parent, "PLATO & SERVING TRAY (ASSEMBLE & SERVE)", 20f, 12f, FontStyles.Bold, new Color(0.45f, 0.94f, 0.62f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 198f), new Vector2(580f, 34f));

            // Draggable Serving Tray Card (CozyUI Warm Wood Tray)
            GameObject trayCard = CreateCozyPanel("DraggableServingTray", parent, cozySimpleWoodSprite, new Color(0.86f, 0.72f, 0.56f, 0.98f), 0.55f);
            SetBox(trayCard.GetComponent<RectTransform>(), new Vector2(0f, 36f), new Vector2(552f, 240f));
            CanvasGroup cg = trayCard.AddComponent<CanvasGroup>();
            so.FindProperty("draggableTrayVisual").objectReferenceValue = trayCard.GetComponent<RectTransform>();
            so.FindProperty("draggableCanvasGroup").objectReferenceValue = cg;

            // Plate Visual on Left of Serving Tray
            GameObject plateGo = new GameObject("CleanPlateVisual", typeof(RectTransform), typeof(Image));
            plateGo.transform.SetParent(trayCard.transform, false);
            SetBox(plateGo.GetComponent<RectTransform>(), new Vector2(-118f, 6f), new Vector2(210f, 210f));
            Image pImg = plateGo.GetComponent<Image>();
            pImg.sprite = plateSprite;
            pImg.preserveAspect = true;
            pImg.raycastTarget = false;
            so.FindProperty("plateIconImage").objectReferenceValue = pImg;

            // 3 Plated Dish Slots on Plate (2 Base + 3rd slot unlocked by Large Fiesta Tray!)
            SerializedProperty badgesProp = so.FindProperty("platedDishBadges");
            SerializedProperty iconsProp = so.FindProperty("platedDishIcons");
            SerializedProperty labelsProp = so.FindProperty("platedDishLabels");
            badgesProp.arraySize = 3;
            iconsProp.arraySize = 3;
            labelsProp.arraySize = 3;
            Vector2[] dishSlotPos = { new Vector2(0f, 54f), new Vector2(0f, 0f), new Vector2(0f, -54f) };
            for (int i = 0; i < 3; i++)
            {
                GameObject b = CreateCozyPanel($"PlatedDish_{i + 1}", plateGo.transform, cozyLabelYellowSprite, new Color(0.98f, 0.94f, 0.86f, 0.96f), 0.55f);
                SetBox(b.GetComponent<RectTransform>(), dishSlotPos[i], new Vector2(204f, 46f));
                b.GetComponent<Image>().raycastTarget = false;

                GameObject icoGo = new GameObject("DishSprite", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(b.transform, false);
                SetBox(icoGo.GetComponent<RectTransform>(), new Vector2(-68f, 0f), new Vector2(52f, 38f));
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;

                TMP_Text lbl = CreateText("DishLbl", b.transform, "Dish", 16f, 10f, FontStyles.Bold, new Color(0.16f, 0.09f, 0.04f, 1f), TextAlignmentOptions.Left);
                SetBox(lbl.rectTransform, new Vector2(28f, 0f), new Vector2(132f, 38f));
                b.SetActive(false);
                badgesProp.GetArrayElementAtIndex(i).objectReferenceValue = b.GetComponent<Image>();
                iconsProp.GetArrayElementAtIndex(i).objectReferenceValue = icoImg;
                labelsProp.GetArrayElementAtIndex(i).objectReferenceValue = lbl;
            }

            // Drink Cup Slots on Right of Serving Tray (1 Base + 2nd unlocked by Large Fiesta Tray!)
            GameObject dBadge1 = new GameObject("TrayDrinkBadge_1", typeof(RectTransform), typeof(Image));
            dBadge1.transform.SetParent(trayCard.transform, false);
            SetBox(dBadge1.GetComponent<RectTransform>(), new Vector2(142f, 54f), new Vector2(100f, 92f));
            Image dImg1 = dBadge1.GetComponent<Image>();
            dImg1.sprite = kapeSprite;
            dImg1.preserveAspect = true;
            dImg1.raycastTarget = false;
            TMP_Text dLbl1 = CreateText("DrinkLbl1", dBadge1.transform, "Kape", 15f, 9f, FontStyles.Bold, new Color(0.16f, 0.09f, 0.04f, 1f), TextAlignmentOptions.Center);
            SetBox(dLbl1.rectTransform, new Vector2(0f, -52f), new Vector2(160f, 22f));
            dBadge1.SetActive(false);
            so.FindProperty("drinkCupBadgeImage").objectReferenceValue = dImg1;
            so.FindProperty("drinkBadgeLabel").objectReferenceValue = dLbl1;

            GameObject dBadge2 = new GameObject("TrayDrinkBadge_2", typeof(RectTransform), typeof(Image));
            dBadge2.transform.SetParent(trayCard.transform, false);
            SetBox(dBadge2.GetComponent<RectTransform>(), new Vector2(142f, -56f), new Vector2(100f, 92f));
            Image dImg2 = dBadge2.GetComponent<Image>();
            dImg2.sprite = kalamansiCupSprite != null ? kalamansiCupSprite : kapeSprite;
            dImg2.preserveAspect = true;
            dImg2.raycastTarget = false;
            TMP_Text dLbl2 = CreateText("DrinkLbl2", dBadge2.transform, "", 15f, 9f, FontStyles.Bold, new Color(0.16f, 0.09f, 0.04f, 1f), TextAlignmentOptions.Center);
            SetBox(dLbl2.rectTransform, new Vector2(0f, -52f), new Vector2(160f, 22f));
            dBadge2.SetActive(false);
            so.FindProperty("secondDrinkCupBadgeImage").objectReferenceValue = dImg2;
            so.FindProperty("secondDrinkBadgeLabel").objectReferenceValue = dLbl2;

            TMP_Text summary = CreateText("TraySummaryText", parent, "Tap a Plate (Plato) or Display Dish to assemble!", 18f, 11f, FontStyles.Bold, new Color(0.96f, 0.92f, 0.84f, 1f), TextAlignmentOptions.Center);
            SetBox(summary.rectTransform, new Vector2(0f, -118f), new Vector2(560f, 52f));
            so.FindProperty("traySummaryText").objectReferenceValue = summary;

            Button grabPlateBtn = CreateButton("GrabPlateButton", parent, "+ Grab Plate (Plato)", new Vector2(-132f, -182f), new Vector2(286f, 58f), new Color(0.24f, 0.62f, 0.88f, 1f), out TMP_Text grabLbl);
            grabLbl.fontSizeMax = 20f;
            grabLbl.textWrappingMode = TextWrappingModes.NoWrap;
            so.FindProperty("grabPlateButton").objectReferenceValue = grabPlateBtn;

            Button clearBtn = CreateButton("ClearTrayButton", parent, "Clear Tray", new Vector2(156f, -182f), new Vector2(238f, 58f), new Color(0.76f, 0.28f, 0.24f, 1f), out TMP_Text clearLbl);
            clearLbl.fontSizeMax = 20f;
            clearLbl.textWrappingMode = TextWrappingModes.NoWrap;
            if (trashClosedSprite != null)
            {
                GameObject trashIco = new GameObject("TrashCanIcon", typeof(RectTransform), typeof(Image));
                trashIco.transform.SetParent(clearBtn.transform, false);
                SetBox(trashIco.GetComponent<RectTransform>(), new Vector2(-84f, 0f), new Vector2(44f, 46f));
                Image tImg = trashIco.GetComponent<Image>();
                tImg.sprite = trashClosedSprite;
                tImg.preserveAspect = true;
                tImg.raycastTarget = false;
                clearLbl.rectTransform.offsetMin = new Vector2(54f, 6f);
                so.FindProperty("clearTrashIconImage").objectReferenceValue = tImg;
                so.FindProperty("trashClosedSprite").objectReferenceValue = trashClosedSprite;
                so.FindProperty("trashOpenSprite").objectReferenceValue = trashOpenSprite;
            }
            so.FindProperty("clearTrayButton").objectReferenceValue = clearBtn;

            so.ApplyModifiedPropertiesWithoutUndo();
            return station;
        }

        private static KarinderyaCustomerSeat BuildCustomerSeat(Transform parent, int index, Sprite happy, Sprite neutral, Sprite angry)
        {
            GameObject seatGo = CreatePanel($"CustomerSeat_{index}", parent, new Color(0.20f, 0.15f, 0.12f, 0.85f));
            KarinderyaCustomerSeat seat = seatGo.AddComponent<KarinderyaCustomerSeat>();
            SerializedObject so = new SerializedObject(seat);
            so.FindProperty("seatIndex").intValue = index;
            so.FindProperty("seatBackground").objectReferenceValue = seatGo.GetComponent<Image>();

            GameObject glow = CreatePanel("MatchGlowBorder", seatGo.transform, new Color(0.28f, 0.90f, 0.48f, 0.9f));
            StretchFull(glow.GetComponent<RectTransform>());
            glow.GetComponent<Image>().raycastTarget = false;
            glow.GetComponent<Image>().enabled = false;
            so.FindProperty("matchGlowBorder").objectReferenceValue = glow.GetComponent<Image>();

            GameObject inner = CreatePanel("SeatInner", seatGo.transform, new Color(0.18f, 0.14f, 0.11f, 0.96f));
            RectTransform inRt = inner.GetComponent<RectTransform>();
            inRt.anchorMin = Vector2.zero;
            inRt.anchorMax = Vector2.one;
            inRt.offsetMin = new Vector2(6f, 6f);
            inRt.offsetMax = new Vector2(-6f, -6f);
            inner.GetComponent<Image>().raycastTarget = false;

            GameObject content = new GameObject("CustomerContent", typeof(RectTransform));
            content.transform.SetParent(inner.transform, false);
            StretchFull(content.GetComponent<RectTransform>());
            so.FindProperty("customerContentRoot").objectReferenceValue = content;

            // Left: Half-Body Portrait + Name + Compact Patience Seconds Pill
            GameObject portGo = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
            portGo.transform.SetParent(content.transform, false);
            SetBox(portGo.GetComponent<RectTransform>(), new Vector2(-172f, 22f), new Vector2(194f, 232f));
            Image portImg = portGo.GetComponent<Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;
            so.FindProperty("portraitImage").objectReferenceValue = portImg;

            TMP_Text nameTxt = CreateText("CustomerName", content.transform, $"Suki #{index}", 20f, 13f, FontStyles.Bold, new Color(1f, 0.90f, 0.62f, 1f), TextAlignmentOptions.Center);
            SetBox(nameTxt.rectTransform, new Vector2(-172f, -108f), new Vector2(198f, 30f));
            so.FindProperty("customerNameText").objectReferenceValue = nameTxt;

            GameObject pSecPill = CreatePanel("PatienceSecondsPill", content.transform, new Color(0.11f, 0.08f, 0.06f, 0.92f));
            SetBox(pSecPill.GetComponent<RectTransform>(), new Vector2(-172f, -138f), new Vector2(138f, 26f));
            TMP_Text pTxt = CreateText("PatienceText", pSecPill.transform, "75s", 16f, 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            pTxt.fontSizeMax = 16f;
            pTxt.fontSizeMin = 11f;
            StretchFull(pTxt.rectTransform);
            so.FindProperty("patienceText").objectReferenceValue = pTxt;

            // Right: Remade Customer Order Card (Assets/2D Kitchen/Customer Order.png — 3 Structured Rows + Checkmarks + Vertical Patience Bar!)
            Sprite roundedUi = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite knobUi = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            GameObject bubble = CreatePanel("OrderBubble", content.transform, Color.white);
            SetBox(bubble.GetComponent<RectTransform>(), new Vector2(96f, 4f), new Vector2(338f, 298f));
            Image bubbleImg = bubble.GetComponent<Image>();
            if (orderBubbleSprite != null)
            {
                bubbleImg.sprite = orderBubbleSprite;
                bubbleImg.type = Image.Type.Simple;
                bubbleImg.color = Color.white;
            }
            else
            {
                bubbleImg.color = new Color(0.98f, 0.97f, 0.94f, 0.99f);
            }
            bubbleImg.raycastTarget = false;

            so.FindProperty("kapeOrderSprite").objectReferenceValue = kapeSprite;
            so.FindProperty("kalamansiOrderSprite").objectReferenceValue = kalamansiCupSprite;
            so.FindProperty("berryOrderSprite").objectReferenceValue = berryCupSprite;

            // Exact normalized anchors measured directly from Customer Order.png (Customer Order_0: 415x438)
            Vector2[] rowYBounds =
            {
                new Vector2(0.646f, 0.934f), // Row 0 (Top)
                new Vector2(0.361f, 0.614f), // Row 1 (Middle)
                new Vector2(0.078f, 0.329f)  // Row 2 (Bottom)
            };
            Vector2[] iconXBounds =
            {
                new Vector2(0.156f, 0.394f), // Row 0 square icon frame
                new Vector2(0.156f, 0.356f), // Row 1 square icon frame
                new Vector2(0.156f, 0.356f)  // Row 2 square icon frame
            };
            Vector2[] textXBounds =
            {
                new Vector2(0.415f, 0.728f),
                new Vector2(0.378f, 0.728f),
                new Vector2(0.378f, 0.728f)
            };
            Vector2[] circleYBounds =
            {
                new Vector2(0.746f, 0.831f),
                new Vector2(0.445f, 0.530f),
                new Vector2(0.162f, 0.247f)
            };

            SerializedProperty rowsProp = so.FindProperty("orderRows");
            rowsProp.arraySize = 3;
            for (int r = 0; r < 3; r++)
            {
                // Clean white mask covering unused dashed rows (matches 2-item right card in reference!)
                GameObject maskGo = CreatePanel($"OrderRowMask_{r + 1}", bubble.transform, Color.white);
                RectTransform maskRt = maskGo.GetComponent<RectTransform>();
                maskRt.anchorMin = new Vector2(0.118f, rowYBounds[r].x - 0.012f);
                maskRt.anchorMax = new Vector2(0.885f, rowYBounds[r].y + 0.012f);
                maskRt.offsetMin = Vector2.zero;
                maskRt.offsetMax = Vector2.zero;
                maskGo.GetComponent<Image>().raycastTarget = false;
                maskGo.SetActive(false);

                // Active Row Container
                GameObject rowGo = new GameObject($"OrderRow_{r + 1}", typeof(RectTransform));
                rowGo.transform.SetParent(bubble.transform, false);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0f, 0f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.offsetMin = Vector2.zero;
                rowRt.offsetMax = Vector2.zero;

                // Subtle color-coded card surface tint inside the dashed frame
                GameObject tintGo = CreatePanel("RowTint", rowGo.transform, new Color(1f, 0.95f, 0.88f, 0.35f));
                RectTransform tintRt = tintGo.GetComponent<RectTransform>();
                tintRt.anchorMin = new Vector2(0.130f, rowYBounds[r].x + 0.008f);
                tintRt.anchorMax = new Vector2(0.870f, rowYBounds[r].y - 0.008f);
                tintRt.offsetMin = Vector2.zero;
                tintRt.offsetMax = Vector2.zero;
                Image tintImg = tintGo.GetComponent<Image>();
                if (roundedUi != null) { tintImg.sprite = roundedUi; tintImg.type = Image.Type.Sliced; }
                tintImg.raycastTarget = false;

                // Item Icon strictly centered inside the rounded white icon box
                GameObject icoGo = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(rowGo.transform, false);
                RectTransform icoRt = icoGo.GetComponent<RectTransform>();
                icoRt.anchorMin = new Vector2(iconXBounds[r].x, rowYBounds[r].x + 0.032f);
                icoRt.anchorMax = new Vector2(iconXBounds[r].y, rowYBounds[r].y - 0.032f);
                icoRt.offsetMin = new Vector2(5f, 5f);
                icoRt.offsetMax = new Vector2(-5f, -5f);
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;

                float rowH = rowYBounds[r].y - rowYBounds[r].x;
                // Dish / Drink Title (top band of text column)
                TMP_Text titleTxt = CreateText("ItemTitle", rowGo.transform, "Sinangag", 18f, 12f, FontStyles.Bold, new Color(0.28f, 0.14f, 0.05f, 1f), TextAlignmentOptions.Left);
                titleTxt.fontSizeMax = 17f;
                titleTxt.fontSizeMin = 11f;
                titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform tRt = titleTxt.rectTransform;
                tRt.anchorMin = new Vector2(textXBounds[r].x, rowYBounds[r].x + rowH * 0.56f);
                tRt.anchorMax = new Vector2(textXBounds[r].y, rowYBounds[r].y - rowH * 0.06f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;

                // Subtle Helper Subtitle (middle band of text column)
                TMP_Text subTxt = CreateText("ItemSubtitle", rowGo.transform, "Garlic Fried Rice", 12f, 9f, FontStyles.Normal, new Color(0.46f, 0.30f, 0.18f, 1f), TextAlignmentOptions.Left);
                subTxt.fontSizeMax = 12f;
                subTxt.fontSizeMin = 9f;
                subTxt.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform sRt = subTxt.rectTransform;
                sRt.anchorMin = new Vector2(textXBounds[r].x, rowYBounds[r].x + rowH * 0.33f);
                sRt.anchorMax = new Vector2(textXBounds[r].y, rowYBounds[r].x + rowH * 0.57f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;

                // Color-Coded Category Pill Badge (PAN / POT / RICE / COFFEE / DRINK)
                GameObject pillGo = CreatePanel("CategoryPill", rowGo.transform, new Color(0.90f, 0.36f, 0.08f, 1f));
                RectTransform pRt = pillGo.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(textXBounds[r].x, rowYBounds[r].x + rowH * 0.08f);
                pRt.anchorMax = new Vector2(Mathf.Lerp(textXBounds[r].x, textXBounds[r].y, 0.72f), rowYBounds[r].x + rowH * 0.31f);
                pRt.offsetMin = Vector2.zero;
                pRt.offsetMax = Vector2.zero;
                Image pillImg = pillGo.GetComponent<Image>();
                if (roundedUi != null) { pillImg.sprite = roundedUi; pillImg.type = Image.Type.Sliced; }
                pillImg.raycastTarget = false;

                TMP_Text pillTxt = CreateText("CategoryLabel", pillGo.transform, "PAN", 11f, 8f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                pillTxt.fontSizeMax = 11f;
                pillTxt.fontSizeMin = 8f;
                pillTxt.textWrappingMode = TextWrappingModes.NoWrap;
                StretchFull(pillTxt.rectTransform);

                // Live Checkmark Circle Overlay (snapped directly over Customer Order.png's right circle!)
                GameObject chkBgGo = CreatePanel("CheckCircleBg", rowGo.transform, new Color(0.86f, 0.90f, 0.94f, 0.01f));
                RectTransform cbRt = chkBgGo.GetComponent<RectTransform>();
                cbRt.anchorMin = new Vector2(0.742f, circleYBounds[r].x);
                cbRt.anchorMax = new Vector2(0.846f, circleYBounds[r].y);
                cbRt.offsetMin = Vector2.zero;
                cbRt.offsetMax = Vector2.zero;
                Image chkBgImg = chkBgGo.GetComponent<Image>();
                if (knobUi != null) chkBgImg.sprite = knobUi;
                chkBgImg.preserveAspect = true;
                chkBgImg.raycastTarget = false;

                GameObject chkIcoGo = new GameObject("CheckMarkIcon", typeof(RectTransform), typeof(Image));
                chkIcoGo.transform.SetParent(chkBgGo.transform, false);
                RectTransform ciRt = chkIcoGo.GetComponent<RectTransform>();
                ciRt.anchorMin = new Vector2(0.18f, 0.18f);
                ciRt.anchorMax = new Vector2(0.82f, 0.82f);
                ciRt.offsetMin = Vector2.zero;
                ciRt.offsetMax = Vector2.zero;
                Image chkIcoImg = chkIcoGo.GetComponent<Image>();
                chkIcoImg.sprite = checkSprite;
                chkIcoImg.color = Color.white;
                chkIcoImg.preserveAspect = true;
                chkIcoImg.raycastTarget = false;
                chkIcoImg.enabled = false;

                SerializedProperty rowEl = rowsProp.GetArrayElementAtIndex(r);
                rowEl.FindPropertyRelative("rowRoot").objectReferenceValue = rowGo;
                rowEl.FindPropertyRelative("emptyMask").objectReferenceValue = maskGo;
                rowEl.FindPropertyRelative("rowCardTint").objectReferenceValue = tintImg;
                rowEl.FindPropertyRelative("itemIcon").objectReferenceValue = icoImg;
                rowEl.FindPropertyRelative("titleText").objectReferenceValue = titleTxt;
                rowEl.FindPropertyRelative("subtitleText").objectReferenceValue = subTxt;
                rowEl.FindPropertyRelative("categoryPillBg").objectReferenceValue = pillImg;
                rowEl.FindPropertyRelative("categoryPillText").objectReferenceValue = pillTxt;
                rowEl.FindPropertyRelative("checkCircleBg").objectReferenceValue = chkBgImg;
                rowEl.FindPropertyRelative("checkMarkIcon").objectReferenceValue = chkIcoImg;
            }

            // Vertical Patience Bar cleanly aligned over Customer Order.png's right edge strip!
            GameObject pTrack = CreatePanel("PatienceVerticalTrack", bubble.transform, new Color(0.89f, 0.90f, 0.92f, 1f));
            RectTransform ptRt = pTrack.GetComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(0.908f, 0.080f);
            ptRt.anchorMax = new Vector2(0.954f, 0.922f);
            ptRt.offsetMin = Vector2.zero;
            ptRt.offsetMax = Vector2.zero;
            Image ptImg = pTrack.GetComponent<Image>();
            if (roundedUi != null) { ptImg.sprite = roundedUi; ptImg.type = Image.Type.Sliced; }
            ptImg.raycastTarget = false;

            GameObject pFillGo = CreatePanel("PatienceVerticalFill", pTrack.transform, new Color(0.22f, 0.80f, 0.44f, 1f));
            StretchFull(pFillGo.GetComponent<RectTransform>());
            Image pFill = pFillGo.GetComponent<Image>();
            pFill.sprite = whitePillSprite;
            pFill.type = Image.Type.Filled;
            pFill.fillMethod = Image.FillMethod.Vertical;
            pFill.fillOrigin = 0; // Bottom-to-top draining bar just like the reference image!
            pFill.raycastTarget = false;
            so.FindProperty("patienceBarFill").objectReferenceValue = pFill;

            // Satisfaction Emoji Popup (over portrait top-left)
            GameObject emoGo = new GameObject("SatisfactionEmoji", typeof(RectTransform), typeof(Image));
            emoGo.transform.SetParent(inner.transform, false);
            SetBox(emoGo.GetComponent<RectTransform>(), new Vector2(-172f, 92f), new Vector2(92f, 92f));
            Image emoImg = emoGo.GetComponent<Image>();
            emoImg.sprite = happy;
            emoImg.preserveAspect = true;
            emoImg.raycastTarget = false;
            emoGo.SetActive(false);

            so.FindProperty("emojiRoot").objectReferenceValue = emoGo;
            so.FindProperty("emojiImage").objectReferenceValue = emoImg;
            so.FindProperty("happyEmojiSprite").objectReferenceValue = happy;
            so.FindProperty("neutralEmojiSprite").objectReferenceValue = neutral;
            so.FindProperty("angryEmojiSprite").objectReferenceValue = angry;

            so.ApplyModifiedPropertiesWithoutUndo();
            return seat;
        }

        private static GameObject BuildShiftSelectOverlay(Transform parent, SerializedObject mgrSo)
        {
            GameObject root = CreatePanel("Overlay_KarinderyaShiftSelect", parent, new Color(0.08f, 0.06f, 0.05f, 0.94f));
            StretchFull(root.GetComponent<RectTransform>());

            TMP_Text title = CreateText("Title", root.transform, "Select Shift to start Preppin & Cooking", 42f, 22f, FontStyles.Bold, new Color(1f, 0.90f, 0.56f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 412f), new Vector2(1500f, 58f));

            TMP_Text sub = CreateText("Subtitle", root.transform, "Phase 1: 3-Min Kitchen Mode (Rice Cooker, Prep & Dishwashing)   ->   Phase 2: Serve 24 Dishes within 3:00!", 23f, 13f, FontStyles.Normal, new Color(0.90f, 0.86f, 0.78f, 1f), TextAlignmentOptions.Center);
            SetBox(sub.rectTransform, new Vector2(0f, 360f), new Vector2(1600f, 36f));

            TMP_Text spText = CreateText("ShiftSelectSkillPoints", root.transform, "Skill Points: 0 SP   |   Stars: 0/9", 24f, 14f, FontStyles.Bold, new Color(0.98f, 0.86f, 0.34f, 1f), TextAlignmentOptions.Center);
            SetBox(spText.rectTransform, new Vector2(0f, 318f), new Vector2(900f, 34f));
            mgrSo.FindProperty("shiftSelectSkillPointsText").objectReferenceValue = spText;

            GameObject row = new GameObject("KarinderyaShiftCards", typeof(RectTransform));
            row.transform.SetParent(root.transform, false);
            SetBox(row.GetComponent<RectTransform>(), new Vector2(0f, 4f), new Vector2(1740f, 540f));
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 32f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Sprite starEmpty = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/UI_StarEmpty.png");
            KarinderyaShift[] shifts = { KarinderyaShift.Almusal, KarinderyaShift.Tanghalian, KarinderyaShift.Hapunan };
            SerializedProperty cardsProp = mgrSo.FindProperty("shiftCards");
            cardsProp.arraySize = 3;

            for (int i = 0; i < 3; i++)
            {
                GameObject card = CreateCozyPanel($"KarinderyaShiftCard_{shifts[i]}", row.transform, cozyWoodContainerSprite, Color.white, 0.50f);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = card.GetComponent<Image>();
                AttachButtonHoverEffect(card, 1.03f, 0.97f);

                TMP_Text sTitle = CreateText("Title", card.transform, KarinderyaRecipeCatalog.GetShiftTitle(shifts[i]), 35f, 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                SetBox(sTitle.rectTransform, new Vector2(0f, 174f), new Vector2(490f, 52f));

                // 3 Earned Stars Row
                SerializedProperty el = cardsProp.GetArrayElementAtIndex(i);
                SerializedProperty cardStarsProp = el.FindPropertyRelative("bestStarImages");
                cardStarsProp.arraySize = 3;
                for (int s = 0; s < 3; s++)
                {
                    GameObject stGo = new GameObject($"ShiftStar_{s + 1}", typeof(RectTransform), typeof(Image));
                    stGo.transform.SetParent(card.transform, false);
                    SetBox(stGo.GetComponent<RectTransform>(), new Vector2((s - 1) * 58f, 114f), new Vector2(44f, 44f));
                    Image stImg = stGo.GetComponent<Image>();
                    stImg.sprite = starEmpty;
                    stImg.preserveAspect = true;
                    stImg.raycastTarget = false;
                    cardStarsProp.GetArrayElementAtIndex(s).objectReferenceValue = stImg;
                }

                TMP_Text sMenu = CreateText("MenuPreview", card.transform, KarinderyaRecipeCatalog.GetShiftMenuSummary(shifts[i]), 21f, 13f, FontStyles.Normal, new Color(0.95f, 0.88f, 0.72f, 1f), TextAlignmentOptions.Center);
                SetBox(sMenu.rectTransform, new Vector2(0f, 12f), new Vector2(480f, 116f));

                TMP_Text sStatus = CreateText("StatusText", card.transform, "UNLOCKED", 21f, 12f, FontStyles.Bold, new Color(0.98f, 0.84f, 0.34f, 1f), TextAlignmentOptions.Center);
                SetBox(sStatus.rectTransform, new Vector2(0f, -104f), new Vector2(480f, 52f));

                GameObject playPill = CreateCozyPanel("StartPill", card.transform, cozyButtonSprite, new Color(0.20f, 0.72f, 0.40f, 1f), 0.55f);
                SetBox(playPill.GetComponent<RectTransform>(), new Vector2(0f, -192f), new Vector2(360f, 64f));
                TMP_Text playLbl = CreateText("StartLbl", playPill.transform, "START SHIFT", 24f, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(playLbl.rectTransform);

                GameObject doneBadge = CreateCozyPanel("DoneBadge", card.transform, cozyLabelGreenSprite, Color.white, 0.5f);
                SetBox(doneBadge.GetComponent<RectTransform>(), new Vector2(170f, 224f), new Vector2(150f, 40f));
                TMP_Text dl = CreateText("DoneLbl", doneBadge.transform, "CLEARED ✓", 18f, 11f, FontStyles.Bold, new Color(0.10f, 0.24f, 0.12f, 1f), TextAlignmentOptions.Center);
                StretchFull(dl.rectTransform);
                doneBadge.SetActive(false);

                GameObject lockOv = CreatePanel("LockOverlay", card.transform, new Color(0.06f, 0.06f, 0.08f, 0.80f));
                StretchFull(lockOv.GetComponent<RectTransform>());
                if (lockSprite != null)
                {
                    GameObject li = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
                    li.transform.SetParent(lockOv.transform, false);
                    SetBox(li.GetComponent<RectTransform>(), new Vector2(0f, 36f), new Vector2(88f, 88f));
                    li.GetComponent<Image>().sprite = lockSprite;
                    li.GetComponent<Image>().color = new Color(0.96f, 0.78f, 0.30f, 1f);
                }
                TMP_Text lt = CreateText("LockText", lockOv.transform, "Clear previous shift to unlock", 22f, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                SetBox(lt.rectTransform, new Vector2(0f, -44f), new Vector2(440f, 54f));
                lockOv.SetActive(false);

                el.FindPropertyRelative("shift").enumValueIndex = (int)shifts[i];
                el.FindPropertyRelative("selectButton").objectReferenceValue = btn;
                el.FindPropertyRelative("cardBackground").objectReferenceValue = card.GetComponent<Image>();
                el.FindPropertyRelative("titleText").objectReferenceValue = sTitle;
                el.FindPropertyRelative("menuPreviewText").objectReferenceValue = sMenu;
                el.FindPropertyRelative("statusText").objectReferenceValue = sStatus;
                el.FindPropertyRelative("lockOverlay").objectReferenceValue = lockOv;
                el.FindPropertyRelative("completedBadge").objectReferenceValue = doneBadge;
            }

            Button backHubBtn = CreateButton("BackToClassicShiftBtn", root.transform, "<- Select Time of Day", new Vector2(-620f, -386f), new Vector2(330f, 64f), new Color(0.58f, 0.40f, 0.28f, 1f), out _);
            mgrSo.FindProperty("backToShiftHubButton").objectReferenceValue = backHubBtn;

            Button shopBtn = CreateButton("ShiftOverlayUpgradeShopBtn", root.transform, "Star Upgrade Shop", new Vector2(-210f, -386f), new Vector2(340f, 66f), new Color(0.92f, 0.68f, 0.20f, 1f), out _);
            mgrSo.FindProperty("shiftSelectUpgradeShopButton").objectReferenceValue = shopBtn;

            Button unlockDemoBtn = CreateButton("UnlockAllDemoBtn", root.transform, "Unlock All (Demo)", new Vector2(200f, -386f), new Vector2(320f, 64f), new Color(0.28f, 0.56f, 0.86f, 1f), out _);
            mgrSo.FindProperty("unlockAllDemoButton").objectReferenceValue = unlockDemoBtn;

            Button mainBtn = CreateButton("BackToMainMenuBtn", root.transform, "Main Menu", new Vector2(600f, -386f), new Vector2(280f, 64f), new Color(0.72f, 0.30f, 0.26f, 1f), out _);
            mgrSo.FindProperty("backToMainMenuButton").objectReferenceValue = mainBtn;

            return root;
        }

        private static GameObject BuildPhaseTransitionCard(Transform parent, SerializedObject mgrSo)
        {
            GameObject root = CreatePanel("Overlay_PhaseTransition", parent, new Color(0f, 0f, 0f, 0.84f));
            StretchFull(root.GetComponent<RectTransform>());

            GameObject card = CreateCozyPanel("TransitionCard", root.transform, cozyWoodContainerSprite, Color.white, 0.45f);
            SetBox(card.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1080f, 560f));

            TMP_Text title = CreateText("TransitionTitle", card.transform, "Handa na ang Karinderya!", 42f, 22f, FontStyles.Bold, new Color(0.45f, 0.96f, 0.62f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 190f), new Vector2(960f, 62f));
            mgrSo.FindProperty("transitionTitleText").objectReferenceValue = title;

            TMP_Text summary = CreateText("TransitionSummary", card.transform, "All shift dishes are cooked and placed in the Bandehado display trays!", 24f, 14f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center);
            SetBox(summary.rectTransform, new Vector2(0f, 22f), new Vector2(940f, 220f));
            mgrSo.FindProperty("transitionSummaryText").objectReferenceValue = summary;

            Button startServBtn = CreateButton("StartServingPhaseBtn", card.transform, "SIMULAN ANG SERVING MODE (24 DISHES) ->", new Vector2(0f, -172f), new Vector2(660f, 80f), new Color(0.20f, 0.74f, 0.40f, 1f), out _);
            mgrSo.FindProperty("startServingPhaseButton").objectReferenceValue = startServBtn;

            return root;
        }

        private static GameObject BuildResultsModal(Transform parent, SerializedObject mgrSo)
        {
            GameObject root = CreatePanel("Overlay_Results", parent, new Color(0f, 0f, 0f, 0.84f));
            StretchFull(root.GetComponent<RectTransform>());

            GameObject card = CreateCozyPanel("ResultsCard", root.transform, cozyWoodContainerSprite, Color.white, 0.42f);
            SetBox(card.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1180f, 740f));

            TMP_Text title = CreateText("ResultsTitle", card.transform, "Shift Complete!", 38f, 20f, FontStyles.Bold, new Color(0.98f, 0.80f, 0.24f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 294f), new Vector2(1060f, 56f));
            mgrSo.FindProperty("resultsTitleText").objectReferenceValue = title;

            Sprite starFilled = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/UI_StarFilled.png");
            Sprite starEmpty = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/UI_StarEmpty.png");
            mgrSo.FindProperty("starFilledSprite").objectReferenceValue = starFilled;
            mgrSo.FindProperty("starEmptySprite").objectReferenceValue = starEmpty;

            SerializedProperty starsProp = mgrSo.FindProperty("resultsStarImages");
            starsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                GameObject sGo = new GameObject($"Star_{i + 1}", typeof(RectTransform), typeof(Image));
                sGo.transform.SetParent(card.transform, false);
                SetBox(sGo.GetComponent<RectTransform>(), new Vector2((i - 1) * 116f, 204f), new Vector2(92f, 92f));
                Image sImg = sGo.GetComponent<Image>();
                sImg.sprite = starEmpty;
                sImg.preserveAspect = true;
                starsProp.GetArrayElementAtIndex(i).objectReferenceValue = sImg;
            }

            // Skill Points Earned Banner (1 SP per Star!)
            GameObject spBanner = CreateCozyPanel("SkillPointsEarnedBanner", card.transform, cozySimpleWoodSprite, new Color(0.24f, 0.16f, 0.10f, 0.96f), 0.55f);
            SetBox(spBanner.GetComponent<RectTransform>(), new Vector2(0f, 118f), new Vector2(980f, 48f));
            TMP_Text spResTxt = CreateText("ResultsSkillPointsText", spBanner.transform, "+0 Skill Points Earned  |  Available SP: 0", 24f, 13f, FontStyles.Bold, new Color(0.98f, 0.86f, 0.34f, 1f), TextAlignmentOptions.Center);
            StretchFull(spResTxt.rectTransform);
            mgrSo.FindProperty("resultsSkillPointsText").objectReferenceValue = spResTxt;

            TMP_Text breakdown = CreateText("ResultsBreakdown", card.transform, "Breakdown", 21f, 12f, FontStyles.Normal, new Color(0.95f, 0.92f, 0.86f, 1f), TextAlignmentOptions.Center);
            SetBox(breakdown.rectTransform, new Vector2(0f, -6f), new Vector2(1040f, 168f));
            mgrSo.FindProperty("resultsBreakdownText").objectReferenceValue = breakdown;

            TMP_Text finalScore = CreateText("ResultsFinalScore", card.transform, "Total Score: 0", 34f, 18f, FontStyles.Bold, new Color(0.45f, 0.96f, 0.62f, 1f), TextAlignmentOptions.Center);
            SetBox(finalScore.rectTransform, new Vector2(0f, -138f), new Vector2(880f, 50f));
            mgrSo.FindProperty("resultsFinalScoreText").objectReferenceValue = finalScore;

            Button shopBtn = CreateButton("ResultsUpgradeShopBtn", card.transform, "Upgrade Shop", new Vector2(-380f, -258f), new Vector2(280f, 68f), new Color(0.94f, 0.68f, 0.18f, 1f), out TMP_Text shopLbl);
            mgrSo.FindProperty("resultsUpgradeShopButton").objectReferenceValue = shopBtn;
            mgrSo.FindProperty("resultsUpgradeShopLabel").objectReferenceValue = shopLbl;

            Button nextBtn = CreateButton("ResultsChooseShiftBtn", card.transform, "Select Time of Day", new Vector2(-62f, -258f), new Vector2(310f, 68f), new Color(0.20f, 0.72f, 0.40f, 1f), out TMP_Text nextLbl);
            mgrSo.FindProperty("resultsNextOrBackButton").objectReferenceValue = nextBtn;
            mgrSo.FindProperty("resultsNextOrBackLabel").objectReferenceValue = nextLbl;

            Button replayBtn = CreateButton("ResultsReplayBtn", card.transform, "Replay Shift", new Vector2(226f, -258f), new Vector2(220f, 68f), new Color(0.86f, 0.52f, 0.20f, 1f), out _);
            mgrSo.FindProperty("resultsReplayButton").objectReferenceValue = replayBtn;

            Button menuBtn = CreateButton("ResultsMainMenuBtn", card.transform, "Main Menu", new Vector2(448f, -258f), new Vector2(190f, 68f), new Color(0.60f, 0.34f, 0.26f, 1f), out _);
            mgrSo.FindProperty("resultsMainMenuButton").objectReferenceValue = menuBtn;

            return root;
        }

        private static GameObject BuildPauseModal(Transform parent, SerializedObject mgrSo)
        {
            GameObject root = CreatePanel("Modal_Pause", parent, new Color(0f, 0f, 0f, 0.78f));
            StretchFull(root.GetComponent<RectTransform>());

            GameObject card = CreateCozyPanel("PauseCard", root.transform, cozyWoodContainerSprite, Color.white, 0.45f);
            SetBox(card.GetComponent<RectTransform>(), Vector2.zero, new Vector2(700f, 700f));

            TMP_Text title = CreateText("PauseTitle", card.transform, "PAUSED", 38f, 20f, FontStyles.Bold, new Color(1f, 0.90f, 0.56f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 286f), new Vector2(540f, 52f));

            // Migrated Audio Volume Sliders (Master / Music / SFX)
            Slider masterSlider = CreateVolumeSliderRow("MasterVolumeRow", card.transform, "Master Volume", new Vector2(0f, 206f));
            Slider musicSlider = CreateVolumeSliderRow("MusicVolumeRow", card.transform, "Music Volume", new Vector2(0f, 146f));
            Slider sfxSlider = CreateVolumeSliderRow("SfxVolumeRow", card.transform, "SFX Volume", new Vector2(0f, 86f));

            mgrSo.FindProperty("pauseMasterVolumeSlider").objectReferenceValue = masterSlider;
            mgrSo.FindProperty("pauseMusicVolumeSlider").objectReferenceValue = musicSlider;
            mgrSo.FindProperty("pauseSfxVolumeSlider").objectReferenceValue = sfxSlider;

            Button resume = CreateButton("ResumeBtn", card.transform, "Resume Shift", new Vector2(0f, -6f), new Vector2(460f, 60f), new Color(0.16f, 0.66f, 0.36f, 1f), out _);
            Button restart = CreateButton("RestartBtn", card.transform, "Restart Shift", new Vector2(0f, -82f), new Vector2(460f, 60f), new Color(0.84f, 0.50f, 0.16f, 1f), out _);
            Button shifts = CreateButton("ShiftsBtn", card.transform, "Select Time of Day", new Vector2(0f, -158f), new Vector2(460f, 60f), new Color(0.24f, 0.48f, 0.78f, 1f), out _);
            Button menu = CreateButton("MainMenuBtn", card.transform, "Exit to Main Menu", new Vector2(0f, -234f), new Vector2(460f, 60f), new Color(0.58f, 0.22f, 0.20f, 1f), out _);

            mgrSo.FindProperty("pauseResumeButton").objectReferenceValue = resume;
            mgrSo.FindProperty("pauseRestartButton").objectReferenceValue = restart;
            mgrSo.FindProperty("pauseShiftSelectButton").objectReferenceValue = shifts;
            mgrSo.FindProperty("pauseMainMenuButton").objectReferenceValue = menu;

            return root;
        }

        private static Slider CreateVolumeSliderRow(string name, Transform parent, string labelText, Vector2 pos)
        {
            GameObject row = CreatePanel(name, parent, new Color(0.13f, 0.10f, 0.08f, 0.92f));
            SetBox(row.GetComponent<RectTransform>(), pos, new Vector2(560f, 48f));

            TMP_Text lbl = CreateText("Label", row.transform, labelText, 20f, 12f, FontStyles.Bold, new Color(0.95f, 0.90f, 0.80f, 1f), TextAlignmentOptions.Left);
            SetBox(lbl.rectTransform, new Vector2(-175f, 0f), new Vector2(180f, 36f));

            GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            SetBox(sliderGo.GetComponent<RectTransform>(), new Vector2(90f, 0f), new Vector2(320f, 28f));

            GameObject bg = CreatePanel("Background", sliderGo.transform, new Color(0.28f, 0.24f, 0.20f, 1f));
            StretchFull(bg.GetComponent<RectTransform>());

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fill = CreatePanel("Fill", fillArea.transform, new Color(0.96f, 0.68f, 0.20f, 1f));
            StretchFull(fill.GetComponent<RectTransform>());

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>());
            GameObject handle = CreatePanel("Handle", handleArea.transform, Color.white);
            SetBox(handle.GetComponent<RectTransform>(), Vector2.zero, new Vector2(22f, 34f));

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.85f;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            return slider;
        }

        private static GameObject BuildHelpModal(Transform parent, SerializedObject mgrSo)
        {
            GameObject root = CreatePanel("Modal_QuickGuide", parent, new Color(0f, 0f, 0f, 0.80f));
            StretchFull(root.GetComponent<RectTransform>());

            GameObject card = CreateCozyPanel("HelpCard", root.transform, cozyWoodContainerSprite, Color.white, 0.45f);
            SetBox(card.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1180f, 660f));

            TMP_Text title = CreateText("HelpTitle", card.transform, "HOW TO PLAY — LUTOAN", 34f, 18f, FontStyles.Bold, new Color(1f, 0.90f, 0.56f, 1f), TextAlignmentOptions.Center);
            SetBox(title.rectTransform, new Vector2(0f, 266f), new Vector2(1040f, 52f));

            TMP_Text body = CreateText("HelpBody", card.transform,
                "<b>PHASE 1: KITCHEN MODE (3 MINUTES — COOKING MAMA STYLE)</b>\n" +
                "1. <b>Rice Cooker (Safe Auto-Cook):</b> Raw <b>Bigas</b> is never chopped! Tap Bigas -> Rinse at Lababo Sink -> Add Tubig -> Start Auto-Cook (never burns, so prep viands while waiting!).\n" +
                "2. <b>Hiwa & Halo + Knife Safety:</b> Tap glowing Filipino sangkap, click HIWA on green, and PAUSE when the red Blade Guard flashes!\n" +
                "3. <b>Luto & Hugas:</b> Cook viands on Kawali/Kaldero, lower heat if high, and scrub dirty pans & rice pots at the Lababo Sink.\n\n" +
                "<b>PHASE 2: SERVING MODE — 24-DISH QUOTA (3 MINUTES)</b>\n" +
                "1. Scoop cooked dishes from <b>Bandehado</b> onto your <b>Serving Tray</b> and pour <b>Kape (Coffee)</b> or Juice!\n" +
                "2. Serve <b>24 Dishes</b> before 00:00 to win immediately and earn <b>1–3 Stars (1 Skill Point per Star)</b>!\n" +
                "3. Visit the <b>Star Upgrade Shop</b> between shifts to upgrade your Rice Cooker, Sink, Prep Board, Patience, Dispenser & Fiesta Tray!",
                20f, 12f, FontStyles.Normal, new Color(0.96f, 0.93f, 0.86f, 1f), TextAlignmentOptions.Left);
            SetBox(body.rectTransform, new Vector2(0f, 18f), new Vector2(1060f, 410f));

            Button startTutBtn = CreateButton("StartGuidedTutorialBtn", card.transform, "Start Hand Tutorial", new Vector2(-220f, -242f), new Vector2(380f, 68f), new Color(0.90f, 0.62f, 0.14f, 1f), out _);
            mgrSo.FindProperty("helpStartTutorialButton").objectReferenceValue = startTutBtn;

            Button closeBtn = CreateButton("CloseHelpBtn", card.transform, "Got It! Back to Game", new Vector2(220f, -242f), new Vector2(380f, 68f), new Color(0.16f, 0.66f, 0.36f, 1f), out _);
            mgrSo.FindProperty("helpCloseButton").objectReferenceValue = closeBtn;

            return root;
        }

        private static KarinderyaGuidedTutorialController BuildGuidedTutorialLayer(
            Transform canvasParent,
            KarinderyaKitchenController kitchenCtrl,
            KarinderyaServingController servingCtrl)
        {
            GameObject layerGo = new GameObject("GuidedTutorialOverlay", typeof(RectTransform));
            layerGo.transform.SetParent(canvasParent, false);
            StretchFull(layerGo.GetComponent<RectTransform>());

            KarinderyaGuidedTutorialController ctrl = layerGo.AddComponent<KarinderyaGuidedTutorialController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("kitchenController").objectReferenceValue = kitchenCtrl;
            so.FindProperty("dishwashingSink").objectReferenceValue = kitchenCtrl != null ? kitchenCtrl.GetComponentInChildren<DishwashingSinkStation>(true) : null;
            so.FindProperty("servingController").objectReferenceValue = servingCtrl;
            Transform kitchenBannerTf = kitchenCtrl != null ? kitchenCtrl.transform.Find("KitchenGuideBanner") : null;
            Transform servingBannerTf = servingCtrl != null ? servingCtrl.transform.Find("ServingGuideBanner") : null;
            if (kitchenBannerTf != null) so.FindProperty("kitchenBannerToHide").objectReferenceValue = kitchenBannerTf.gameObject;
            if (servingBannerTf != null) so.FindProperty("servingBannerToHide").objectReferenceValue = servingBannerTf.gameObject;

            // 1. Pulsing Golden Target Highlight Ring (Non-blocking)
            GameObject ringGo = CreatePanel("TutorialHighlightRing", layerGo.transform, new Color(0.99f, 0.85f, 0.22f, 0.28f));
            ringGo.GetComponent<Image>().raycastTarget = false;
            Outline ringOutline = ringGo.AddComponent<Outline>();
            ringOutline.effectColor = new Color(1f, 0.88f, 0.25f, 0.95f);
            ringOutline.effectDistance = new Vector2(4f, -4f);
            ringGo.SetActive(false);
            so.FindProperty("highlightRingRect").objectReferenceValue = ringGo.GetComponent<RectTransform>();
            so.FindProperty("highlightRingImage").objectReferenceValue = ringGo.GetComponent<Image>();

            // 2. Dotted Golden Drag Trail (6 dots)
            SerializedProperty dotsProp = so.FindProperty("cursorTrailDots");
            dotsProp.arraySize = 6;
            for (int i = 0; i < 6; i++)
            {
                GameObject dotGo = CreatePanel($"TutorialTrailDot_{i + 1}", layerGo.transform, new Color(0.99f, 0.88f, 0.28f, 0.85f));
                SetBox(dotGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(14f, 14f));
                Image dotImg = dotGo.GetComponent<Image>();
                dotImg.sprite = plateSprite;
                dotImg.raycastTarget = false;
                dotGo.SetActive(false);
                dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dotGo.GetComponent<RectTransform>();
            }

            // 3. Expanding Golden Tap Ripple Ring (UI_TutorialTapRing.png)
            Sprite tapRingSpr = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/UI_TutorialTapRing.png");
            GameObject tapRingGo = new GameObject("TutorialTapRing", typeof(RectTransform), typeof(Image));
            tapRingGo.transform.SetParent(layerGo.transform, false);
            SetBox(tapRingGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(78f, 78f));
            Image tapRingImg = tapRingGo.GetComponent<Image>();
            tapRingImg.sprite = tapRingSpr != null ? tapRingSpr : plateSprite;
            tapRingImg.color = new Color(1f, 0.90f, 0.28f, 0.9f);
            tapRingImg.preserveAspect = true;
            tapRingImg.raycastTarget = false;
            tapRingGo.SetActive(false);
            so.FindProperty("cursorTapRing").objectReferenceValue = tapRingGo.GetComponent<RectTransform>();
            so.FindProperty("cursorTapRingImage").objectReferenceValue = tapRingImg;

            // 4. Animated Guideline Hand Cursor (UI_TutorialHandCursor.png)
            Sprite handSpr = SpriteSheetAssetConfigurator.LoadFirstSprite("Assets/2D Kitchen/Generated/UI_TutorialHandCursor.png");
            GameObject cursorGo = new GameObject("TutorialHandCursor", typeof(RectTransform), typeof(Image));
            cursorGo.transform.SetParent(layerGo.transform, false);
            SetBox(cursorGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(88f, 88f));
            Image cursorImg = cursorGo.GetComponent<Image>();
            cursorImg.sprite = handSpr;
            cursorImg.color = Color.white;
            cursorImg.preserveAspect = true;
            cursorImg.raycastTarget = false;
            cursorGo.SetActive(false);
            so.FindProperty("cursorRoot").objectReferenceValue = cursorGo.GetComponent<RectTransform>();
            so.FindProperty("cursorImage").objectReferenceValue = cursorImg;

            // 5. Clean, Wide High-Contrast Readable Guide Text Box (replaces passive guide banner while active so ZERO text overlaps!)
            GameObject boxOuter = CreateCozyPanel("TutorialGuideTextBox", layerGo.transform, cozyFrameYellowSprite, new Color(1f, 0.92f, 0.42f, 1f), 0.55f);
            SetBox(boxOuter.GetComponent<RectTransform>(), new Vector2(0f, 408f), new Vector2(1320f, 84f));

            GameObject boxInner = CreateCozyPanel("GuideInnerBg", boxOuter.transform, cozyWoodContainerSprite, Color.white, 0.55f);
            RectTransform biRt = boxInner.GetComponent<RectTransform>();
            biRt.anchorMin = Vector2.zero;
            biRt.anchorMax = Vector2.one;
            biRt.offsetMin = new Vector2(5f, 5f);
            biRt.offsetMax = new Vector2(-5f, -5f);

            TMP_Text badgeTxt = CreateText("GuideStepBadge", boxInner.transform, "Step 1/6 • Add Ingredients (Timer Paused)", 20f, 14f, FontStyles.Bold, new Color(0.99f, 0.85f, 0.30f, 1f), TextAlignmentOptions.Left);
            SetBox(badgeTxt.rectTransform, new Vector2(-80f, 20f), new Vector2(1090f, 26f));

            TMP_Text msgTxt = CreateText("GuideMessageText", boxInner.transform, "Tap the glowing Filipino ingredient to add it to your board!", 22f, 15f, FontStyles.Normal, new Color(0.99f, 0.97f, 0.92f, 1f), TextAlignmentOptions.Left);
            SetBox(msgTxt.rectTransform, new Vector2(-80f, -15f), new Vector2(1090f, 38f));

            Button skipBtn = CreateButton("SkipGuideButton", boxInner.transform, "Skip", new Vector2(566f, 0f), new Vector2(130f, 52f), new Color(0.42f, 0.26f, 0.18f, 1f), out _);

            so.FindProperty("guideBoxRoot").objectReferenceValue = boxOuter;
            so.FindProperty("stepBadgeText").objectReferenceValue = badgeTxt;
            so.FindProperty("guideMessageText").objectReferenceValue = msgTxt;
            so.FindProperty("skipGuideButton").objectReferenceValue = skipBtn;

            boxOuter.SetActive(false);
            so.ApplyModifiedPropertiesWithoutUndo();
            return ctrl;
        }

        private static UISpriteSheetAnimator CreateSpriteAnimator(string name, Transform parent, string sheetPath, Vector2 pos, Vector2 size, float fps)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(UISpriteSheetAnimator));
            go.transform.SetParent(parent, false);
            SetBox(go.GetComponent<RectTransform>(), pos, size);
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;

            Sprite[] frames = SpriteSheetAssetConfigurator.LoadOrderedFrames(Path.GetFileName(sheetPath));
            if (frames == null || frames.Length == 0)
            {
                frames = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            }
            UISpriteSheetAnimator anim = go.GetComponent<UISpriteSheetAnimator>();
            SerializedObject aSo = new SerializedObject(anim);
            aSo.FindProperty("framesPerSecond").floatValue = fps;
            aSo.FindProperty("loop").boolValue = true;
            aSo.FindProperty("playOnEnable").boolValue = false;
            SerializedProperty fProp = aSo.FindProperty("frames");
            fProp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) fProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            aSo.ApplyModifiedPropertiesWithoutUndo();

            go.SetActive(false);
            return anim;
        }

        private static void RegisterInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => string.Equals(s.path, "Assets/Scenes/gamescene.unity", System.StringComparison.OrdinalIgnoreCase));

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
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #region UI & Procedural Sprite Helpers

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateCozyPanel(string name, Transform parent, Sprite sprite, Color color, float ppuMultiplier = 0.52f)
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

        private static TMP_Text CreateText(string name, Transform parent, string text, float maxSize, float minSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();

            // Use cozy handwritten Stay With Me for large display headings (>= 32px),
            // and crisp LiberationSans SDF with enlarged minimum floors for all gameplay/UI text
            // so both PC monitors and phone screens read effortlessly.
            bool useDisplayFont = maxSize >= 32f;
            TMP_FontAsset chosenFont = useDisplayFont ? (font ?? bodyFont) : (bodyFont ?? font);
            if (chosenFont != null) tmp.font = chosenFont;

            float boostedMax = useDisplayFont ? Mathf.Max(maxSize, 32f) : Mathf.Max(maxSize + 2f, 20f);
            float boostedMin = useDisplayFont
                ? Mathf.Clamp(Mathf.Max(minSize, 20f), 20f, boostedMax)
                : Mathf.Clamp(Mathf.Max(minSize + 3f, 14f), 14f, boostedMax);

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

        private static Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, out TMP_Text labelOut)
        {
            GameObject go = CreateCozyPanel(name, parent, cozyButtonSprite, bgColor, 0.55f);
            SetBox(go.GetComponent<RectTransform>(), pos, size);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            if (cozyButtonPressedSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = btn.spriteState;
                st.pressedSprite = cozyButtonPressedSprite;
                btn.spriteState = st;
            }

            labelOut = CreateText("Label", go.transform, label, 24f, 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform rt = labelOut.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 6f);
            rt.offsetMax = new Vector2(-12f, -6f);

            AttachButtonHoverEffect(go, 1.05f, 0.95f);
            return btn;
        }

        private static void AttachButtonHoverEffect(GameObject target, float hoverScale, float pressedScale)
        {
            if (target == null) return;
            UIButtonHoverEffect fx = target.GetComponent<UIButtonHoverEffect>();
            if (fx == null) fx = target.AddComponent<UIButtonHoverEffect>();
            SerializedObject fxSo = new SerializedObject(fx);
            fxSo.FindProperty("hoverScale").floatValue = hoverScale;
            fxSo.FindProperty("pressedScale").floatValue = pressedScale;
            fxSo.FindProperty("useColorTint").boolValue = false;
            fxSo.FindProperty("animationSpeed").floatValue = 16f;
            fxSo.FindProperty("highlightOnSelect").boolValue = false;
            fxSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetBox(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Sprite LoadSprite(string path)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void GenerateSolidCircleOrBadge(string path, Color color, bool isSquare)
        {
            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    tex.SetPixel(x, y, isSquare ? color : (Vector2.Distance(new Vector2(x, y), new Vector2(32f, 32f)) <= 28f ? color : Color.clear));
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateIngredientBadge(string path, Color outer, Color inner)
        {
            const int s = 128;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(64f, 64f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d <= 36f) tex.SetPixel(x, y, inner);
                    else if (d <= 54f) tex.SetPixel(x, y, outer);
                    else if (d <= 58f) tex.SetPixel(x, y, new Color(0.18f, 0.12f, 0.08f, 1f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GeneratePlateTexture(string path)
        {
            const int s = 160;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(80f, 80f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d <= 54f) tex.SetPixel(x, y, new Color(0.96f, 0.96f, 0.94f, 1f));
                    else if (d <= 68f) tex.SetPixel(x, y, new Color(0.86f, 0.88f, 0.90f, 1f));
                    else if (d <= 74f) tex.SetPixel(x, y, new Color(0.28f, 0.56f, 0.84f, 1f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateKapeCupTexture(string path)
        {
            const int s = 128;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool body = x >= 24 && x <= 88 && y >= 20 && y <= 84;
                    bool liquid = x >= 28 && x <= 84 && y >= 70 && y <= 82;
                    float hd = Vector2.Distance(new Vector2(x, y), new Vector2(88f, 54f));
                    bool handle = x >= 86 && hd >= 12f && hd <= 22f;
                    bool steam = (Mathf.Abs(x - 46) <= 3 || Mathf.Abs(x - 66) <= 3) && y >= 92 && y <= 114;

                    if (liquid) tex.SetPixel(x, y, new Color(0.32f, 0.16f, 0.08f, 1f));
                    else if (body || handle) tex.SetPixel(x, y, new Color(0.96f, 0.92f, 0.84f, 1f));
                    else if (steam) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.65f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateSinkBasinTexture(string path)
        {
            const int s = 160;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool rim = x >= 8 && x <= 152 && y >= 14 && y <= 146;
                    bool basin = x >= 20 && x <= 140 && y >= 26 && y <= 134;
                    bool water = x >= 24 && x <= 136 && y >= 30 && y <= 120;
                    bool faucet = x >= 72 && x <= 88 && y >= 124 && y <= 154;

                    if (faucet) tex.SetPixel(x, y, new Color(0.76f, 0.82f, 0.88f, 1f));
                    else if (water) tex.SetPixel(x, y, new Color(0.24f, 0.62f, 0.84f, 0.78f));
                    else if (basin) tex.SetPixel(x, y, new Color(0.45f, 0.52f, 0.58f, 1f));
                    else if (rim) tex.SetPixel(x, y, new Color(0.72f, 0.76f, 0.80f, 1f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateRiceCookerStateTexture(string path, Color bodyColor, Color accentColor, bool lidClosed, bool steam)
        {
            const int s = 160;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.16f, 0.12f, 0.10f, 1f);
            Color innerPot = new Color(0.32f, 0.34f, 0.38f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool baseBody = x >= 24 && x <= 136 && y >= 22 && y <= 98;
                    bool rim = x >= 20 && x <= 140 && y >= 94 && y <= 106;
                    bool potOpen = !lidClosed && x >= 34 && x <= 126 && y >= 98 && y <= 116;
                    bool lid = lidClosed && x >= 28 && x <= 132 && y >= 104 && y <= 122;
                    bool indicator = Vector2.Distance(new Vector2(x, y), new Vector2(80f, 56f)) <= 14f;
                    bool steamLines = steam && y >= 122 && y <= 150 && (Mathf.Abs(x - 62) <= 3 || Mathf.Abs(x - 80) <= 3 || Mathf.Abs(x - 98) <= 3);

                    if (steamLines) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.72f));
                    else if (indicator) tex.SetPixel(x, y, accentColor);
                    else if (lid) tex.SetPixel(x, y, bodyColor * 0.9f);
                    else if (potOpen) tex.SetPixel(x, y, y >= 108 ? accentColor : innerPot);
                    else if (rim) tex.SetPixel(x, y, outline);
                    else if (baseBody) tex.SetPixel(x, y, (x <= 28 || x >= 132 || y <= 26) ? outline : bodyColor);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        #endregion
    }
}
#endif
