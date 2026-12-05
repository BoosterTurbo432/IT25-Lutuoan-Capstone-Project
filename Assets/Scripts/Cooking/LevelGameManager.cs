using System;
using System.Collections.Generic;
using CookingSystem.Audio;
using CookingSystem.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CookingSystem
{
    /// <summary>
    /// Controls the 3-Day Carinderia progression loop, Interactive Day 1 Tutorial Timer Pause,
    /// Unified Pause (||) & Help (?) Modals, Visualized End-of-Shift Result Screen,
    /// Endless Mode (no timer, 3-Lives/Strikes, dynamic Rush Tiers), and Upgrade multipliers.
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelGameManager : MonoBehaviour
    {
        public static LevelGameManager Instance { get; private set; }

        public const string UpgradeShopSceneName = "UpgradeShopScene";

        [Header("Level Configuration")]
        [SerializeField] private float levelDurationSeconds = 180f;
        [SerializeField] private int shiftCustomerQuota = 6;
        [SerializeField] private int pointsPerRemainingSecond = 5;
        [SerializeField] private int comboBonusPoints = 120;

        [Header("HUD References")]
        [SerializeField] private TMP_Text dayModeBadgeText;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private Image timerFillBar;
        [SerializeField] private RectTransform timerThumbRect;
        [SerializeField] private float timerTrackWidth = 160f;
        [SerializeField] private TextMeshProUGUI scoreText;
        [SerializeField] private TextMeshProUGUI ordersText;
        [SerializeField] private TextMeshProUGUI comboText;
        [SerializeField] private Button helpHudButton;
        [SerializeField] private Button pauseHudButton;

        [Header("Guided Tutorial & Help Modal")]
        [SerializeField] private GuidedTutorialController guidedTutorial;
        [SerializeField] private GameObject helpModalRoot;
        [SerializeField] private Button closeHelpButton;

        [Header("Unified Pause Modal")]
        [SerializeField] private GameObject pauseModalRoot;
        [SerializeField] private TMP_Text pauseShiftSubtitleText;
        [SerializeField] private Button resumeFromPauseButton;
        [SerializeField] private Button restartFromPauseButton;
        [SerializeField] private Button mainMenuFromPauseButton;

        [Header("Visualized End-of-Level Summary Modal")]
        [SerializeField] private GameObject summaryModalRoot;
        [SerializeField] private Image summaryHeroIcon;
        [SerializeField] private Sprite victoryHeroSprite;
        [SerializeField] private Sprite retryHeroSprite;
        [SerializeField] private TextMeshProUGUI summaryTitleText;
        [SerializeField] private TextMeshProUGUI summaryBreakdownText;
        [SerializeField] private Image[] summaryStarImages;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private TMP_Text[] summaryBadgeValues;
        [SerializeField] private Image summaryQualityMeterFill;
        [SerializeField] private TMP_Text summaryQualityValueText;
        [SerializeField] private Image summarySatisfactionMeterFill;
        [SerializeField] private TMP_Text summarySatisfactionValueText;
        [SerializeField] private TextMeshProUGUI summaryFinalScoreText;
        [SerializeField] private Button upgradeShopButton;
        [SerializeField] private TMP_Text upgradeShopButtonLabel;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private TMP_Text playAgainButtonLabel;
        [SerializeField] private Button summaryMainMenuButton;

        [Header("Endless Leaderboard Submission")]
        [SerializeField] private GameObject leaderboardSubmitGroup;
        [SerializeField] private TMP_InputField leaderboardNameInput;
        [SerializeField] private Button mobileNamePromptButton;
        [SerializeField] private Button submitLeaderboardButton;
        [SerializeField] private TMP_Text submitLeaderboardButtonLabel;
        [SerializeField] private TMP_Text leaderboardSubmitStatusText;
        [SerializeField] private Button viewLeaderboardButton;
        [SerializeField] private LeaderboardPanelController endlessLeaderboardPanel;

        [Header("Endless Mode Roguelike Draft Modal")]
        [SerializeField] private GameObject endlessDraftModalRoot;
        [SerializeField] private TMP_Text endlessDraftTitleText;
        [SerializeField] private TMP_Text endlessDraftSubtitleText;
        [SerializeField] private Button[] endlessDraftCardButtons;
        [SerializeField] private TMP_Text[] endlessDraftCardStackTexts;
        [SerializeField] private TMP_Text[] endlessDraftCardStatsTexts;

        private GameMode activeMode = GameMode.CampaignDay;
        private int activeDay = 1;
        private DayShiftConfig activeDayConfig;
        private bool isTimeOfDayShiftMode;
        private TimeOfDay activeTimeOfDay = TimeOfDay.Breakfast;
        private TimeOfDayShiftDefinition activeTimeOfDayConfig;
        private TimeOfDay? newlyUnlockedTimeOfDayShift;

        private float remainingTime;
        private float elapsedEndlessSeconds;
        private bool isLevelActive;
        private bool isHelpPaused;
        private bool isPauseMenuOpen;
        private bool isEndlessDraftOpen;
        private bool hasShiftEnded;
        private bool hasSubmittedLeaderboardScore;

        private int livesRemaining = ProgressionConfig.EndlessMaxLives;
        private int currentEndlessTier;
        private int nextEndlessDraftQuota = ProgressionConfig.EndlessDraftQuotaStep;

        private int totalScore;
        private int baseDishPointsTotal;
        private int qualityBonusTotal;
        private int comboBonusTotal;
        private int drinkPointsTotal;
        private int dishesServedCount;
        private int drinksServedCount;
        private int combosCompletedCount;
        private int customersCompletedCount;
        private int customersLostCount;
        private int currentStreak;
        private int highestComboStreak = 1;
        private float scoreMultiplier = 1f;

        private readonly List<float> satisfactionSamples = new List<float>();
        private readonly List<float> qualitySamples = new List<float>();

        public GameMode ActiveMode => activeMode;
        public int ActiveDay => activeDay;
        public bool IsEndlessMode => activeMode == GameMode.Endless;
        public bool IsEndlessDraftOpen => isEndlessDraftOpen;
        public int NextEndlessDraftQuota => nextEndlessDraftQuota;
        public bool IsHelpOrPauseOpen => isHelpPaused || isPauseMenuOpen || isEndlessDraftOpen;
        public bool IsTimerPausedForTutorial => guidedTutorial != null && guidedTutorial.IsRunning;
        public bool IsLevelActive => isLevelActive && !hasShiftEnded && !IsHelpOrPauseOpen;
        public float RemainingTime => remainingTime;
        public int TotalScore => totalScore;
        public int ShiftCustomerQuota => shiftCustomerQuota;
        public int LivesRemaining => livesRemaining;
        public int CurrentEndlessTier => currentEndlessTier;

        public event Action<bool> onLevelEnded;
        public event Action onAnyOrderProgress;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;

            if (summaryModalRoot != null) summaryModalRoot.SetActive(false);
            if (helpModalRoot != null) helpModalRoot.SetActive(false);
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            if (endlessDraftModalRoot != null) endlessDraftModalRoot.SetActive(false);
            if (leaderboardSubmitGroup != null) leaderboardSubmitGroup.SetActive(false);
            if (endlessLeaderboardPanel != null) endlessLeaderboardPanel.CloseOverlay();

            if (helpHudButton != null) helpHudButton.onClick.AddListener(OpenHelpModal);
            if (closeHelpButton != null) closeHelpButton.onClick.AddListener(CloseHelpModal);
            if (pauseHudButton != null) pauseHudButton.onClick.AddListener(OpenPauseMenu);
            if (resumeFromPauseButton != null) resumeFromPauseButton.onClick.AddListener(ClosePauseMenu);
            if (restartFromPauseButton != null) restartFromPauseButton.onClick.AddListener(RestartLevel);
            if (mainMenuFromPauseButton != null) mainMenuFromPauseButton.onClick.AddListener(GoToMainMenu);

            if (upgradeShopButton != null) upgradeShopButton.onClick.AddListener(GoToUpgradeShop);
            if (playAgainButton != null) playAgainButton.onClick.AddListener(RestartLevel);
            if (summaryMainMenuButton != null) summaryMainMenuButton.onClick.AddListener(GoToMainMenu);
            if (submitLeaderboardButton != null) submitLeaderboardButton.onClick.AddListener(SubmitEndlessScore);
            if (mobileNamePromptButton != null) mobileNamePromptButton.onClick.AddListener(PromptMobileNameInput);
            if (viewLeaderboardButton != null) viewLeaderboardButton.onClick.AddListener(OpenEndlessLeaderboard);

            if (endlessDraftCardButtons != null)
            {
                for (int i = 0; i < endlessDraftCardButtons.Length; i++)
                {
                    Button draftBtn = endlessDraftCardButtons[i];
                    if (draftBtn != null)
                    {
                        KitchenUpgradeId capturedId = (KitchenUpgradeId)i;
                        draftBtn.onClick.AddListener(() => SelectEndlessDraftUpgrade(capturedId));
                    }
                }
            }

            if (leaderboardNameInput != null)
            {
                leaderboardNameInput.characterLimit = LeaderboardSystem.MaxNameLength;
            }

            if (guidedTutorial != null)
            {
                guidedTutorial.onTutorialCompleted += HandleGuidedTutorialCompleted;
            }

            InitializeSessionConfig();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            RecipeDatabase.ActiveTimeOfDayShift = null;
            if (guidedTutorial != null)
            {
                guidedTutorial.onTutorialCompleted -= HandleGuidedTutorialCompleted;
            }
        }

        private void InitializeSessionConfig()
        {
            SaveData save = SaveSystem.GetOrCreateCurrent();
            activeMode = GameLaunchOptions.SelectedMode;
            isTimeOfDayShiftMode = false;
            activeTimeOfDayConfig = null;
            newlyUnlockedTimeOfDayShift = null;

            if (activeMode == GameMode.Endless)
            {
                ProgressionConfig.BeginEndlessRun();
                RecipeDatabase.ActiveTimeOfDayShift = null;
                activeDay = ProgressionConfig.TotalCampaignDays;
                livesRemaining = ProgressionConfig.EndlessMaxLives;
                elapsedEndlessSeconds = 0f;
                currentEndlessTier = 0;
                shiftCustomerQuota = 0;
                nextEndlessDraftQuota = ProgressionConfig.EndlessDraftQuotaStep;
            }
            else if (GameLaunchOptions.UseTimeOfDayShift ||
                     (GameProgressionManager.HasInstance && GameProgressionManager.Instance.IsTimeOfDayShiftSessionActive))
            {
                ProgressionConfig.EndEndlessRun();
                isTimeOfDayShiftMode = true;
                activeTimeOfDay = GameLaunchOptions.UseTimeOfDayShift
                    ? GameLaunchOptions.SelectedTimeOfDay
                    : GameProgressionManager.Instance.ActiveShift;
                activeTimeOfDayConfig = GameProgressionManager.EnsureCreated()?.GetShiftDefinition(activeTimeOfDay);

                int tier = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.pantryTier : ((int)activeTimeOfDay + 1);
                activeDay = Mathf.Clamp(tier, 1, ProgressionConfig.TotalCampaignDays);
                activeDayConfig = ProgressionConfig.GetDayConfig(activeDay);
                levelDurationSeconds = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDurationSeconds : activeDayConfig.durationSeconds;
                shiftCustomerQuota = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.customerQuota : activeDayConfig.customerQuota;
                remainingTime = levelDurationSeconds;
                RecipeDatabase.ActiveTimeOfDayShift = activeTimeOfDay;
            }
            else
            {
                ProgressionConfig.EndEndlessRun();
                RecipeDatabase.ActiveTimeOfDayShift = null;
                int resolvedDay = GameLaunchOptions.SelectedDay > 0
                    ? GameLaunchOptions.SelectedDay
                    : save.currentDay;
                activeDay = Mathf.Clamp(resolvedDay, 1, ProgressionConfig.TotalCampaignDays);
                activeDayConfig = ProgressionConfig.GetDayConfig(activeDay);
                levelDurationSeconds = activeDayConfig.durationSeconds;
                shiftCustomerQuota = activeDayConfig.customerQuota;
                remainingTime = levelDurationSeconds;
            }

            scoreMultiplier = ProgressionConfig.GetScoreMultiplier(save);
        }

        private void Start()
        {
            SaveData save = SaveSystem.GetOrCreateCurrent();
            if (isTimeOfDayShiftMode)
            {
                CustomerManager.Instance?.ConfigureForShift(activeTimeOfDay, save);
            }
            else
            {
                CustomerManager.Instance?.ConfigureForSession(activeMode, activeDay, save);
            }

            int unlockTier = activeMode == GameMode.Endless ? 3 : activeDay;
            GameSceneResponsiveLayout layout = FindAnyObjectByType<GameSceneResponsiveLayout>();
            if (layout != null)
            {
                layout.ConfigureIngredientTier(unlockTier);
            }

            isLevelActive = true;
            GameAudioManager.Instance?.PlayMusicForGameMode(activeMode);

            bool shouldRunTutorial = isTimeOfDayShiftMode
                ? (activeTimeOfDay == TimeOfDay.Breakfast && !save.breakfastServingCompleted && guidedTutorial != null)
                : (activeMode == GameMode.CampaignDay && activeDay == 1 && guidedTutorial != null);

            if (shouldRunTutorial)
            {
                guidedTutorial.BeginTutorial();
                CustomerManager.Instance?.TrySpawnCustomer(forceTutorialMeal: true);
                string guideHeader = isTimeOfDayShiftMode
                    ? "Breakfast Guided Shift — Follow the 4-Step Guide! (Tap ? Help anytime)"
                    : "Day 1 Guided Shift — Follow the 4-Step Guide! (Tap ? Help anytime)";
                DishNotificationUI.Instance?.ShowNotification(guideHeader);
            }
            else
            {
                ShowShiftStartBanner();
            }

            RefreshHud();
        }

        private void Update()
        {
            if (WasEscapePressedThisFrame() && !hasShiftEnded && !isEndlessDraftOpen)
            {
                if (isHelpPaused) CloseHelpModal();
                else if (isPauseMenuOpen) ClosePauseMenu();
                else OpenPauseMenu();
            }

            if (!IsLevelActive) return;
            if (IsTimerPausedForTutorial)
            {
                RefreshHud();
                return;
            }

            if (activeMode == GameMode.Endless)
            {
                elapsedEndlessSeconds += Time.deltaTime;
                RefreshHud();
                return;
            }

            remainingTime -= Time.deltaTime;
            if (remainingTime <= 0f)
            {
                remainingTime = 0f;
                RefreshHud();
                EndLevel(completedQuota: false);
                return;
            }

            RefreshHud();
        }

        private void HandleGuidedTutorialCompleted()
        {
            CustomerManager.Instance?.ResumeAfterTutorial();
            RefreshHud();
        }

        public void OpenHelpModal()
        {
            if (hasShiftEnded || isEndlessDraftOpen) return;
            if (isPauseMenuOpen)
            {
                isPauseMenuOpen = false;
                if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            }

            isHelpPaused = true;
            if (helpModalRoot != null) helpModalRoot.SetActive(true);
            SyncTimeScale();
        }

        public void CloseHelpModal()
        {
            isHelpPaused = false;
            if (helpModalRoot != null) helpModalRoot.SetActive(false);
            SyncTimeScale();
        }

        public void OpenPauseMenu()
        {
            if (hasShiftEnded || isEndlessDraftOpen) return;
            if (isHelpPaused)
            {
                isHelpPaused = false;
                if (helpModalRoot != null) helpModalRoot.SetActive(false);
            }

            isPauseMenuOpen = true;
            if (pauseShiftSubtitleText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    pauseShiftSubtitleText.text = $"Endless Rush  |  Kitchen Rank {ProgressionConfig.EndlessKitchenRank}/{ProgressionConfig.EndlessMaxKitchenRank}  |  Lives: {livesRemaining}/3";
                }
                else if (isTimeOfDayShiftMode)
                {
                    string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                    pauseShiftSubtitleText.text = $"{shiftLabel} Shift  |  Orders: {customersCompletedCount}/{shiftCustomerQuota}";
                }
                else
                {
                    pauseShiftSubtitleText.text = $"Day {activeDay}/3: {activeDayConfig.shiftTitle}  |  Orders: {customersCompletedCount}/{shiftCustomerQuota}";
                }
            }
            if (pauseModalRoot != null) pauseModalRoot.SetActive(true);
            SyncTimeScale();
        }

        public void ClosePauseMenu()
        {
            isPauseMenuOpen = false;
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            SyncTimeScale();
        }

        public void OpenEndlessDraftModal()
        {
            if (hasShiftEnded || activeMode != GameMode.Endless || !ProgressionConfig.CanDraftEndlessUpgrade) return;

            if (isHelpPaused)
            {
                isHelpPaused = false;
                if (helpModalRoot != null) helpModalRoot.SetActive(false);
            }
            if (isPauseMenuOpen)
            {
                isPauseMenuOpen = false;
                if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            }

            isEndlessDraftOpen = true;
            SyncTimeScale();
            GameAudioManager.Instance?.PlayComboStreak();

            int currentRank = ProgressionConfig.EndlessKitchenRank;
            int nextRank = currentRank + 1;

            if (endlessDraftTitleText != null)
            {
                endlessDraftTitleText.text = $"Kitchen Rank Up! (Rank {currentRank} -> {nextRank}/{ProgressionConfig.EndlessMaxKitchenRank})";
            }
            if (endlessDraftSubtitleText != null)
            {
                endlessDraftSubtitleText.text = $"Quota Milestone Reached ({customersCompletedCount} Customers Served)! Pick 1 Upgrade to Continue:";
            }

            for (int i = 0; i < 3; i++)
            {
                KitchenUpgradeId id = (KitchenUpgradeId)i;
                int stacks = ProgressionConfig.GetEndlessUpgradeStacks(id);

                if (endlessDraftCardStackTexts != null && i < endlessDraftCardStackTexts.Length && endlessDraftCardStackTexts[i] != null)
                {
                    endlessDraftCardStackTexts[i].text = $"Current Lv {stacks} -> <color=#4ADE80>Lv {stacks + 1}</color>";
                }
                if (endlessDraftCardStatsTexts != null && i < endlessDraftCardStatsTexts.Length && endlessDraftCardStatsTexts[i] != null)
                {
                    endlessDraftCardStatsTexts[i].text = ProgressionConfig.BuildEndlessDraftPreview(id);
                }
                if (endlessDraftCardButtons != null && i < endlessDraftCardButtons.Length && endlessDraftCardButtons[i] != null)
                {
                    endlessDraftCardButtons[i].interactable = true;
                }
            }

            if (endlessDraftModalRoot != null)
            {
                endlessDraftModalRoot.SetActive(true);
            }
        }

        public void SelectEndlessDraftUpgrade(KitchenUpgradeId id)
        {
            if (!isEndlessDraftOpen || activeMode != GameMode.Endless) return;

            if (!ProgressionConfig.ApplyEndlessDraftUpgrade(id))
            {
                CloseEndlessDraftModal();
                return;
            }

            nextEndlessDraftQuota += ProgressionConfig.EndlessDraftQuotaStep;

            // Hot-apply new roguelike stats across all active kitchen systems immediately
            scoreMultiplier = ProgressionConfig.GetScoreMultiplier(SaveSystem.Current);
            PrepStation prep = FindAnyObjectByType<PrepStation>();
            if (prep != null)
            {
                prep.ApplyUpgradeBonuses();
            }
            CustomerManager.Instance?.RefreshEndlessHospitalityBonus(currentEndlessTier);

            GameAudioManager.Instance?.PlaySatisfied();

            int newRank = ProgressionConfig.EndlessKitchenRank;
            string rankTag = newRank >= ProgressionConfig.EndlessMaxKitchenRank
                ? $"Kitchen Rank {newRank}/{ProgressionConfig.EndlessMaxKitchenRank} (MAX!)"
                : $"Kitchen Rank {newRank}/{ProgressionConfig.EndlessMaxKitchenRank}";
            DishNotificationUI.Instance?.ShowNotification($"{rankTag} — Drafted {ProgressionConfig.GetUpgradeDisplayName(id)}!");

            CloseEndlessDraftModal();
            RefreshHud();
        }

        private void CloseEndlessDraftModal()
        {
            isEndlessDraftOpen = false;
            if (endlessDraftModalRoot != null) endlessDraftModalRoot.SetActive(false);
            SyncTimeScale();
        }

        private void SyncTimeScale()
        {
            Time.timeScale = (isHelpPaused || isPauseMenuOpen || isEndlessDraftOpen) ? 0f : 1f;
        }

        private void ShowShiftStartBanner()
        {
            if (activeMode == GameMode.Endless)
            {
                DishNotificationUI.Instance?.ShowNotification("Endless Rush! 3 Lives & Full 12-Ingredient Pantry!");
            }
            else if (isTimeOfDayShiftMode)
            {
                string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                string menuLine = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.GetMenuPreviewLine() : string.Empty;
                DishNotificationUI.Instance?.ShowNotification(
                    $"{shiftLabel} Serving Open — Serve {shiftCustomerQuota} Customers! ({menuLine})");
            }
            else if (activeDay == 2)
            {
                DishNotificationUI.Instance?.ShowNotification(
                    $"Day 2: {activeDayConfig.shiftTitle} — New Pantry: Onion, Garlic, Greens & Potato!");
            }
            else if (activeDay >= 3)
            {
                DishNotificationUI.Instance?.ShowNotification(
                    $"Day 3: {activeDayConfig.shiftTitle} — New Pantry: Cabbage, Carrots, Pork & Pepper!");
            }
            else
            {
                DishNotificationUI.Instance?.ShowNotification(
                    $"Day {activeDay}: {activeDayConfig.shiftTitle} — Serve {shiftCustomerQuota} Customers!");
            }
        }

        public void RegisterMealDelivery(int basePoints, float combinedQuality, float satisfaction, bool wasAccurate = true, bool completesMealDrinkCombo = false)
        {
            if (!IsLevelActive) return;

            dishesServedCount++;
            if (wasAccurate)
            {
                currentStreak++;
                if (currentStreak > highestComboStreak)
                {
                    highestComboStreak = currentStreak;
                }
            }
            else
            {
                currentStreak = 0;
            }

            int qualityBonus = Mathf.RoundToInt(basePoints * Mathf.Clamp01(combinedQuality) * 0.5f);
            int streakBonus = currentStreak > 1 ? Mathf.Min((currentStreak - 1) * 15, 75) : 0;

            int scaledBase = Mathf.RoundToInt(basePoints * scoreMultiplier);
            int scaledBonus = Mathf.RoundToInt((qualityBonus + streakBonus) * scoreMultiplier);

            baseDishPointsTotal += scaledBase;
            qualityBonusTotal += scaledBonus;
            totalScore += scaledBase + scaledBonus;

            qualitySamples.Add(combinedQuality);
            satisfactionSamples.Add(satisfaction);

            if (!wasAccurate)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
            }
            else if (completesMealDrinkCombo || currentStreak >= 2)
            {
                GameAudioManager.Instance?.PlayComboStreak();
            }
            else
            {
                GameAudioManager.Instance?.PlaySatisfied();
            }

            onAnyOrderProgress?.Invoke();
            guidedTutorial?.NotifyDishServed();
            RefreshHud();
        }

        public void RegisterDrinkDelivery(int drinkPoints, bool isComboWithMeal, float satisfaction)
        {
            if (!IsLevelActive) return;

            drinksServedCount++;
            int scaledDrink = Mathf.RoundToInt(drinkPoints * scoreMultiplier);
            drinkPointsTotal += scaledDrink;
            totalScore += scaledDrink;

            if (isComboWithMeal)
            {
                int scaledCombo = Mathf.RoundToInt(comboBonusPoints * scoreMultiplier);
                combosCompletedCount++;
                comboBonusTotal += scaledCombo;
                totalScore += scaledCombo;
                GameAudioManager.Instance?.PlayComboStreak();
            }

            if (satisfaction >= 0f)
            {
                satisfactionSamples.Add(satisfaction);
            }

            onAnyOrderProgress?.Invoke();
            RefreshHud();
        }

        public void RegisterComboCompletion()
        {
            if (!IsLevelActive) return;

            int scaledCombo = Mathf.RoundToInt(comboBonusPoints * scoreMultiplier);
            combosCompletedCount++;
            comboBonusTotal += scaledCombo;
            totalScore += scaledCombo;
            RefreshHud();
        }

        public void RegisterCustomerOrderCompleted()
        {
            if (!IsLevelActive) return;

            customersCompletedCount++;
            onAnyOrderProgress?.Invoke();
            guidedTutorial?.NotifyDishServed();

            if (activeMode == GameMode.Endless)
            {
                int nextTier = ProgressionConfig.GetEndlessRushTier(customersCompletedCount);
                if (nextTier > currentEndlessTier)
                {
                    currentEndlessTier = nextTier;
                    CustomerManager.Instance?.UpdateEndlessDifficulty(currentEndlessTier);
                    DishNotificationUI.Instance?.ShowNotification(
                        $"Rush Level {currentEndlessTier + 1}! Customers Arrive Faster & Less Patience!");
                }

                RefreshHud();

                if (ProgressionConfig.CanDraftEndlessUpgrade && customersCompletedCount >= nextEndlessDraftQuota)
                {
                    OpenEndlessDraftModal();
                }
                return;
            }

            RefreshHud();

            if (shiftCustomerQuota > 0 && customersCompletedCount >= shiftCustomerQuota)
            {
                EndLevel(completedQuota: true);
            }
        }

        public void RegisterCustomerLost()
        {
            if (!IsLevelActive) return;

            customersLostCount++;
            currentStreak = 0;
            satisfactionSamples.Add(0f);

            if (activeMode == GameMode.Endless)
            {
                livesRemaining = Mathf.Max(0, livesRemaining - 1);
                int strikes = ProgressionConfig.EndlessMaxLives - livesRemaining;
                if (livesRemaining > 0)
                {
                    string lifeWord = livesRemaining == 1 ? "Life" : "Lives";
                    DishNotificationUI.Instance?.ShowNotification(
                        $"Strike {strikes}/{ProgressionConfig.EndlessMaxLives}! {livesRemaining} {lifeWord} Remaining!");
                }

                RefreshHud();
                if (livesRemaining <= 0)
                {
                    EndLevel(completedQuota: false);
                }
                return;
            }

            RefreshHud();
        }

        private void EndLevel(bool completedQuota)
        {
            if (hasShiftEnded) return;
            hasShiftEnded = true;
            isLevelActive = false;
            isHelpPaused = false;
            isPauseMenuOpen = false;
            isEndlessDraftOpen = false;
            Time.timeScale = 1f;

            if (helpModalRoot != null) helpModalRoot.SetActive(false);
            if (pauseModalRoot != null) pauseModalRoot.SetActive(false);
            if (endlessDraftModalRoot != null) endlessDraftModalRoot.SetActive(false);

            int timeBonus = activeMode == GameMode.CampaignDay
                ? Mathf.RoundToInt(Mathf.Max(0f, remainingTime) * pointsPerRemainingSecond)
                : 0;
            totalScore += timeBonus;

            float avgQuality = ComputeAverage(qualitySamples);
            float avgSatisfaction = ComputeAverage(satisfactionSamples);

            SaveData save = SaveSystem.GetOrCreateCurrent();
            save.dishesServed += dishesServedCount;
            save.coins += Mathf.Max(0, totalScore / 20);

            bool newlyUnlockedEndless = false;
            int awardedSkillPoints = 0;

            if (activeMode == GameMode.Endless)
            {
                if (totalScore > save.endlessHighScore) save.endlessHighScore = totalScore;
                if (customersCompletedCount > save.endlessBestServed) save.endlessBestServed = customersCompletedCount;
            }
            else
            {
                if (totalScore > save.highScore) save.highScore = totalScore;

                if (completedQuota)
                {
                    awardedSkillPoints = 1;
                    save.skillPoints += awardedSkillPoints;
                    save.highestDayCleared = Mathf.Max(save.highestDayCleared, activeDay);
                    GameLaunchOptions.LastClearedDay = activeDay;

                    if (isTimeOfDayShiftMode)
                    {
                        bool wasEndlessAlreadyUnlocked = save.endlessModeUnlocked;
                        GameProgressionManager.EnsureCreated()?.MarkActiveShiftServingCompleted(out newlyUnlockedTimeOfDayShift);
                        if (activeTimeOfDay == TimeOfDay.Dinner && !wasEndlessAlreadyUnlocked)
                        {
                            newlyUnlockedEndless = true;
                        }
                    }

                    if (activeDay >= ProgressionConfig.TotalCampaignDays)
                    {
                        if (!save.endlessModeUnlocked) newlyUnlockedEndless = true;
                        save.endlessModeUnlocked = true;
                        save.currentDay = ProgressionConfig.TotalCampaignDays;
                    }
                    else
                    {
                        save.currentDay = activeDay + 1;
                    }
                }
            }

            SaveSystem.Save();
            if (completedQuota) GameAudioManager.Instance?.PlayVictory();
            else GameAudioManager.Instance?.PlayFail();
            PopulateSummaryModal(completedQuota, newlyUnlockedEndless, awardedSkillPoints, timeBonus, avgQuality, avgSatisfaction, save);
            RefreshHud();
            onLevelEnded?.Invoke(completedQuota);
        }

        private void PopulateSummaryModal(
            bool completedQuota,
            bool newlyUnlockedEndless,
            int awardedSkillPoints,
            int timeBonus,
            float avgQualityNormalized,
            float avgSatisfactionNormalized,
            SaveData save)
        {
            if (summaryModalRoot != null)
            {
                summaryModalRoot.SetActive(true);
            }

            if (summaryHeroIcon != null)
            {
                Sprite targetHero = (activeMode == GameMode.CampaignDay && !completedQuota) ? retryHeroSprite : victoryHeroSprite;
                if (targetHero != null) summaryHeroIcon.sprite = targetHero;
            }

            int earnedStars = ComputeEarnedStars(completedQuota, avgSatisfactionNormalized);
            if (summaryStarImages != null)
            {
                for (int i = 0; i < summaryStarImages.Length; i++)
                {
                    Image starImg = summaryStarImages[i];
                    if (starImg == null) continue;
                    bool lit = i < earnedStars;
                    if (lit && starFilledSprite != null) starImg.sprite = starFilledSprite;
                    else if (!lit && starEmptySprite != null) starImg.sprite = starEmptySprite;
                    starImg.color = Color.white;
                }
            }

            if (summaryTitleText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    summaryTitleText.text = "Endless Shift Over — 3 Strikes!";
                    summaryTitleText.color = new Color(0.98f, 0.75f, 0.14f, 1f);
                }
                else if (isTimeOfDayShiftMode)
                {
                    string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                    if (completedQuota && newlyUnlockedTimeOfDayShift.HasValue)
                    {
                        summaryTitleText.text = $"{shiftLabel} Complete — {newlyUnlockedTimeOfDayShift.Value} Unlocked!";
                        summaryTitleText.color = new Color(0.29f, 0.87f, 0.50f, 1f);
                    }
                    else if (completedQuota && activeTimeOfDay == TimeOfDay.Dinner)
                    {
                        summaryTitleText.text = newlyUnlockedEndless
                            ? "Dinner Cleared — Endless Unlocked!"
                            : "Dinner Shift Complete!";
                        summaryTitleText.color = new Color(0.98f, 0.75f, 0.14f, 1f);
                    }
                    else if (completedQuota)
                    {
                        summaryTitleText.text = $"{shiftLabel} Shift Complete!";
                        summaryTitleText.color = new Color(0.29f, 0.87f, 0.50f, 1f);
                    }
                    else
                    {
                        summaryTitleText.text = $"{shiftLabel} Shift — Failed";
                        summaryTitleText.color = new Color(0.97f, 0.44f, 0.44f, 1f);
                    }
                }
                else if (completedQuota && activeDay >= ProgressionConfig.TotalCampaignDays)
                {
                    summaryTitleText.text = newlyUnlockedEndless
                        ? "Day 3 Cleared — Endless Unlocked!"
                        : "Day 3 Shift Complete!";
                    summaryTitleText.color = new Color(0.98f, 0.75f, 0.14f, 1f);
                }
                else if (completedQuota)
                {
                    summaryTitleText.text = $"Day {activeDay} Shift Complete!";
                    summaryTitleText.color = new Color(0.29f, 0.87f, 0.50f, 1f);
                }
                else
                {
                    summaryTitleText.text = $"Day {activeDay} — Shift Failed";
                    summaryTitleText.color = new Color(0.97f, 0.44f, 0.44f, 1f);
                }
            }

            if (summaryBreakdownText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    summaryBreakdownText.text = $"Time Survived: {FormatTime(elapsedEndlessSeconds)}   |   Rush Tier Reached: Lv {currentEndlessTier + 1}";
                }
                else if (isTimeOfDayShiftMode)
                {
                    string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                    summaryBreakdownText.text = completedQuota
                        ? $"{shiftLabel} Serving Cleared   |   Time Bonus: +{timeBonus} pts ({FormatTime(remainingTime)} left)"
                        : $"{shiftLabel} Shift   |   Serve {shiftCustomerQuota} customers to clear & unlock the next shift";
                }
                else
                {
                    summaryBreakdownText.text = completedQuota
                        ? $"Day {activeDay}: {activeDayConfig.shiftTitle}   |   Time Bonus: +{timeBonus} pts ({FormatTime(remainingTime)} left)"
                        : $"Day {activeDay}: {activeDayConfig.shiftTitle}   |   Reach {shiftCustomerQuota} customers to clear the shift";
                }
            }

            // 4 Visual Stat Badges
            if (summaryBadgeValues != null && summaryBadgeValues.Length >= 4)
            {
                summaryBadgeValues[0].text = activeMode == GameMode.Endless
                    ? $"{customersCompletedCount} Served\n(Best {save.endlessBestServed})"
                    : $"{customersCompletedCount} / {shiftCustomerQuota}\n(Lost: {customersLostCount})";

                summaryBadgeValues[1].text = $"{dishesServedCount} Dishes\n{drinksServedCount} Drinks";

                summaryBadgeValues[2].text = $"{combosCompletedCount} Combos\nBest x{highestComboStreak}";

                summaryBadgeValues[3].text = activeMode == GameMode.Endless
                    ? $"Best Score\n{save.endlessHighScore}"
                    : (completedQuota ? $"+{awardedSkillPoints} Skill Pt\n(Total SP: {save.skillPoints})" : "0 Skill Pts\nTry Again!");
            }

            if (summaryQualityMeterFill != null) summaryQualityMeterFill.fillAmount = Mathf.Clamp01(avgQualityNormalized);
            if (summaryQualityValueText != null) summaryQualityValueText.text = $"{avgQualityNormalized * 100f:F0}%";

            if (summarySatisfactionMeterFill != null) summarySatisfactionMeterFill.fillAmount = Mathf.Clamp01(avgSatisfactionNormalized);
            if (summarySatisfactionValueText != null) summarySatisfactionValueText.text = $"{avgSatisfactionNormalized * 100f:F0}%";

            if (summaryFinalScoreText != null)
            {
                summaryFinalScoreText.text = $"Final Score: {totalScore:N0}";
            }

            bool showUpgradeShop = activeMode == GameMode.CampaignDay && completedQuota && upgradeShopButton != null;
            if (upgradeShopButton != null)
            {
                upgradeShopButton.gameObject.SetActive(showUpgradeShop);
            }
            if (upgradeShopButtonLabel != null && showUpgradeShop)
            {
                if (isTimeOfDayShiftMode)
                {
                    upgradeShopButtonLabel.text = newlyUnlockedTimeOfDayShift.HasValue
                        ? $"Continue ({newlyUnlockedTimeOfDayShift.Value} Unlocked)"
                        : "Select Time of Day";
                }
                else
                {
                    upgradeShopButtonLabel.text = activeDay >= ProgressionConfig.TotalCampaignDays
                        ? "Upgrade Shop (Endless)"
                        : "Upgrade Shop (+1 SP)";
                }
            }

            if (playAgainButtonLabel != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    playAgainButtonLabel.text = "Play Again";
                }
                else if (isTimeOfDayShiftMode)
                {
                    string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                    playAgainButtonLabel.text = completedQuota ? $"Replay {shiftLabel}" : $"Retry {shiftLabel}";
                }
                else
                {
                    playAgainButtonLabel.text = completedQuota ? $"Replay Day {activeDay}" : $"Retry Day {activeDay}";
                }
            }

            bool showEndlessLeaderboard = activeMode == GameMode.Endless;
            if (leaderboardSubmitGroup != null) leaderboardSubmitGroup.SetActive(showEndlessLeaderboard);
            if (viewLeaderboardButton != null) viewLeaderboardButton.gameObject.SetActive(showEndlessLeaderboard);

            if (showEndlessLeaderboard)
            {
                hasSubmittedLeaderboardScore = false;
                if (leaderboardNameInput != null)
                {
                    leaderboardNameInput.characterLimit = LeaderboardSystem.MaxNameLength;
                    leaderboardNameInput.text = LeaderboardSystem.GetLastPlayerName();
                    leaderboardNameInput.interactable = true;
                }
                if (mobileNamePromptButton != null)
                {
                    mobileNamePromptButton.gameObject.SetActive(BrowserStorageBridge.IsMobileBrowser());
                }
                if (submitLeaderboardButton != null) submitLeaderboardButton.interactable = true;
                if (submitLeaderboardButtonLabel != null) submitLeaderboardButtonLabel.text = "Save Score";
                if (leaderboardSubmitStatusText != null)
                {
                    leaderboardSubmitStatusText.text = "Enter up to 8 characters — saves in your browser!";
                }
            }
        }

        private int ComputeEarnedStars(bool completedQuota, float avgSatisfactionNormalized)
        {
            if (activeMode == GameMode.Endless)
            {
                if (customersCompletedCount >= 14) return 3;
                if (customersCompletedCount >= 7) return 2;
                if (customersCompletedCount >= 2) return 1;
                return 0;
            }

            if (!completedQuota) return customersCompletedCount > 0 ? 1 : 0;
            if (avgSatisfactionNormalized >= 0.80f && customersLostCount <= 1) return 3;
            if (avgSatisfactionNormalized >= 0.55f || remainingTime >= 30f) return 2;
            return 1;
        }

        public void PromptMobileNameInput()
        {
            if (hasSubmittedLeaderboardScore || leaderboardNameInput == null) return;
            if (BrowserStorageBridge.TryPromptMobileInput("Enter Player Name (Max 8 Characters):", leaderboardNameInput.text, out string entered))
            {
                leaderboardNameInput.text = LeaderboardSystem.SanitizeName(entered);
            }
        }

        public void SubmitEndlessScore()
        {
            if (activeMode != GameMode.Endless || hasSubmittedLeaderboardScore) return;

            string rawName = leaderboardNameInput != null ? leaderboardNameInput.text : string.Empty;
            string cleanName = LeaderboardSystem.SanitizeName(rawName);
            if (leaderboardNameInput != null)
            {
                leaderboardNameInput.text = cleanName;
                leaderboardNameInput.interactable = false;
            }

            int rank = LeaderboardSystem.AddEntry(
                cleanName,
                totalScore,
                elapsedEndlessSeconds,
                dishesServedCount,
                highestComboStreak);

            hasSubmittedLeaderboardScore = true;
            if (submitLeaderboardButton != null) submitLeaderboardButton.interactable = false;
            if (submitLeaderboardButtonLabel != null) submitLeaderboardButtonLabel.text = "Saved!";
            if (leaderboardSubmitStatusText != null)
            {
                leaderboardSubmitStatusText.text = rank > 0
                    ? $"<color=#4ADE80>Saved '{cleanName}' to Browser Leaderboard (#{rank})!</color>"
                    : $"<color=#FDE047>Saved '{cleanName}'!</color>";
            }

            OpenEndlessLeaderboard();
        }

        public void OpenEndlessLeaderboard()
        {
            if (endlessLeaderboardPanel != null)
            {
                endlessLeaderboardPanel.OpenOverlay();
            }
        }

        public void GoToUpgradeShop()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            if (isTimeOfDayShiftMode)
            {
                GameProgressionManager.EnsureCreated()?.ReturnToShiftSelectScene();
                return;
            }

            GameLaunchOptions.LoadFromSave = true;
            LoadingBridge.LoadScene(UpgradeShopSceneName, loadFromSave: true);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            GameLaunchOptions.SelectedMode = activeMode;
            GameLaunchOptions.SelectedDay = activeMode == GameMode.CampaignDay ? activeDay : 0;
            GameLaunchOptions.UseTimeOfDayShift = isTimeOfDayShiftMode;
            if (isTimeOfDayShiftMode)
            {
                GameLaunchOptions.SelectedTimeOfDay = activeTimeOfDay;
                RecipeDatabase.ActiveTimeOfDayShift = activeTimeOfDay;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void GoToMainMenu()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            GameProgressionManager.EnsureCreated()?.EndServingSessionContext();
            SceneManager.LoadScene("mainmenuscene");
        }

        private void RefreshHud()
        {
            if (dayModeBadgeText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    int kr = ProgressionConfig.EndlessKitchenRank;
                    dayModeBadgeText.text = kr >= ProgressionConfig.EndlessMaxKitchenRank
                        ? $"Rank {kr}/{ProgressionConfig.EndlessMaxKitchenRank} MAX"
                        : $"Kitchen Rank {kr}/{ProgressionConfig.EndlessMaxKitchenRank}";
                }
                else if (isTimeOfDayShiftMode)
                {
                    string shiftLabel = activeTimeOfDayConfig != null ? activeTimeOfDayConfig.shiftDisplayName : activeTimeOfDay.ToString();
                    dayModeBadgeText.text = $"{shiftLabel} Shift";
                }
                else
                {
                    dayModeBadgeText.text = $"Day {activeDay}/{ProgressionConfig.TotalCampaignDays}";
                }
            }

            if (timerText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    timerText.text = $"Shift: {FormatTime(elapsedEndlessSeconds)}";
                }
                else if (IsTimerPausedForTutorial)
                {
                    timerText.text = $"<color=#FDE047>Guide {FormatTime(remainingTime)}</color>";
                }
                else
                {
                    string formatted = FormatTime(remainingTime);
                    timerText.text = remainingTime <= 30f && IsLevelActive
                        ? $"<color=#EF4444>Time: {formatted}</color>"
                        : $"Time: {formatted}";
                }
            }

            if (timerFillBar != null)
            {
                float ratio = activeMode == GameMode.Endless
                    ? Mathf.Clamp01(livesRemaining / (float)ProgressionConfig.EndlessMaxLives)
                    : (levelDurationSeconds > 0f ? Mathf.Clamp01(remainingTime / levelDurationSeconds) : 0f);

                timerFillBar.fillAmount = ratio;
                if (ratio > 0.5f) timerFillBar.color = new Color(0.20f, 0.80f, 0.40f, 1f);
                else if (ratio > 0.25f) timerFillBar.color = new Color(0.96f, 0.72f, 0.14f, 1f);
                else timerFillBar.color = new Color(0.94f, 0.27f, 0.27f, 1f);

                if (timerThumbRect != null)
                {
                    float x = Mathf.Lerp(-timerTrackWidth * 0.5f, timerTrackWidth * 0.5f, ratio);
                    timerThumbRect.anchoredPosition = new Vector2(x, timerThumbRect.anchoredPosition.y);
                }
            }

            if (scoreText != null)
            {
                scoreText.text = $"Score: {totalScore}";
            }

            if (ordersText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    string livesColor = livesRemaining >= 3 ? "#4ADE80" : (livesRemaining == 2 ? "#FBBF24" : "#EF4444");
                    ordersText.text = $"<color={livesColor}>Lives: {livesRemaining}/{ProgressionConfig.EndlessMaxLives}</color>";
                }
                else
                {
                    ordersText.text = $"Orders: {customersCompletedCount}/{shiftCustomerQuota}";
                }
            }

            if (comboText != null)
            {
                if (activeMode == GameMode.Endless)
                {
                    comboText.text = ProgressionConfig.CanDraftEndlessUpgrade
                        ? $"Quota: {customersCompletedCount}/{nextEndlessDraftQuota} | x{Mathf.Max(1, currentStreak)}"
                        : $"Served: {customersCompletedCount} | MAX Rank";
                }
                else
                {
                    comboText.text = currentStreak > 1 ? $"Streak x{currentStreak}" : "Streak x1";
                }
            }
        }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static string FormatTime(float seconds)
        {
            int displaySeconds = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int mins = displaySeconds / 60;
            int secs = displaySeconds % 60;
            return $"{mins:00}:{secs:00}";
        }

        private static float ComputeAverage(List<float> values)
        {
            if (values.Count == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return sum / values.Count;
        }
    }
}
