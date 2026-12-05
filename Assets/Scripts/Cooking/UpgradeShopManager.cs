using System;
using CookingSystem.Audio;
using CookingSystem.Core.Responsive;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CookingSystem
{
    [Serializable]
    public class UpgradeCardRefs
    {
        public KarinderyaUpgradeId upgradeId;
        public TMP_Text statusBadgeText;
        public TMP_Text statsText;
        public Button upgradeButton;
        public TMP_Text upgradeButtonLabel;
    }

    [Serializable]
    public class LockedUpgradeCardRefs
    {
        public string upgradeTitle;
        public Button cardButton;
        public Button previewButton;
    }

    /// <summary>
    /// Drives UpgradeShopScene for Lutoan's Two-Phase Karinderya Mode:
    /// 6 active upgrades (3 Kitchen Phase + 3 Serving Phase), 1 Skill Point per unlock,
    /// funded by 1-3 Star ratings earned from completing the 24-Dish Serving Mode quota.
    /// </summary>
    public class UpgradeShopManager : MonoBehaviour
    {
        [Header("Header & Resources")]
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text skillPointsText;
        [SerializeField] private TMP_Text saveSummaryText;
        [SerializeField] private TMP_Text feedbackBannerText;

        [Header("6 Active Two-Phase Karinderya Upgrade Cards")]
        [SerializeField] private UpgradeCardRefs[] upgradeCards;

        [Header("Optional Legacy Preview Cards (Unused in Reworked Shop)")]
        [SerializeField] private LockedUpgradeCardRefs[] lockedCards;

        [Header("Soon in Full Version Popup")]
        [SerializeField] private GameObject soonPopupRoot;
        [SerializeField] private TMP_Text soonPopupTitleText;
        [SerializeField] private TMP_Text soonPopupMessageText;
        [SerializeField] private Button soonPopupCloseButton;
        [SerializeField] private Button soonPopupBackdropButton;

        [Header("Navigation Buttons")]
        [SerializeField] private Button resetUpgradesButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button nextShiftButton;
        [SerializeField] private TMP_Text nextShiftButtonLabel;

        [Header("Responsive Targets")]
        [SerializeField] private RectTransform mainPanelRect;
        [SerializeField] private RectTransform cardsRowRect;
        [SerializeField] private RectTransform headerBarRect;
        [SerializeField] private RectTransform footerBarRect;

        private SaveData activeSave;
        private GameProgressionManager progression;
        private ViewportOrientation? appliedOrientation;

        private void OnEnable()
        {
            ResponsiveViewportManager mgr = ResponsiveViewportManager.GetOrCreate();
            mgr.RegisterAdaptiveSceneHandler(GetReferenceResolutionForOrientation, ApplyViewportProfile);
        }

        private void OnDisable()
        {
            if (ResponsiveViewportManager.Instance != null)
            {
                ResponsiveViewportManager.Instance.UnregisterAdaptiveSceneHandler(ApplyViewportProfile);
            }
        }

        private void Awake()
        {
            ProgressionConfig.EndEndlessRun();

            if (soonPopupRoot != null) soonPopupRoot.SetActive(false);
            if (soonPopupCloseButton != null) soonPopupCloseButton.onClick.AddListener(HideSoonPopup);
            if (soonPopupBackdropButton != null) soonPopupBackdropButton.onClick.AddListener(HideSoonPopup);

            if (resetUpgradesButton != null) resetUpgradesButton.onClick.AddListener(HandleResetUpgrades);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenu);
            if (nextShiftButton != null) nextShiftButton.onClick.AddListener(HandleNextShift);

            if (upgradeCards != null)
            {
                for (int i = 0; i < upgradeCards.Length; i++)
                {
                    UpgradeCardRefs card = upgradeCards[i];
                    if (card != null && card.upgradeButton != null)
                    {
                        KarinderyaUpgradeId capturedId = card.upgradeId;
                        card.upgradeButton.onClick.AddListener(() => HandleUnlockUpgrade(capturedId));
                    }
                }
            }

            if (lockedCards != null)
            {
                for (int i = 0; i < lockedCards.Length; i++)
                {
                    LockedUpgradeCardRefs locked = lockedCards[i];
                    if (locked == null) continue;
                    string capturedTitle = locked.upgradeTitle;
                    if (locked.cardButton != null) locked.cardButton.onClick.AddListener(() => ShowSoonPopup(capturedTitle));
                    if (locked.previewButton != null) locked.previewButton.onClick.AddListener(() => ShowSoonPopup(capturedTitle));
                }
            }
        }

        private void Start()
        {
            Time.timeScale = 1f;
            if (SaveSystem.Current != null)
            {
                activeSave = SaveSystem.Current;
            }
            else if (SaveSystem.TryLoad(out SaveData loaded))
            {
                activeSave = loaded;
            }
            else
            {
                activeSave = SaveSystem.StartNewGame();
            }

            progression = GameProgressionManager.EnsureCreated();
            progression?.LoadPersistedProgress();

            int sp = progression != null ? progression.SkillPoints : (activeSave != null ? activeSave.skillPoints : 0);
            if (feedbackBannerText != null)
            {
                feedbackBannerText.text = sp > 0
                    ? $"You have {sp} Skill Point(s)! Pick any Kitchen or Serving upgrade (1 SP each)!"
                    : "Earn 1–3 Stars per shift (24-Dish Quota) to unlock Kitchen & Serving upgrades!";
            }

            RefreshUI();
        }

        private void ShowSoonPopup(string upgradeTitle)
        {
            if (soonPopupTitleText != null)
            {
                soonPopupTitleText.text = "Soon in Full Version";
            }

            if (soonPopupMessageText != null)
            {
                string itemName = string.IsNullOrEmpty(upgradeTitle) ? "This upgrade" : upgradeTitle;
                soonPopupMessageText.text = $"{itemName} is locked in the Showcase Demo.\nComing Soon in Full Version!";
            }

            if (soonPopupRoot != null)
            {
                soonPopupRoot.SetActive(true);
            }

            if (feedbackBannerText != null)
            {
                feedbackBannerText.text = $"{upgradeTitle}: Soon in Full Version!";
            }
        }

        private void HideSoonPopup()
        {
            if (soonPopupRoot != null)
            {
                soonPopupRoot.SetActive(false);
            }
        }

        private void HandleUnlockUpgrade(KarinderyaUpgradeId id)
        {
            if (progression == null) progression = GameProgressionManager.EnsureCreated();
            if (progression == null) return;

            if (!progression.TryPurchaseKarinderyaUpgrade(id))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (feedbackBannerText != null)
                {
                    feedbackBannerText.text = progression.IsKarinderyaUpgradeUnlocked(id)
                        ? $"{GameProgressionManager.GetKarinderyaUpgradeDisplayName(id)} is already unlocked!"
                        : "Not enough Skill Points! Earn Stars by completing a shift's 24-Dish Quota, or Reset Build.";
                }
                return;
            }

            GameAudioManager.Instance?.PlaySatisfied();
            if (feedbackBannerText != null)
            {
                feedbackBannerText.text = $"Unlocked {GameProgressionManager.GetKarinderyaUpgradeDisplayName(id)} — Active across all shifts!";
            }
            RefreshUI();
        }

        private void HandleResetUpgrades()
        {
            if (progression == null) progression = GameProgressionManager.EnsureCreated();
            if (progression == null) return;

            int refunded = progression.RefundAllKarinderyaUpgrades();
            if (refunded > 0)
            {
                GameAudioManager.Instance?.PlayClick();
                if (feedbackBannerText != null)
                {
                    feedbackBannerText.text = $"Refunded {refunded} Skill Point(s)! Pick any Kitchen or Serving upgrade.";
                }
            }
            RefreshUI();
        }

        private void HandleNextShift()
        {
            GameAudioManager.Instance?.PlayClick();
            progression?.PersistProgress();
            LoadingBridge.CustomStatusMessage = "Returning to Select Shift...";
            LoadingBridge.LoadScene(GameProgressionManager.ShiftSelectSceneName, loadFromSave: true);
        }

        private void HandleMainMenu()
        {
            GameAudioManager.Instance?.PlayClick();
            progression?.PersistProgress();
            SceneManager.LoadScene(LoadingBridge.DefaultMainMenuScene);
        }

        private void RefreshUI()
        {
            if (progression == null) progression = GameProgressionManager.EnsureCreated();
            activeSave = SaveSystem.Current ?? activeSave;
            int sp = progression != null ? progression.SkillPoints : 0;
            int totalStars = progression != null ? progression.GetTotalStarsEarned() : 0;
            int unlockedCount = progression != null ? progression.GetUnlockedKarinderyaUpgradeCount() : 0;
            int completedShifts = progression != null ? progression.GetCompletedShiftCount() : 0;

            if (subtitleText != null)
            {
                subtitleText.text = $"Top Row: Kitchen Phase Upgrades  •  Bottom Row: Serving Phase Upgrades  ({unlockedCount}/6 Active)";
            }

            if (skillPointsText != null)
            {
                skillPointsText.text = $"Skill Points: {sp} SP";
            }

            if (saveSummaryText != null)
            {
                int dishes = activeSave != null ? activeSave.dishesServed : 0;
                saveSummaryText.text = $"Stars: {totalStars}/9  |  Shifts Cleared: {completedShifts}/3  |  Dishes Served: {dishes}";
            }

            if (resetUpgradesButton != null)
            {
                resetUpgradesButton.interactable = unlockedCount > 0;
            }

            if (nextShiftButtonLabel != null)
            {
                nextShiftButtonLabel.text = completedShifts switch
                {
                    0 => "Select Shift (Almusal)",
                    1 => "Select Shift (Tanghalian Unlocked!)",
                    2 => "Select Shift (Hapunan Unlocked!)",
                    _ => "Select Shift (All Shifts Unlocked)"
                };
            }

            if (upgradeCards == null) return;
            for (int i = 0; i < upgradeCards.Length; i++)
            {
                UpgradeCardRefs card = upgradeCards[i];
                if (card == null) continue;

                bool isUnlocked = progression != null && progression.IsKarinderyaUpgradeUnlocked(card.upgradeId);

                if (card.statusBadgeText != null)
                {
                    card.statusBadgeText.text = isUnlocked
                        ? "<color=#4ADE80>UNLOCKED — ACTIVE</color>"
                        : (sp > 0
                            ? "<color=#FDE047>AVAILABLE (1 SP)</color>"
                            : "<color=#CBD5E1>NEEDS 1 SKILL POINT</color>");
                }

                if (card.statsText != null)
                {
                    card.statsText.text = GameProgressionManager.GetKarinderyaUpgradeSummary(card.upgradeId, isUnlocked);
                }

                if (card.upgradeButton != null)
                {
                    card.upgradeButton.interactable = !isUnlocked && sp > 0;
                }

                if (card.upgradeButtonLabel != null)
                {
                    card.upgradeButtonLabel.text = isUnlocked
                        ? "Active ✓"
                        : (sp > 0 ? "Unlock (1 SP)" : "Need 1 SP");
                }
            }
        }

        private static Vector2 GetReferenceResolutionForOrientation(ViewportOrientation orientation)
        {
            return orientation == ViewportOrientation.Portrait
                ? new Vector2(1080f, 1920f)
                : new Vector2(1920f, 1080f);
        }

        private void ApplyViewportProfile(ViewportProfile profile)
        {
            if (appliedOrientation == profile.orientation) return;
            appliedOrientation = profile.orientation;

            bool portrait = profile.orientation == ViewportOrientation.Portrait;

            if (mainPanelRect != null)
            {
                mainPanelRect.sizeDelta = portrait ? new Vector2(1020f, 1820f) : new Vector2(1820f, 1010f);
            }
            if (headerBarRect != null)
            {
                headerBarRect.anchoredPosition = portrait ? new Vector2(0f, 770f) : new Vector2(0f, 396f);
                headerBarRect.sizeDelta = portrait ? new Vector2(950f, 210f) : new Vector2(1710f, 158f);
            }
            if (cardsRowRect != null)
            {
                cardsRowRect.anchoredPosition = portrait ? new Vector2(0f, -20f) : new Vector2(0f, -18f);
                cardsRowRect.sizeDelta = portrait ? new Vector2(950f, 1280f) : new Vector2(1710f, 654f);

                GridLayoutGroup glg = cardsRowRect.GetComponent<GridLayoutGroup>();
                if (glg != null)
                {
                    glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    glg.constraintCount = portrait ? 2 : 3;
                    glg.cellSize = portrait ? new Vector2(464f, 412f) : new Vector2(554f, 316f);
                    glg.spacing = portrait ? new Vector2(20f, 20f) : new Vector2(24f, 22f);
                }
            }
            if (footerBarRect != null)
            {
                footerBarRect.anchoredPosition = portrait ? new Vector2(0f, -792f) : new Vector2(0f, -422f);
                footerBarRect.sizeDelta = portrait ? new Vector2(950f, 130f) : new Vector2(1710f, 84f);
            }
        }
    }
}
