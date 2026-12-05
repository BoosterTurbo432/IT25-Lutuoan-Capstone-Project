using System;
using CookingSystem.Audio;
using CookingSystem.Core.Responsive;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CookingSystem.UI
{
    [Serializable]
    public class ShiftCardUI
    {
        public TimeOfDay shift;
        public Button selectButton;
        public Image cardBackground;
        public Image accentStrip;
        public Image placeholderArtIcon;
        public TMP_Text titleText;
        public TMP_Text subtitleText;
        public TMP_Text menuPreviewText;
        public TMP_Text statusBadgeText;
        public TMP_Text buttonLabelText;
        public GameObject lockOverlay;
        public TMP_Text lockReasonText;
        public GameObject completedBadge;
        public Image[] bestStarImages;
    }

    [Serializable]
    public class PrepStationCardUI
    {
        public Button stationButton;
        public Image cardBackground;
        public Image placeholderDishIcon;
        public TMP_Text stepNumberText;
        public TMP_Text dishActionTitleText;
        public TMP_Text categoryBadgeText;
        public TMP_Text statusText;
        public GameObject lockOverlay;
        public TMP_Text lockHintText;
        public GameObject completedBadge;
    }

    /// <summary>
    /// Dedicated UI controller for ShiftSelectScene.unity (temporary placeholder UI layout).
    /// Drives:
    /// 1. Panel A — Select Time of Day (Breakfast / Lunch / Dinner with dynamic lock/unlock states)
    /// 2. Panel B — Sequential Dish Prep (4 Cooking-Mama-style stations unlocking 1 -> 2 -> 3 -> 4 + gated START SERVING)
    /// 3. Panel C — Interactive Placeholder Prep Modal (easily swappable with per-dish minigames later)
    /// </summary>
    [DisallowMultipleComponent]
    public class ShiftProgressionUIController : MonoBehaviour
    {
        [Header("Top-Level Panels")]
        [SerializeField] private GameObject timeOfDayPanelRoot;
        [SerializeField] private GameObject dishPrepPanelRoot;
        [SerializeField] private GameObject prepMinigameModalRoot;

        [Header("Panel A — Select Time of Day")]
        [SerializeField] private TMP_Text overallProgressText;
        [SerializeField] private TMP_Text timeOfDayFeedbackText;
        [SerializeField] private ShiftCardUI[] shiftCards;
        [SerializeField] private Button backToMainMenuButton;
        [SerializeField] private Button resetProgressButton;
        [SerializeField] private Button upgradeShopButton;
        [SerializeField] private TMP_Text upgradeShopButtonLabel;
        [SerializeField] private Button karinderyaTwoPhaseModeButton;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        [Header("Panel B — Sequential Dish Prep")]
        [SerializeField] private TMP_Text prepShiftTitleText;
        [SerializeField] private TMP_Text prepShiftSubtitleText;
        [SerializeField] private TMP_Text prepProgressLabelText;
        [SerializeField] private Image prepProgressBarFill;
        [SerializeField] private PrepStationCardUI[] prepStationCards;
        [SerializeField] private Button backToTimeOfDayButton;
        [SerializeField] private Button startServingButton;
        [SerializeField] private Image startServingButtonImage;
        [SerializeField] private TMP_Text startServingButtonLabel;
        [SerializeField] private GameObject startServingLockIcon;
        [SerializeField] private TMP_Text startServingHintText;

        [Header("Panel C — Placeholder Prep Modal")]
        [SerializeField] private TMP_Text modalDishTitleText;
        [SerializeField] private TMP_Text modalStepSubtitleText;
        [SerializeField] private TMP_Text modalInstructionsText;
        [SerializeField] private Image modalPrepProgressFill;
        [SerializeField] private TMP_Text modalPrepProgressText;
        [SerializeField] private Button modalTapPrepButton;
        [SerializeField] private TMP_Text modalTapPrepButtonLabel;
        [SerializeField] private Button modalQuickCompleteButton;
        [SerializeField] private Button modalCancelButton;

        [Header("Placeholder Styling Colors")]
        [SerializeField] private Color unlockedCardColor = new Color(0.20f, 0.16f, 0.13f, 0.96f);
        [SerializeField] private Color completedCardColor = new Color(0.14f, 0.25f, 0.18f, 0.96f);
        [SerializeField] private Color lockedCardColor = new Color(0.13f, 0.12f, 0.12f, 0.88f);
        [SerializeField] private Color activeServingBtnColor = new Color(0.16f, 0.68f, 0.36f, 1f);
        [SerializeField] private Color lockedServingBtnColor = new Color(0.32f, 0.32f, 0.34f, 0.9f);

        private const int PlaceholderPrepTapsRequired = 3;

        private GameProgressionManager progression;
        private TimeOfDay viewingShift = TimeOfDay.Breakfast;
        private int activeModalStationIndex = -1;
        private int currentModalTaps;
        private bool isShowingDishPrep;
        private bool isTransitioning;

        private void Awake()
        {
            progression = GameProgressionManager.EnsureCreated();

            if (backToMainMenuButton != null) backToMainMenuButton.onClick.AddListener(HandleBackToMainMenu);
            if (resetProgressButton != null) resetProgressButton.onClick.AddListener(HandleResetProgress);
            if (upgradeShopButton != null) upgradeShopButton.onClick.AddListener(HandleOpenUpgradeShop);
            if (karinderyaTwoPhaseModeButton != null) karinderyaTwoPhaseModeButton.onClick.AddListener(HandleOpenKarinderyaTwoPhaseMode);
            if (backToTimeOfDayButton != null) backToTimeOfDayButton.onClick.AddListener(ShowTimeOfDayPanel);
            if (startServingButton != null) startServingButton.onClick.AddListener(HandleStartServing);

            if (modalTapPrepButton != null) modalTapPrepButton.onClick.AddListener(HandleModalTapPrep);
            if (modalQuickCompleteButton != null) modalQuickCompleteButton.onClick.AddListener(HandleModalQuickComplete);
            if (modalCancelButton != null) modalCancelButton.onClick.AddListener(ClosePrepModal);

            if (shiftCards != null)
            {
                for (int i = 0; i < shiftCards.Length; i++)
                {
                    ShiftCardUI card = shiftCards[i];
                    if (card != null && card.selectButton != null)
                    {
                        TimeOfDay capturedShift = card.shift;
                        card.selectButton.onClick.AddListener(() => HandleShiftCardClicked(capturedShift));
                    }
                }
            }

            if (prepStationCards != null)
            {
                for (int i = 0; i < prepStationCards.Length; i++)
                {
                    PrepStationCardUI stationCard = prepStationCards[i];
                    if (stationCard != null && stationCard.stationButton != null)
                    {
                        int capturedIndex = i;
                        stationCard.stationButton.onClick.AddListener(() => HandlePrepStationClicked(capturedIndex));
                    }
                }
            }
        }

        private void OnEnable()
        {
            progression = GameProgressionManager.EnsureCreated();
            if (progression != null)
            {
                progression.OnProgressionChanged += RefreshAllViews;
            }

            ResponsiveViewportManager mgr = ResponsiveViewportManager.GetOrCreate();
            mgr.RegisterAdaptiveSceneHandler(GetReferenceResolution, HandleViewportProfile);
        }

        private void OnDisable()
        {
            if (progression != null)
            {
                progression.OnProgressionChanged -= RefreshAllViews;
            }

            if (ResponsiveViewportManager.Instance != null)
            {
                ResponsiveViewportManager.Instance.UnregisterAdaptiveSceneHandler(HandleViewportProfile);
            }
        }

        private static void HandleViewportProfile(ViewportProfile _) { }

        private void Start()
        {
            Time.timeScale = 1f;
            progression = GameProgressionManager.EnsureCreated();
            progression.LoadPersistedProgress();

            if (prepMinigameModalRoot != null) prepMinigameModalRoot.SetActive(false);
            ShowTimeOfDayPanel();
        }

        private void Update()
        {
            if (isTransitioning) return;

            if (WasBackPressedThisFrame())
            {
                if (prepMinigameModalRoot != null && prepMinigameModalRoot.activeSelf)
                {
                    ClosePrepModal();
                }
                else if (isShowingDishPrep)
                {
                    ShowTimeOfDayPanel();
                }
                else
                {
                    HandleBackToMainMenu();
                }
            }
        }

        #region Panel Switching

        public void ShowTimeOfDayPanel()
        {
            isShowingDishPrep = false;
            ClosePrepModal();

            if (timeOfDayPanelRoot != null) timeOfDayPanelRoot.SetActive(true);
            if (dishPrepPanelRoot != null) dishPrepPanelRoot.SetActive(false);

            RefreshTimeOfDayView();
        }

        public void ShowDishPrepPanel(TimeOfDay shift)
        {
            if (progression == null || !progression.IsShiftUnlocked(shift)) return;

            viewingShift = shift;
            progression.SelectShift(shift);
            isShowingDishPrep = true;
            ClosePrepModal();

            if (timeOfDayPanelRoot != null) timeOfDayPanelRoot.SetActive(false);
            if (dishPrepPanelRoot != null) dishPrepPanelRoot.SetActive(true);

            RefreshDishPrepView();
        }

        #endregion

        #region Button Handlers

        private void HandleShiftCardClicked(TimeOfDay shift)
        {
            if (isTransitioning || progression == null) return;

            if (!progression.IsShiftUnlocked(shift))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (timeOfDayFeedbackText != null)
                {
                    timeOfDayFeedbackText.text = progression.GetShiftLockReason(shift);
                }
                return;
            }

            isTransitioning = true;
            GameAudioManager.Instance?.PlayComboStreak();
            if (!progression.LaunchShiftInTwoPhaseMode(shift))
            {
                isTransitioning = false;
            }
        }

        private void HandlePrepStationClicked(int stationIndex)
        {
            if (isTransitioning || progression == null) return;

            if (!progression.IsDishPrepUnlocked(viewingShift, stationIndex))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                return;
            }

            GameAudioManager.Instance?.PlayTapPickup();
            OpenPrepModal(stationIndex);
        }

        private void OpenPrepModal(int stationIndex)
        {
            TimeOfDayShiftDefinition shiftDef = progression.GetShiftDefinition(viewingShift);
            if (shiftDef == null || shiftDef.dishes == null || stationIndex < 0 || stationIndex >= shiftDef.dishes.Count)
            {
                return;
            }

            activeModalStationIndex = stationIndex;
            currentModalTaps = progression.IsDishPrepped(viewingShift, stationIndex) ? PlaceholderPrepTapsRequired : 0;
            ShiftDishDefinition dish = shiftDef.dishes[stationIndex];

            if (modalDishTitleText != null) modalDishTitleText.text = dish.prepActionLabel;
            if (modalStepSubtitleText != null)
            {
                string kind = dish.category == ShiftItemCategory.Drink ? "Beverage Section" : "Cooking Station";
                modalStepSubtitleText.text = $"{shiftDef.shiftDisplayName}  •  Station {stationIndex + 1}/{shiftDef.dishes.Count} ({kind})";
            }
            if (modalInstructionsText != null)
            {
                modalInstructionsText.text = $"{dish.prepInstructions}\n<color=#CBD5E1><i>[Temporary Placeholder Minigame — Replace with Cooking Mama mini-game later]</i></color>";
            }

            RefreshPrepModalProgress();
            if (prepMinigameModalRoot != null) prepMinigameModalRoot.SetActive(true);
        }

        private void HandleModalTapPrep()
        {
            if (activeModalStationIndex < 0 || progression == null) return;

            currentModalTaps = Mathf.Min(PlaceholderPrepTapsRequired, currentModalTaps + 1);
            GameAudioManager.Instance?.PlayChop();
            RefreshPrepModalProgress();

            if (currentModalTaps >= PlaceholderPrepTapsRequired)
            {
                CompleteActiveModalPrep();
            }
        }

        private void HandleModalQuickComplete()
        {
            if (activeModalStationIndex < 0 || progression == null) return;
            currentModalTaps = PlaceholderPrepTapsRequired;
            CompleteActiveModalPrep();
        }

        private void CompleteActiveModalPrep()
        {
            int completedIdx = activeModalStationIndex;
            progression.CompleteDishPrep(viewingShift, completedIdx);
            GameAudioManager.Instance?.PlaySatisfied();
            ClosePrepModal();
            RefreshDishPrepView();
        }

        public void ClosePrepModal()
        {
            activeModalStationIndex = -1;
            currentModalTaps = 0;
            if (prepMinigameModalRoot != null) prepMinigameModalRoot.SetActive(false);
        }

        private void HandleStartServing()
        {
            if (isTransitioning || progression == null) return;

            if (!progression.AreAllShiftDishesPrepped(viewingShift))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                RefreshDishPrepView();
                return;
            }

            isTransitioning = true;
            GameAudioManager.Instance?.PlayComboStreak();
            if (!progression.BeginServingActiveShift())
            {
                isTransitioning = false;
            }
        }

        private void HandleBackToMainMenu()
        {
            if (isTransitioning) return;
            isTransitioning = true;
            progression?.EndServingSessionContext();
            SceneManager.LoadScene(LoadingBridge.DefaultMainMenuScene);
        }

        private void HandleOpenUpgradeShop()
        {
            if (isTransitioning || progression == null) return;
            isTransitioning = true;
            GameAudioManager.Instance?.PlayClick();
            progression.OpenUpgradeShopScene();
        }

        private void HandleOpenKarinderyaTwoPhaseMode()
        {
            if (isTransitioning || progression == null) return;
            progression.UnlockAllKarinderyaShiftsForDemo();
            GameAudioManager.Instance?.PlaySatisfied();
            if (timeOfDayFeedbackText != null)
            {
                timeOfDayFeedbackText.text = "All shifts (Almusal, Tanghalian, Hapunan) unlocked for Demo playtesting!";
            }
            RefreshTimeOfDayView();
        }

        private void HandleResetProgress()
        {
            if (isTransitioning || progression == null) return;
            progression.ResetAllProgression();
            GameAudioManager.Instance?.PlayTapPickup();
            if (timeOfDayFeedbackText != null)
            {
                timeOfDayFeedbackText.text = "Shift progression reset! Breakfast is unlocked and ready.";
            }
            ShowTimeOfDayPanel();
        }

        #endregion

        #region UI Refresh

        private void RefreshAllViews()
        {
            if (isShowingDishPrep) RefreshDishPrepView();
            else RefreshTimeOfDayView();
        }

        private void RefreshTimeOfDayView()
        {
            if (progression == null) return;

            int completedShifts = progression.GetCompletedShiftCount();
            int totalStars = progression.GetTotalStarsEarned();
            int sp = progression.SkillPoints;
            if (overallProgressText != null)
            {
                overallProgressText.text = completedShifts >= 3
                    ? $"All 3 Shifts Cleared! ({totalStars}/9★)  •  Skill Points: {sp} SP"
                    : $"Daily Progress: {completedShifts}/3 Shifts  •  Stars: {totalStars}/9★  •  Skill Points: {sp} SP";
            }

            if (upgradeShopButtonLabel != null)
            {
                upgradeShopButtonLabel.text = sp > 0 ? $"Upgrade Shop ({sp} SP!)" : "Upgrade Shop";
            }

            if (timeOfDayFeedbackText != null && string.IsNullOrEmpty(timeOfDayFeedbackText.text))
            {
                timeOfDayFeedbackText.text = completedShifts == 0
                    ? "Select Breakfast to prepare your 4 morning dishes before serving customers."
                    : (completedShifts == 1
                        ? "Lunch Shift is now UNLOCKED! Prep all 4 Lunch dishes to start serving."
                        : "Dinner Shift is now UNLOCKED! Complete all 4 Dinner dishes to serve the evening rush.");
            }

            if (shiftCards == null) return;

            for (int i = 0; i < shiftCards.Length; i++)
            {
                ShiftCardUI card = shiftCards[i];
                if (card == null) continue;

                TimeOfDayShiftDefinition def = progression.GetShiftDefinition(card.shift);
                bool unlocked = progression.IsShiftUnlocked(card.shift);
                bool completed = progression.IsShiftServingCompleted(card.shift);
                int prepped = progression.GetPreppedCount(card.shift);
                int total = progression.GetTotalDishCount(card.shift);

                KarinderyaMode.KarinderyaShift kShift = GameProgressionManager.ToKarinderyaShift(card.shift);
                if (card.titleText != null)
                {
                    card.titleText.text = KarinderyaMode.KarinderyaRecipeCatalog.GetShiftTitle(kShift);
                }
                if (card.subtitleText != null)
                {
                    card.subtitleText.text = "Phase 1: 3m Kitchen  ->  Phase 2: 24-Dish Serving";
                }
                if (card.bestStarImages != null)
                {
                    int bestStars = progression.GetShiftBestStars(card.shift);
                    for (int s = 0; s < card.bestStarImages.Length; s++)
                    {
                        if (card.bestStarImages[s] == null) continue;
                        bool lit = s < bestStars;
                        if (lit && starFilledSprite != null) card.bestStarImages[s].sprite = starFilledSprite;
                        else if (!lit && starEmptySprite != null) card.bestStarImages[s].sprite = starEmptySprite;
                        card.bestStarImages[s].color = lit ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.50f);
                    }
                }
                if (card.menuPreviewText != null)
                {
                    card.menuPreviewText.text = KarinderyaMode.KarinderyaRecipeCatalog.GetShiftMenuSummary(kShift);
                }
                if (card.accentStrip != null && def != null)
                {
                    card.accentStrip.color = unlocked ? def.themeAccentColor : new Color(0.45f, 0.45f, 0.48f, 0.8f);
                }
                if (card.cardBackground != null)
                {
                    card.cardBackground.color = !unlocked
                        ? lockedCardColor
                        : (completed ? completedCardColor : unlockedCardColor);
                }
                if (card.selectButton != null)
                {
                    card.selectButton.interactable = unlocked;
                }
                if (card.lockOverlay != null)
                {
                    card.lockOverlay.SetActive(!unlocked);
                }
                if (card.lockReasonText != null)
                {
                    card.lockReasonText.text = progression.GetShiftLockReason(card.shift);
                }
                if (card.completedBadge != null)
                {
                    card.completedBadge.SetActive(completed);
                }
                if (card.statusBadgeText != null)
                {
                    if (!unlocked)
                    {
                        card.statusBadgeText.text = "<color=#94A3B8>LOCKED</color>";
                    }
                    else if (completed)
                    {
                        card.statusBadgeText.text = "<color=#4ADE80>CLEARED ✓  •  Ready to Replay</color>";
                    }
                    else
                    {
                        card.statusBadgeText.text = "<color=#FDE047>UNLOCKED  •  Ready to Cook & Serve</color>";
                    }
                }
                if (card.buttonLabelText != null)
                {
                    if (!unlocked) card.buttonLabelText.text = "LOCKED";
                    else if (completed) card.buttonLabelText.text = "REPLAY SHIFT";
                    else card.buttonLabelText.text = "START SHIFT";
                }
            }
        }

        private void RefreshDishPrepView()
        {
            if (progression == null) return;

            TimeOfDayShiftDefinition def = progression.GetShiftDefinition(viewingShift);
            if (def == null) return;

            int preppedCount = progression.GetPreppedCount(viewingShift);
            int totalDishes = progression.GetTotalDishCount(viewingShift);
            bool allPrepped = progression.AreAllShiftDishesPrepped(viewingShift);

            if (prepShiftTitleText != null)
            {
                prepShiftTitleText.text = $"{def.shiftDisplayName} Shift — Sequential Dish Preparation";
            }
            if (prepShiftSubtitleText != null)
            {
                prepShiftSubtitleText.text = allPrepped
                    ? $"All {totalDishes} {def.shiftDisplayName} items are prepared! Click START SERVING to open the counter."
                    : $"Prepare each dish in order (1 -> {totalDishes}) to unlock START SERVING.";
            }
            if (prepProgressLabelText != null)
            {
                prepProgressLabelText.text = $"Prepared: {preppedCount} / {totalDishes}";
            }
            if (prepProgressBarFill != null)
            {
                prepProgressBarFill.fillAmount = totalDishes > 0 ? Mathf.Clamp01((float)preppedCount / totalDishes) : 0f;
            }

            if (prepStationCards != null)
            {
                for (int i = 0; i < prepStationCards.Length; i++)
                {
                    PrepStationCardUI card = prepStationCards[i];
                    if (card == null) continue;

                    bool hasDish = def.dishes != null && i < def.dishes.Count;
                    if (card.stationButton != null)
                    {
                        card.stationButton.gameObject.SetActive(hasDish);
                    }
                    if (!hasDish) continue;

                    ShiftDishDefinition dish = def.dishes[i];
                    bool isDone = progression.IsDishPrepped(viewingShift, i);
                    bool isUnlocked = progression.IsDishPrepUnlocked(viewingShift, i);

                    if (card.stepNumberText != null) card.stepNumberText.text = $"STEP {i + 1}";
                    if (card.dishActionTitleText != null) card.dishActionTitleText.text = dish.prepActionLabel;
                    if (card.categoryBadgeText != null)
                    {
                        card.categoryBadgeText.text = dish.category == ShiftItemCategory.Drink ? "DRINK SECTION" : "MAIN DISH";
                    }
                    if (card.placeholderDishIcon != null && dish.placeholderIcon != null)
                    {
                        card.placeholderDishIcon.sprite = dish.placeholderIcon;
                    }

                    if (card.stationButton != null) card.stationButton.interactable = isUnlocked;
                    if (card.lockOverlay != null) card.lockOverlay.SetActive(!isUnlocked);
                    if (card.lockHintText != null)
                    {
                        card.lockHintText.text = "Finish the previous dish to unlock";
                    }
                    if (card.completedBadge != null) card.completedBadge.SetActive(isDone);

                    if (card.cardBackground != null)
                    {
                        card.cardBackground.color = !isUnlocked
                            ? lockedCardColor
                            : (isDone ? completedCardColor : unlockedCardColor);
                    }

                    if (card.statusText != null)
                    {
                        if (!isUnlocked)
                        {
                            card.statusText.text = "<color=#94A3B8>LOCKED — Finish previous dish first</color>";
                        }
                        else if (isDone)
                        {
                            card.statusText.text = "<color=#4ADE80>PREPARED  (Tap to Re-Prep)</color>";
                        }
                        else
                        {
                            card.statusText.text = "<color=#FDE047>READY — Tap to Start Prep</color>";
                        }
                    }
                }
            }

            // Gate START SERVING strictly on all 4 dishes prepped
            if (startServingButton != null) startServingButton.interactable = allPrepped;
            if (startServingLockIcon != null) startServingLockIcon.SetActive(!allPrepped);
            if (startServingButtonImage != null)
            {
                startServingButtonImage.color = allPrepped ? activeServingBtnColor : lockedServingBtnColor;
            }
            if (startServingButtonLabel != null)
            {
                startServingButtonLabel.text = allPrepped
                    ? $"START SERVING ({def.shiftDisplayName.ToUpperInvariant()})"
                    : $"START SERVING (LOCKED {preppedCount}/{totalDishes})";
            }
            if (startServingHintText != null)
            {
                startServingHintText.text = allPrepped
                    ? $"Ready! Customers will order only your 4 prepared {def.shiftDisplayName} items."
                    : $"Complete all {totalDishes} prep tasks above to unlock serving.";
            }
        }

        private void RefreshPrepModalProgress()
        {
            float ratio = Mathf.Clamp01((float)currentModalTaps / PlaceholderPrepTapsRequired);
            if (modalPrepProgressFill != null) modalPrepProgressFill.fillAmount = ratio;
            if (modalPrepProgressText != null)
            {
                modalPrepProgressText.text = $"Prep Steps: {currentModalTaps} / {PlaceholderPrepTapsRequired}";
            }
            if (modalTapPrepButtonLabel != null)
            {
                modalTapPrepButtonLabel.text = currentModalTaps >= PlaceholderPrepTapsRequired
                    ? "Finish Prep!"
                    : $"Tap to Prep ({currentModalTaps}/{PlaceholderPrepTapsRequired})";
            }
        }

        #endregion

        private static Vector2 GetReferenceResolution(ViewportOrientation orientation)
        {
            return orientation == ViewportOrientation.Portrait
                ? new Vector2(1080f, 1920f)
                : new Vector2(1920f, 1080f);
        }

        private static bool WasBackPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}
