using System;
using System.Collections.Generic;
using CookingSystem.Audio;
using CookingSystem.Core.Responsive;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CookingSystem.KarinderyaMode
{
    [Serializable]
    public class KarinderyaShiftOptionCardUI
    {
        public KarinderyaShift shift;
        public Button selectButton;
        public Image cardBackground;
        public TMP_Text titleText;
        public TMP_Text menuPreviewText;
        public TMP_Text statusText;
        public GameObject lockOverlay;
        public GameObject completedBadge;
        public Image[] bestStarImages;
    }

    /// <summary>
    /// Master orchestrator for Lutoan's standalone Two-Phase Karinderya Mode:
    /// - Phase 1: 3-Minute Kitchen Mode (Cooking Mama-inspired prep + knife/stove safety + dishwashing)
    /// - Phase 2: 3-Minute Serving Mode (Diner Dash-inspired display trays + plates/serving trays + Kape)
    /// Completely isolated from gamescene.unity and the existing Shift Mode progression.
    /// </summary>
    [DisallowMultipleComponent]
    public class KarinderyaModeManager : MonoBehaviour
    {
        public const float KitchenPhaseDurationSeconds = 180f; // 3 Minutes Kitchen Mode
        public const float ServingPhaseDurationSeconds = 180f; // 3 Minutes Serving Mode

        [Header("ScriptableObject Catalogs")]
        [SerializeField] private FilipinoIngredientCatalog ingredientCatalog;
        [SerializeField] private KarinderyaRecipeCatalog recipeCatalog;

        [Header("Phase Controllers")]
        [SerializeField] private KarinderyaKitchenController kitchenController;
        [SerializeField] private KarinderyaServingController servingController;
        [SerializeField] private KarinderyaGuidedTutorialController guidedTutorial;

        [Header("Root Phase Panels")]
        [SerializeField] private GameObject shiftSelectOverlayRoot;
        [SerializeField] private GameObject kitchenPhaseRoot;
        [SerializeField] private GameObject phaseTransitionRoot;
        [SerializeField] private GameObject servingPhaseRoot;
        [SerializeField] private GameObject resultsModalRoot;
        [SerializeField] private GameObject pauseModalRoot;
        [SerializeField] private GameObject helpModalRoot;

        [Header("Shared Top HUD")]
        [SerializeField] private TMP_Text hudPhaseBadgeText;
        [SerializeField] private TMP_Text hudTimerText;
        [SerializeField] private Image hudTimerBarFill;
        [SerializeField] private GameObject hudQuotaPillRoot;
        [SerializeField] private TMP_Text hudQuotaText;
        [SerializeField] private Image hudQuotaBarFill;
        [SerializeField] private TMP_Text hudScoreText;
        [SerializeField] private Button hudTutorialToggleButton;
        [SerializeField] private TMP_Text hudTutorialToggleLabel;
        [SerializeField] private Button hudHelpButton;
        [SerializeField] private Button hudPauseButton;

        [Header("Shift Select Overlay")]
        [SerializeField] private KarinderyaShiftOptionCardUI[] shiftCards;
        [SerializeField] private TMP_Text shiftSelectSkillPointsText;
        [SerializeField] private Button shiftSelectUpgradeShopButton;
        [SerializeField] private Button unlockAllDemoButton;
        [SerializeField] private Button backToShiftHubButton;
        [SerializeField] private Button backToMainMenuButton;

        [Header("Phase Transition Card (Kitchen -> Serving)")]
        [SerializeField] private TMP_Text transitionTitleText;
        [SerializeField] private TMP_Text transitionSummaryText;
        [SerializeField] private Button startServingPhaseButton;

        [Header("Results Screen")]
        [SerializeField] private TMP_Text resultsTitleText;
        [SerializeField] private TMP_Text resultsBreakdownText;
        [SerializeField] private TMP_Text resultsFinalScoreText;
        [SerializeField] private TMP_Text resultsSkillPointsText;
        [SerializeField] private Image[] resultsStarImages;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private Button resultsUpgradeShopButton;
        [SerializeField] private TMP_Text resultsUpgradeShopLabel;
        [SerializeField] private Button resultsNextOrBackButton;
        [SerializeField] private TMP_Text resultsNextOrBackLabel;
        [SerializeField] private Button resultsReplayButton;
        [SerializeField] private Button resultsMainMenuButton;

        [Header("Pause & Help Modals (With Migrated Audio Sliders)")]
        [SerializeField] private Button pauseResumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseShiftSelectButton;
        [SerializeField] private Button pauseMainMenuButton;
        [SerializeField] private Slider pauseMasterVolumeSlider;
        [SerializeField] private Slider pauseMusicVolumeSlider;
        [SerializeField] private Slider pauseSfxVolumeSlider;
        [SerializeField] private Button helpStartTutorialButton;
        [SerializeField] private Button helpCloseButton;

        private bool userSkippedTutorialThisSession;
        private Coroutine starFanfareCoroutine;

        private KarinderyaPhase currentPhase = KarinderyaPhase.ShiftSelect;
        private KarinderyaShift activeShift = KarinderyaShift.Almusal;
        private float phaseTimeRemaining;
        private float phaseTimeTotal = KitchenPhaseDurationSeconds;
        private bool isPaused;
        private bool isHelpOpen;

        private List<KarinderyaRecipeEntry> preparedShiftDishes = new List<KarinderyaRecipeEntry>();
        private float kitchenTimeLeftBonusSeconds;

        private void Awake()
        {
            EnsureCatalogsLoaded();

            if (hudTutorialToggleButton != null) hudTutorialToggleButton.onClick.AddListener(ToggleGuidedTutorial);
            if (hudHelpButton != null) hudHelpButton.onClick.AddListener(OpenHelpModal);
            if (hudPauseButton != null) hudPauseButton.onClick.AddListener(OpenPauseModal);
            if (helpStartTutorialButton != null) helpStartTutorialButton.onClick.AddListener(StartGuidedTutorialFromHelp);
            if (helpCloseButton != null) helpCloseButton.onClick.AddListener(CloseHelpModal);

            if (pauseResumeButton != null) pauseResumeButton.onClick.AddListener(ClosePauseModal);
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(RestartActiveShift);
            if (pauseShiftSelectButton != null) pauseShiftSelectButton.onClick.AddListener(GoToClassicShiftSelect);
            if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.AddListener(GoToMainMenu);

            if (pauseMasterVolumeSlider != null) pauseMasterVolumeSlider.onValueChanged.AddListener(v => GameAudioManager.Instance?.SetMasterVolume(v));
            if (pauseMusicVolumeSlider != null) pauseMusicVolumeSlider.onValueChanged.AddListener(v => GameAudioManager.Instance?.SetMusicVolume(v));
            if (pauseSfxVolumeSlider != null) pauseSfxVolumeSlider.onValueChanged.AddListener(v => GameAudioManager.Instance?.SetSfxVolume(v, playPreview: true));

            if (shiftSelectUpgradeShopButton != null) shiftSelectUpgradeShopButton.onClick.AddListener(GoToUpgradeShop);
            if (unlockAllDemoButton != null) unlockAllDemoButton.onClick.AddListener(HandleUnlockAllDemo);
            if (backToShiftHubButton != null) backToShiftHubButton.onClick.AddListener(GoToClassicShiftSelect);
            if (backToMainMenuButton != null) backToMainMenuButton.onClick.AddListener(GoToMainMenu);

            if (startServingPhaseButton != null) startServingPhaseButton.onClick.AddListener(BeginServingPhaseNow);

            if (resultsUpgradeShopButton != null) resultsUpgradeShopButton.onClick.AddListener(GoToUpgradeShop);
            if (resultsNextOrBackButton != null) resultsNextOrBackButton.onClick.AddListener(GoToClassicShiftSelect);
            if (resultsReplayButton != null) resultsReplayButton.onClick.AddListener(RestartActiveShift);
            if (resultsMainMenuButton != null) resultsMainMenuButton.onClick.AddListener(GoToMainMenu);

            if (shiftCards != null)
            {
                for (int i = 0; i < shiftCards.Length; i++)
                {
                    KarinderyaShiftOptionCardUI card = shiftCards[i];
                    if (card != null && card.selectButton != null)
                    {
                        KarinderyaShift captured = card.shift;
                        card.selectButton.onClick.AddListener(() => StartShift(captured));
                    }
                }
            }

            if (kitchenController != null)
            {
                kitchenController.OnAllShiftDishesCooked += HandleKitchenAllDishesCooked;
            }
            if (servingController != null)
            {
                servingController.OnDishQuotaReached += HandleServingDishQuotaReached;
            }
        }

        private void OnEnable()
        {
            ResponsiveViewportManager mgr = ResponsiveViewportManager.GetOrCreate();
            mgr.RegisterAdaptiveSceneHandler(GetReferenceResolution, HandleViewportProfile);
        }

        private void OnDisable()
        {
            if (ResponsiveViewportManager.Instance != null)
            {
                ResponsiveViewportManager.Instance.UnregisterAdaptiveSceneHandler(HandleViewportProfile);
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (kitchenController != null)
            {
                kitchenController.OnAllShiftDishesCooked -= HandleKitchenAllDishesCooked;
            }
            if (servingController != null)
            {
                servingController.OnDishQuotaReached -= HandleServingDishQuotaReached;
            }
        }

        private void Start()
        {
            Time.timeScale = 1f;
            SyncPauseAudioSliders();

            GameProgressionManager prog = GameProgressionManager.EnsureCreated();
            if (prog != null && prog.TryConsumePendingTwoPhaseShift(out KarinderyaShift pendingShift))
            {
                StartShift(pendingShift);
                return;
            }

            GameAudioManager.Instance?.PlayMusic(MusicTrack.MainMenu);
            ShowShiftSelectOverlay();
        }

        private void Update()
        {
            if (WasEscapePressedThisFrame() && currentPhase != KarinderyaPhase.ShiftSelect && currentPhase != KarinderyaPhase.Results)
            {
                if (isHelpOpen) CloseHelpModal();
                else if (isPaused) ClosePauseModal();
                else OpenPauseModal();
            }

            if (isPaused || isHelpOpen) return;

            bool timerPausedByTutorial = guidedTutorial != null && guidedTutorial.IsActive;
            if (timerPausedByTutorial)
            {
                RefreshHud();
                return;
            }

            if (currentPhase == KarinderyaPhase.KitchenMode)
            {
                phaseTimeRemaining -= Time.deltaTime;
                if (phaseTimeRemaining <= 0f)
                {
                    phaseTimeRemaining = 0f;
                    HandleKitchenTimerExpired();
                }
                RefreshHud();
            }
            else if (currentPhase == KarinderyaPhase.ServingMode)
            {
                phaseTimeRemaining -= Time.deltaTime;
                if (phaseTimeRemaining <= 0f)
                {
                    phaseTimeRemaining = 0f;
                    CompleteServingPhase(quotaReached: false);
                }
                RefreshHud();
            }
        }

        #region Phase Flow

        public void ShowShiftSelectOverlay()
        {
            Time.timeScale = 1f;
            isPaused = false;
            isHelpOpen = false;
            kitchenController?.StopKitchenPhase();
            servingController?.StopServingPhase();
            guidedTutorial?.StopGuideSilent();

            currentPhase = KarinderyaPhase.ShiftSelect;
            SetPanelStates(shiftSelect: true, kitchen: false, transition: false, serving: false, results: false);
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            if (helpModalRoot != null) helpModalRoot.SetActive(false);

            GameAudioManager.Instance?.PlayMusic(MusicTrack.MainMenu);
            RefreshShiftCards();
            RefreshHud();
        }

        public void StartShift(KarinderyaShift shift)
        {
            GameProgressionManager prog = GameProgressionManager.EnsureCreated();
            if (prog != null && !prog.IsKarinderyaShiftUnlocked(shift))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                return;
            }

            activeShift = shift;
            preparedShiftDishes.Clear();
            kitchenTimeLeftBonusSeconds = 0f;
            isPaused = false;
            isHelpOpen = false;
            Time.timeScale = 1f;

            currentPhase = KarinderyaPhase.KitchenMode;
            phaseTimeTotal = KitchenPhaseDurationSeconds;
            phaseTimeRemaining = KitchenPhaseDurationSeconds;

            SetPanelStates(shiftSelect: false, kitchen: true, transition: false, serving: false, results: false);
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            if (helpModalRoot != null) helpModalRoot.SetActive(false);

            List<KarinderyaRecipeEntry> shiftRecipes = recipeCatalog.GetRecipesForShift(shift);
            kitchenController?.BeginKitchenPhase(shiftRecipes, ingredientCatalog);
            GameAudioManager.Instance?.PlayMusic(MusicTrack.CampaignGame);
            GameAudioManager.Instance?.PlayTapPickup();

            // Run the newbie-friendly Guided Tutorial automatically on Almusal when starting fresh (or until skipped/completed)
            if (guidedTutorial != null)
            {
                bool shouldGuide = shift == KarinderyaShift.Almusal &&
                                   !userSkippedTutorialThisSession &&
                                   (prog == null || prog.ShouldRunNewGameTutorial || prog.GetCompletedShiftCount() == 0);
                if (shouldGuide) guidedTutorial.BeginKitchenGuide();
                else guidedTutorial.StopGuideSilent();
            }

            RefreshHud();
        }

        private void HandleKitchenAllDishesCooked(List<KarinderyaRecipeEntry> cooked)
        {
            if (currentPhase != KarinderyaPhase.KitchenMode) return;

            preparedShiftDishes = cooked != null ? new List<KarinderyaRecipeEntry>(cooked) : new List<KarinderyaRecipeEntry>();
            EnsurePlainKaninInDisplayTrays();
            kitchenTimeLeftBonusSeconds = Mathf.Max(0f, phaseTimeRemaining);
            kitchenController?.StopKitchenPhase();

            ShowPhaseTransitionCard(allDishesReady: true);
        }

        private void HandleKitchenTimerExpired()
        {
            if (currentPhase != KarinderyaPhase.KitchenMode) return;

            kitchenController?.StopKitchenPhase();
            preparedShiftDishes.Clear();
            if (kitchenController != null && kitchenController.CookedDishes != null && kitchenController.CookedDishes.Count > 0)
            {
                preparedShiftDishes.AddRange(kitchenController.CookedDishes);
            }
            else
            {
                // Newbie safety net: ensure at least the first dish is available so players still get to try Serving Mode
                List<KarinderyaRecipeEntry> fallback = recipeCatalog.GetRecipesForShift(activeShift);
                if (fallback.Count > 0) preparedShiftDishes.Add(fallback[0]);
            }
            EnsurePlainKaninInDisplayTrays();

            kitchenTimeLeftBonusSeconds = 0f;
            ShowPhaseTransitionCard(allDishesReady: false);
        }

        /// <summary>
        /// Ensures steamed Plain Rice (Kanin) from the Rice Cooker is always stocked in a Bandehado
        /// display tray during Serving Mode (including Almusal, filling the 4th tray so customers can
        /// order either Plain Kanin or Sinangag for richer Karinderya dish variety!).
        /// </summary>
        private void EnsurePlainKaninInDisplayTrays()
        {
            if (preparedShiftDishes == null || recipeCatalog == null) return;
            for (int i = 0; i < preparedShiftDishes.Count; i++)
            {
                if (preparedShiftDishes[i] != null &&
                    preparedShiftDishes[i].dishName.Equals("Kanin", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            KarinderyaRecipeEntry kaninEntry = recipeCatalog.GetById("karinderya_tanghalian_kanin")
                                               ?? recipeCatalog.GetById("karinderya_hapunan_kanin");
            if (kaninEntry != null && preparedShiftDishes.Count < 4)
            {
                preparedShiftDishes.Add(kaninEntry);
            }
        }

        private void ShowPhaseTransitionCard(bool allDishesReady)
        {
            currentPhase = KarinderyaPhase.PhaseTransition;
            SetPanelStates(shiftSelect: false, kitchen: false, transition: true, serving: false, results: false);

            GameAudioManager.Instance?.PlayComboStreak();
            string shiftTitle = KarinderyaRecipeCatalog.GetShiftTitle(activeShift);
            int dishesWashed = kitchenController != null ? kitchenController.DishesWashedCount : 0;
            int safetyScore = kitchenController != null ? kitchenController.KitchenSafetyBonusScore : 0;

            if (transitionTitleText != null)
            {
                transitionTitleText.text = allDishesReady
                    ? $"Handa na ang {shiftTitle}!"
                    : $"{shiftTitle} Kitchen Time Up — Counter Opening!";
            }
            if (transitionSummaryText != null)
            {
                var names = new List<string>(preparedShiftDishes.Count);
                for (int i = 0; i < preparedShiftDishes.Count; i++) names.Add(preparedShiftDishes[i].dishName);
                string drinkNote = activeShift == KarinderyaShift.Almusal
                    ? "Brewed Kape (Coffee) dispenser is NOW OPEN for Almusal!"
                    : "Plates (Plato), Serving Trays, and Drink Dispenser (with Kape) are ready!";

                transitionSummaryText.text =
                    $"Cooked Dishes ({preparedShiftDishes.Count}): <color=#FDE047>{string.Join(" • ", names)}</color>\n" +
                    $"Pans/Pots Washed: {dishesWashed}   |   Kitchen Safety Bonus: +{safetyScore} pts\n\n" +
                    $"<color=#4ADE80>Phase 2 — Serve 24 Dishes within 3:00:</color> {drinkNote}";
            }

            RefreshHud();
        }

        public void BeginServingPhaseNow()
        {
            if (currentPhase != KarinderyaPhase.PhaseTransition) return;

            currentPhase = KarinderyaPhase.ServingMode;
            phaseTimeTotal = ServingPhaseDurationSeconds;
            phaseTimeRemaining = ServingPhaseDurationSeconds;

            SetPanelStates(shiftSelect: false, kitchen: false, transition: false, serving: true, results: false);
            servingController?.BeginServingPhase(activeShift, preparedShiftDishes);
            GameAudioManager.Instance?.PlaySatisfied();

            // Continue Guided Tutorial into Phase 2 Serving Mode for the player's first customer!
            GameProgressionManager prog = GameProgressionManager.EnsureCreated();
            if (guidedTutorial != null)
            {
                bool shouldGuideServing = activeShift == KarinderyaShift.Almusal &&
                                          !userSkippedTutorialThisSession &&
                                          (prog == null || prog.ShouldRunNewGameTutorial || prog.GetCompletedShiftCount() == 0);
                if (shouldGuideServing) guidedTutorial.BeginServingGuide();
                else guidedTutorial.StopGuideSilent();
            }

            RefreshHud();
        }

        private void HandleServingDishQuotaReached()
        {
            if (currentPhase != KarinderyaPhase.ServingMode) return;
            CompleteServingPhase(quotaReached: true);
        }

        private void CompleteServingPhase(bool quotaReached)
        {
            servingController?.StopServingPhase();
            guidedTutorial?.StopGuideSilent();
            currentPhase = KarinderyaPhase.Results;
            SetPanelStates(shiftSelect: false, kitchen: false, transition: false, serving: false, results: true);

            int kitchenSafetyPts = kitchenController != null ? kitchenController.KitchenSafetyBonusScore : 0;
            int kitchenTimePts = Mathf.RoundToInt(kitchenTimeLeftBonusSeconds * 5f);
            int servingSpeedPts = quotaReached ? Mathf.RoundToInt(Mathf.Max(0f, phaseTimeRemaining) * 8f) : 0;
            int washedCount = kitchenController != null ? kitchenController.DishesWashedCount : 0;
            int safetyMistakes = kitchenController != null ? kitchenController.SafetyMistakesCount : 0;
            int burntKitchen = kitchenController != null ? kitchenController.BurntOrWastedCount : 0;

            int servedCount = servingController != null ? servingController.CustomersServed : 0;
            int lostCount = servingController != null ? servingController.CustomersLost : 0;
            int dishesServed = servingController != null ? servingController.DishesServedCount : 0;
            int quotaTarget = servingController != null ? servingController.DishQuotaTarget : KarinderyaServingController.ServingDishQuota;
            int drinksServed = servingController != null ? servingController.DrinksServedCount : 0;
            int wastedServing = servingController != null ? servingController.WastedItemsCount : 0;
            int combosCompleted = servingController != null ? servingController.CombosCompletedCount : 0;
            int bestStreak = servingController != null ? servingController.HighestComboStreak : 1;
            int servingPts = servingController != null ? servingController.ServingScore : 0;
            float avgSat = servingController != null ? servingController.AverageSatisfaction : 0f;

            int burntOrWastedTotal = burntKitchen + wastedServing + lostCount;
            int totalScore = kitchenSafetyPts + kitchenTimePts + servingSpeedPts + servingPts;
            bool clearedShift = quotaReached;

            int stars = ComputeStars(clearedShift, phaseTimeRemaining, avgSat, burntOrWastedTotal, lostCount);

            // Persist stats & score into SaveSystem
            SaveData save = SaveSystem.GetOrCreateCurrent();
            if (save != null)
            {
                save.dishesServed += dishesServed;
                save.coins += Mathf.Max(0, totalScore / 20);
                if (totalScore > save.highScore) save.highScore = totalScore;
                SaveSystem.Save();
            }

            KarinderyaShift? newlyUnlocked = null;
            int awardedSkillPoints = 0;
            GameProgressionManager prog = GameProgressionManager.EnsureCreated();
            if (clearedShift)
            {
                prog?.RecordKarinderyaShiftResult(activeShift, quotaMet: true, earnedStars: stars, out newlyUnlocked, out awardedSkillPoints);
                GameAudioManager.Instance?.PlayVictory();
            }
            else
            {
                GameAudioManager.Instance?.PlayFail();
            }

            if (resultsStarImages != null)
            {
                if (starFanfareCoroutine != null) StopCoroutine(starFanfareCoroutine);
                starFanfareCoroutine = KarinderyaUIJuice.PlayStarFanfare(
                    this,
                    resultsStarImages,
                    stars,
                    starFilledSprite,
                    starEmptySprite,
                    () => GameAudioManager.Instance?.PlaySatisfied());
            }

            string shiftTitle = KarinderyaRecipeCatalog.GetShiftTitle(activeShift);
            if (resultsTitleText != null)
            {
                if (clearedShift && newlyUnlocked.HasValue)
                {
                    resultsTitleText.text = $"{shiftTitle} Quota Met ({dishesServed}/{quotaTarget}) — {KarinderyaRecipeCatalog.GetShiftTitle(newlyUnlocked.Value)} Unlocked!";
                    resultsTitleText.color = new Color(0.29f, 0.87f, 0.50f, 1f);
                }
                else if (clearedShift)
                {
                    resultsTitleText.text = $"{shiftTitle} Victory! {quotaTarget}/{quotaTarget} Dishes Served!";
                    resultsTitleText.color = new Color(0.98f, 0.78f, 0.20f, 1f);
                }
                else
                {
                    resultsTitleText.text = $"Time Up! ({dishesServed}/{quotaTarget} Dishes) — Try Again!";
                    resultsTitleText.color = new Color(0.97f, 0.44f, 0.44f, 1f);
                }
            }

            if (resultsSkillPointsText != null)
            {
                int totalSp = prog != null ? prog.SkillPoints : 0;
                if (!clearedShift)
                {
                    resultsSkillPointsText.text = $"<color=#FCA5A5>Reach {quotaTarget} Dishes before 00:00 to earn 1–3 Stars & Skill Points!</color>  (Current SP: {totalSp})";
                }
                else if (awardedSkillPoints > 0)
                {
                    resultsSkillPointsText.text = $"<color=#4ADE80>+{awardedSkillPoints} Skill Point{(awardedSkillPoints == 1 ? "" : "s")} Earned ({stars}★)!</color>   |   <color=#FDE047>Available SP: {totalSp}</color>";
                }
                else
                {
                    int bestStars = prog != null ? prog.GetShiftBestStars(activeShift) : stars;
                    resultsSkillPointsText.text = $"<color=#FDE047>{stars}★ Shift Rating (Best: {bestStars}★)</color>   |   Available SP: {totalSp}";
                }
            }

            if (resultsBreakdownText != null)
            {
                string timeLeftFormatted = FormatTime(phaseTimeRemaining);
                resultsBreakdownText.text =
                    $"<b>Dish Quota:</b> <color=#FDE047>{dishesServed} / {quotaTarget}</color>  •  Serving Time Left: {timeLeftFormatted} (+{servingSpeedPts} Speed Bonus)\n" +
                    $"<b>Phase 1 (Kitchen):</b> {preparedShiftDishes.Count} Dishes Cooked  •  {washedCount} Washed  •  Safety: +{kitchenSafetyPts} (Warnings: {safetyMistakes})\n" +
                    $"<b>Phase 2 (Serving):</b> {servedCount} Suki Served ({lostCount} Missed)  •  Satisfaction: {avgSat * 100f:F0}%  •  Burnt/Wasted: {burntOrWastedTotal}  •  Best Streak x{bestStreak}";
            }

            if (resultsFinalScoreText != null)
            {
                resultsFinalScoreText.text = $"Total Karinderya Score: {totalScore:N0}";
            }

            if (resultsUpgradeShopLabel != null)
            {
                int totalSp = prog != null ? prog.SkillPoints : 0;
                resultsUpgradeShopLabel.text = totalSp > 0 ? $"Upgrade Shop ({totalSp} SP!)" : "Upgrade Shop";
            }

            if (resultsNextOrBackLabel != null)
            {
                resultsNextOrBackLabel.text = newlyUnlocked.HasValue
                    ? $"Time of Day ({newlyUnlocked.Value} Unlocked!)"
                    : "Select Time of Day";
            }

            RefreshHud();
        }

        private static int ComputeStars(bool quotaReached, float servingTimeRemaining, float avgSat, int burntOrWasted, int lostCount)
        {
            if (!quotaReached) return 0;
            if (servingTimeRemaining >= 35f && avgSat >= 0.85f && burntOrWasted <= 1 && lostCount <= 1) return 3;
            if (avgSat >= 0.72f && (servingTimeRemaining >= 20f || burntOrWasted <= 3)) return 2;
            return 1;
        }

        #endregion

        #region Modals & Navigation

        public void OpenPauseModal()
        {
            if (currentPhase == KarinderyaPhase.ShiftSelect || currentPhase == KarinderyaPhase.Results) return;
            isHelpOpen = false;
            if (helpModalRoot != null) helpModalRoot.SetActive(false);
            isPaused = true;
            SyncPauseAudioSliders();
            if (pauseModalRoot != null) pauseModalRoot.SetActive(true);
            SyncTimeScale();
        }

        private void SyncPauseAudioSliders()
        {
            GameAudioManager audio = GameAudioManager.Instance;
            if (audio == null) return;
            if (pauseMasterVolumeSlider != null) pauseMasterVolumeSlider.SetValueWithoutNotify(audio.MasterVolume);
            if (pauseMusicVolumeSlider != null) pauseMusicVolumeSlider.SetValueWithoutNotify(audio.MusicVolume);
            if (pauseSfxVolumeSlider != null) pauseSfxVolumeSlider.SetValueWithoutNotify(audio.SfxVolume);
        }

        public void ClosePauseModal()
        {
            isPaused = false;
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            SyncTimeScale();
        }

        public void ToggleGuidedTutorial()
        {
            if (guidedTutorial == null) return;
            if (currentPhase != KarinderyaPhase.KitchenMode && currentPhase != KarinderyaPhase.ServingMode) return;

            GameAudioManager.Instance?.PlayClick();
            if (guidedTutorial.IsActive)
            {
                userSkippedTutorialThisSession = true;
                guidedTutorial.StopGuideSilent();
            }
            else
            {
                userSkippedTutorialThisSession = false;
                if (currentPhase == KarinderyaPhase.KitchenMode) guidedTutorial.BeginKitchenGuide();
                else if (currentPhase == KarinderyaPhase.ServingMode) guidedTutorial.BeginServingGuide();
            }
            RefreshHud();
        }

        private void StartGuidedTutorialFromHelp()
        {
            CloseHelpModal();
            if (guidedTutorial == null) return;
            userSkippedTutorialThisSession = false;
            if (currentPhase == KarinderyaPhase.KitchenMode) guidedTutorial.BeginKitchenGuide();
            else if (currentPhase == KarinderyaPhase.ServingMode) guidedTutorial.BeginServingGuide();
            RefreshHud();
        }

        public void OpenHelpModal()
        {
            if (currentPhase == KarinderyaPhase.Results) return;
            isPaused = false;
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            isHelpOpen = true;
            if (helpModalRoot != null) helpModalRoot.SetActive(true);
            SyncTimeScale();
        }

        public void CloseHelpModal()
        {
            isHelpOpen = false;
            if (helpModalRoot != null) helpModalRoot.SetActive(false);
            SyncTimeScale();
        }

        public void RestartActiveShift()
        {
            StartShift(activeShift);
        }

        private void HandleUnlockAllDemo()
        {
            GameProgressionManager.EnsureCreated()?.UnlockAllKarinderyaShiftsForDemo();
            GameAudioManager.Instance?.PlaySatisfied();
            RefreshShiftCards();
        }

        private void GoToUpgradeShop()
        {
            Time.timeScale = 1f;
            GameAudioManager.Instance?.PlayClick();
            GameProgressionManager.EnsureCreated()?.OpenUpgradeShopScene();
        }

        private void GoToClassicShiftSelect()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameProgressionManager.ShiftSelectSceneName);
        }

        private void GoToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(LoadingBridge.DefaultMainMenuScene);
        }

        private void SyncTimeScale()
        {
            bool modalOpen = isPaused || isHelpOpen;
            Time.timeScale = modalOpen ? 0f : 1f;
            guidedTutorial?.SetModalPaused(modalOpen);
        }

        #endregion

        #region Helpers

        private void EnsureCatalogsLoaded()
        {
            if (ingredientCatalog == null)
            {
                ingredientCatalog = Resources.Load<FilipinoIngredientCatalog>(FilipinoIngredientCatalog.ResourcePath)
                                    ?? FilipinoIngredientCatalog.CreateRuntimeFallback();
            }
            if (recipeCatalog == null)
            {
                recipeCatalog = Resources.Load<KarinderyaRecipeCatalog>(KarinderyaRecipeCatalog.ResourcePath)
                                ?? KarinderyaRecipeCatalog.CreateRuntimeFallback();
            }
        }

        private void SetPanelStates(bool shiftSelect, bool kitchen, bool transition, bool serving, bool results)
        {
            if (shiftSelectOverlayRoot != null) shiftSelectOverlayRoot.SetActive(shiftSelect);
            if (kitchenPhaseRoot != null) kitchenPhaseRoot.SetActive(kitchen);
            if (phaseTransitionRoot != null) phaseTransitionRoot.SetActive(transition);
            if (servingPhaseRoot != null) servingPhaseRoot.SetActive(serving);
            if (resultsModalRoot != null) resultsModalRoot.SetActive(results);
        }

        private void RefreshShiftCards()
        {
            GameProgressionManager prog = GameProgressionManager.EnsureCreated();
            if (shiftSelectSkillPointsText != null && prog != null)
            {
                shiftSelectSkillPointsText.text = $"Skill Points: {prog.SkillPoints} SP   |   Stars: {prog.GetTotalStarsEarned()}/9";
            }

            if (shiftCards == null) return;

            for (int i = 0; i < shiftCards.Length; i++)
            {
                KarinderyaShiftOptionCardUI card = shiftCards[i];
                if (card == null) continue;

                bool unlocked = prog == null || prog.IsKarinderyaShiftUnlocked(card.shift);
                bool completed = prog != null && prog.IsKarinderyaShiftCompleted(card.shift);
                int bestStars = prog != null ? prog.GetShiftBestStars(card.shift) : 0;

                if (card.titleText != null) card.titleText.text = KarinderyaRecipeCatalog.GetShiftTitle(card.shift);
                if (card.menuPreviewText != null) card.menuPreviewText.text = KarinderyaRecipeCatalog.GetShiftMenuSummary(card.shift);
                if (card.selectButton != null) card.selectButton.interactable = unlocked;
                if (card.lockOverlay != null) card.lockOverlay.SetActive(!unlocked);
                if (card.completedBadge != null) card.completedBadge.SetActive(completed);
                if (card.bestStarImages != null)
                {
                    for (int s = 0; s < card.bestStarImages.Length; s++)
                    {
                        if (card.bestStarImages[s] == null) continue;
                        bool lit = s < bestStars;
                        if (lit && starFilledSprite != null) card.bestStarImages[s].sprite = starFilledSprite;
                        else if (!lit && starEmptySprite != null) card.bestStarImages[s].sprite = starEmptySprite;
                        card.bestStarImages[s].color = lit ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.55f);
                    }
                }
                if (card.cardBackground != null)
                {
                    card.cardBackground.color = !unlocked
                        ? new Color(0.55f, 0.52f, 0.50f, 0.90f)
                        : (completed ? new Color(0.86f, 1.0f, 0.90f, 1f) : Color.white);
                }
                if (card.statusText != null)
                {
                    card.statusText.text = !unlocked
                        ? "<color=#CBD5E1>LOCKED — Clear previous shift</color>"
                        : (completed
                            ? $"<color=#4ADE80>CLEARED ({bestStars}/3★) — Tap to Replay</color>"
                            : "<color=#FDE047>UNLOCKED  •  3m Kitchen + 24-Dish Serving</color>");
                }
            }
        }

        private void RefreshHud()
        {
            if (hudPhaseBadgeText != null)
            {
                string shiftName = KarinderyaRecipeCatalog.GetShiftTitle(activeShift);
                hudPhaseBadgeText.text = currentPhase switch
                {
                    KarinderyaPhase.KitchenMode => $"KITCHEN • {shiftName}",
                    KarinderyaPhase.ServingMode => $"SERVING • {shiftName}",
                    KarinderyaPhase.PhaseTransition => $"READY • {shiftName}",
                    KarinderyaPhase.Results => $"COMPLETE • {shiftName}",
                    _ => "Select Shift to start Preppin & Cooking"
                };
            }

            if (hudTimerText != null)
            {
                if (currentPhase == KarinderyaPhase.KitchenMode || currentPhase == KarinderyaPhase.ServingMode)
                {
                    string formatted = FormatTime(phaseTimeRemaining);
                    if (guidedTutorial != null && guidedTutorial.IsActive)
                    {
                        hudTimerText.text = $"<color=#FDE047>Guide {formatted}</color>";
                    }
                    else
                    {
                        hudTimerText.text = phaseTimeRemaining <= 30f
                            ? $"<color=#EF4444>{formatted}</color>"
                            : formatted;
                    }
                }
                else
                {
                    hudTimerText.text = "03:00";
                }
            }

            if (hudTimerBarFill != null)
            {
                float ratio = (currentPhase == KarinderyaPhase.KitchenMode || currentPhase == KarinderyaPhase.ServingMode)
                    ? Mathf.Clamp01(phaseTimeRemaining / Mathf.Max(1f, phaseTimeTotal))
                    : 1f;
                hudTimerBarFill.fillAmount = ratio;
                hudTimerBarFill.color = ratio > 0.5f
                    ? new Color(0.22f, 0.80f, 0.44f, 1f)
                    : (ratio > 0.25f ? new Color(0.96f, 0.72f, 0.14f, 1f) : new Color(0.94f, 0.27f, 0.27f, 1f));
            }

            if (hudQuotaPillRoot != null)
            {
                bool showQuota = currentPhase == KarinderyaPhase.ServingMode;
                hudQuotaPillRoot.SetActive(showQuota);
                if (showQuota && servingController != null)
                {
                    int servedDishes = Mathf.Min(servingController.DishesServedCount, servingController.DishQuotaTarget);
                    int target = Mathf.Max(1, servingController.DishQuotaTarget);
                    if (hudQuotaText != null) hudQuotaText.text = $"Dishes: {servedDishes} / {target}";
                    if (hudQuotaBarFill != null) hudQuotaBarFill.fillAmount = Mathf.Clamp01((float)servedDishes / target);
                }
            }

            if (hudScoreText != null)
            {
                int liveScore = (kitchenController != null ? kitchenController.KitchenSafetyBonusScore : 0)
                              + (servingController != null ? servingController.ServingScore : 0);
                hudScoreText.text = $"Score: {liveScore:N0}";
            }

            bool inGameplay = currentPhase == KarinderyaPhase.KitchenMode || currentPhase == KarinderyaPhase.ServingMode;
            if (hudTutorialToggleButton != null)
            {
                hudTutorialToggleButton.gameObject.SetActive(inGameplay);
            }
            if (hudTutorialToggleLabel != null)
            {
                bool activeGuide = guidedTutorial != null && guidedTutorial.IsActive;
                hudTutorialToggleLabel.text = activeGuide ? "Guide: ON" : "Guide: OFF";
            }
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        private static Vector2 GetReferenceResolution(ViewportOrientation orientation)
        {
            return orientation == ViewportOrientation.Portrait
                ? new Vector2(1080f, 1920f)
                : new Vector2(1920f, 1080f);
        }

        private static void HandleViewportProfile(ViewportProfile _) { }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        #endregion
    }
}
