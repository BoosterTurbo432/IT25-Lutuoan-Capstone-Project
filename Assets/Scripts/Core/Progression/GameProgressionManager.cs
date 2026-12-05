using System;
using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem
{
    public enum KarinderyaUpgradeId
    {
        // Kitchen Phase Upgrades
        FastRiceCooker = 0,
        FastDishwashing = 1,
        WidePrepSweetSpot = 2,
        // Serving Phase Upgrades
        PatienceBuffer = 3,
        FastDrinkPour = 4,
        ExtraTrayCapacity = 5
    }

    /// <summary>
    /// Persistent DontDestroyOnLoad singleton managing Lutoan's Time-of-Day progression:
    /// - Shift unlocks (Breakfast unlocked by default -> Lunch -> Dinner)
    /// - Sequential 4-station Cooking-Mama-style dish preparation per shift
    /// - Gating START SERVING until all 4 prep stations of the active shift are complete
    /// - Injecting the active TimeOfDay into gamescene.unity and persisting progress via SaveSystem + PlayerPrefs
    /// </summary>
    [DisallowMultipleComponent]
    public class GameProgressionManager : MonoBehaviour
    {
        public const string ShiftSelectSceneName = "ShiftSelectScene";
        public const string KarinderyaTwoPhaseSceneName = "KarinderyaTwoPhaseScene";
        public const string UpgradeShopSceneName = "UpgradeShopScene";
        private const string PlayerPrefsBackupKey = "Lutoan.TimeOfDayProgression.v2";
        private const string KarinderyaAlmusalClearedKey = "Lutoan.Karinderya2Phase.AlmusalCleared";
        private const string KarinderyaTanghalianClearedKey = "Lutoan.Karinderya2Phase.TanghalianCleared";
        private const string KarinderyaHapunanClearedKey = "Lutoan.Karinderya2Phase.HapunanCleared";
        private const string KarinderyaDemoAllUnlockedKey = "Lutoan.Karinderya2Phase.DemoAllUnlocked";

        [Serializable]
        private class PlayerPrefsProgressionPayload
        {
            public bool breakfastCompleted;
            public bool lunchCompleted;
            public bool dinnerCompleted;
            public bool completedGuidedTutorial;
            public int almusalBestStars;
            public int tanghalianBestStars;
            public int hapunanBestStars;
            public int skillPoints;
            public bool upgFastRiceCooker;
            public bool upgFastDishwashing;
            public bool upgWidePrepSweetSpot;
            public bool upgPatienceBuffer;
            public bool upgFastDrinkPour;
            public bool upgExtraTrayCapacity;
            public List<string> completedPrepDishIds = new List<string>();
        }

        private static GameProgressionManager instance;
        private static bool isQuitting;

        [SerializeField] private ShiftProgressionCatalog catalog;

        private TimeOfDay activeShift = TimeOfDay.Breakfast;
        private bool isTimeOfDayShiftSessionActive;
        private bool hasPendingTwoPhaseLaunch;
        private KarinderyaMode.KarinderyaShift pendingTwoPhaseShift = KarinderyaMode.KarinderyaShift.Almusal;
        private bool breakfastServingCompleted;
        private bool lunchServingCompleted;
        private bool dinnerServingCompleted;
        private bool completedGuidedTutorial;
        private int almusalBestStars;
        private int tanghalianBestStars;
        private int hapunanBestStars;
        private int skillPoints;
        private bool upgFastRiceCooker;
        private bool upgFastDishwashing;
        private bool upgWidePrepSweetSpot;
        private bool upgPatienceBuffer;
        private bool upgFastDrinkPour;
        private bool upgExtraTrayCapacity;
        private readonly HashSet<string> completedPrepDishIds = new HashSet<string>(StringComparer.Ordinal);

        public bool ShouldRunNewGameTutorial => !completedGuidedTutorial;
        public int SkillPoints => skillPoints;

        public static GameProgressionManager Instance
        {
            get
            {
                if (isQuitting) return null;
                if (instance == null)
                {
                    EnsureCreated();
                }
                return instance;
            }
        }

        public static bool HasInstance => instance != null && !isQuitting;

        public ShiftProgressionCatalog Catalog
        {
            get
            {
                EnsureCatalogLoaded();
                return catalog;
            }
        }

        public TimeOfDay ActiveShift => activeShift;
        public bool IsTimeOfDayShiftSessionActive => isTimeOfDayShiftSessionActive;

        public event Action OnProgressionChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            isQuitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapOnLaunch()
        {
            EnsureCreated();
        }

        public static GameProgressionManager EnsureCreated()
        {
            if (isQuitting) return null;
            if (instance != null) return instance;

            GameProgressionManager existing = FindAnyObjectByType<GameProgressionManager>();
            if (existing != null)
            {
                instance = existing;
                instance.InitializeIfNeeded();
                return instance;
            }

            GameObject go = new GameObject("GameProgressionManager");
            instance = go.AddComponent<GameProgressionManager>();
            return instance;
        }

        private bool initialized;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeIfNeeded();
        }

        private void OnApplicationQuit()
        {
            isQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void InitializeIfNeeded()
        {
            if (initialized) return;
            initialized = true;
            EnsureCatalogLoaded();
            LoadPersistedProgress();
        }

        private void EnsureCatalogLoaded()
        {
            if (catalog != null && catalog.Shifts != null && catalog.Shifts.Count > 0) return;

            catalog = Resources.Load<ShiftProgressionCatalog>(ShiftProgressionCatalog.ResourcePath);
            if (catalog == null || catalog.Shifts == null || catalog.Shifts.Count == 0)
            {
                catalog = ShiftProgressionCatalog.CreateDefaultRuntimeCatalog();
            }
        }

        #region Queries

        public TimeOfDayShiftDefinition GetShiftDefinition(TimeOfDay shift)
        {
            return Catalog.GetShift(shift);
        }

        public TimeOfDayShiftDefinition GetActiveShiftDefinition()
        {
            return GetShiftDefinition(activeShift);
        }

        public bool IsShiftUnlocked(TimeOfDay shift)
        {
            if (PlayerPrefs.GetInt(KarinderyaDemoAllUnlockedKey, 0) == 1) return true;
            return shift switch
            {
                TimeOfDay.Breakfast => true,
                TimeOfDay.Lunch => breakfastServingCompleted,
                TimeOfDay.Dinner => lunchServingCompleted,
                _ => false
            };
        }

        public bool IsShiftServingCompleted(TimeOfDay shift)
        {
            return shift switch
            {
                TimeOfDay.Breakfast => breakfastServingCompleted,
                TimeOfDay.Lunch => lunchServingCompleted,
                TimeOfDay.Dinner => dinnerServingCompleted,
                _ => false
            };
        }

        public int GetCompletedShiftCount()
        {
            int count = 0;
            if (breakfastServingCompleted) count++;
            if (lunchServingCompleted) count++;
            if (dinnerServingCompleted) count++;
            return count;
        }

        public string GetShiftLockReason(TimeOfDay shift)
        {
            return shift switch
            {
                TimeOfDay.Lunch when !breakfastServingCompleted => "Complete Breakfast serving shift to unlock",
                TimeOfDay.Dinner when !lunchServingCompleted => "Complete Lunch serving shift to unlock",
                _ => string.Empty
            };
        }

        public bool IsDishPrepped(TimeOfDay shift, int stationIndex)
        {
            TimeOfDayShiftDefinition def = GetShiftDefinition(shift);
            if (def == null || def.dishes == null || stationIndex < 0 || stationIndex >= def.dishes.Count)
            {
                return false;
            }
            return completedPrepDishIds.Contains(def.dishes[stationIndex].dishId);
        }

        public bool IsDishPrepUnlocked(TimeOfDay shift, int stationIndex)
        {
            if (!IsShiftUnlocked(shift)) return false;

            TimeOfDayShiftDefinition def = GetShiftDefinition(shift);
            if (def == null || def.dishes == null || stationIndex < 0 || stationIndex >= def.dishes.Count)
            {
                return false;
            }

            if (stationIndex == 0) return true;
            return IsDishPrepped(shift, stationIndex - 1);
        }

        public int GetPreppedCount(TimeOfDay shift)
        {
            TimeOfDayShiftDefinition def = GetShiftDefinition(shift);
            if (def == null || def.dishes == null) return 0;

            int done = 0;
            for (int i = 0; i < def.dishes.Count; i++)
            {
                if (completedPrepDishIds.Contains(def.dishes[i].dishId))
                {
                    done++;
                }
            }
            return done;
        }

        public int GetTotalDishCount(TimeOfDay shift)
        {
            TimeOfDayShiftDefinition def = GetShiftDefinition(shift);
            return def != null && def.dishes != null ? def.dishes.Count : 0;
        }

        public bool AreAllShiftDishesPrepped(TimeOfDay shift)
        {
            int total = GetTotalDishCount(shift);
            return total > 0 && GetPreppedCount(shift) >= total;
        }

        #endregion

        #region Progression Mutations & Navigation

        public bool SelectShift(TimeOfDay shift)
        {
            if (!IsShiftUnlocked(shift)) return false;
            activeShift = shift;
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool CompleteDishPrep(TimeOfDay shift, int stationIndex)
        {
            if (!IsDishPrepUnlocked(shift, stationIndex))
            {
                return false;
            }

            TimeOfDayShiftDefinition def = GetShiftDefinition(shift);
            string dishId = def.dishes[stationIndex].dishId;
            if (string.IsNullOrEmpty(dishId)) return false;

            bool added = completedPrepDishIds.Add(dishId);
            PersistProgress();
            OnProgressionChanged?.Invoke();
            return added || completedPrepDishIds.Contains(dishId);
        }

        public bool BeginServingActiveShift()
        {
            return LaunchShiftInTwoPhaseMode(activeShift);
        }

        public bool LaunchShiftInTwoPhaseMode(TimeOfDay shift)
        {
            if (!IsShiftUnlocked(shift))
            {
                return false;
            }

            activeShift = shift;
            pendingTwoPhaseShift = ToKarinderyaShift(shift);
            hasPendingTwoPhaseLaunch = true;
            isTimeOfDayShiftSessionActive = true;

            GameLaunchOptions.SelectedMode = GameMode.CampaignDay;
            GameLaunchOptions.UseTimeOfDayShift = true;
            GameLaunchOptions.SelectedTimeOfDay = shift;
            GameLaunchOptions.LoadFromSave = true;

            string label = KarinderyaMode.KarinderyaRecipeCatalog.GetShiftTitle(pendingTwoPhaseShift);
            LoadingBridge.CustomStatusMessage = $"Entering {label} — Phase 1: Kitchen Mode...";
            LoadingBridge.LoadScene(KarinderyaTwoPhaseSceneName, loadFromSave: true);
            return true;
        }

        public bool TryConsumePendingTwoPhaseShift(out KarinderyaMode.KarinderyaShift shift)
        {
            shift = pendingTwoPhaseShift;
            if (!hasPendingTwoPhaseLaunch) return false;
            hasPendingTwoPhaseLaunch = false;
            return true;
        }

        public static KarinderyaMode.KarinderyaShift ToKarinderyaShift(TimeOfDay tod)
        {
            return tod switch
            {
                TimeOfDay.Lunch => KarinderyaMode.KarinderyaShift.Tanghalian,
                TimeOfDay.Dinner => KarinderyaMode.KarinderyaShift.Hapunan,
                _ => KarinderyaMode.KarinderyaShift.Almusal
            };
        }

        public static TimeOfDay FromKarinderyaShift(KarinderyaMode.KarinderyaShift shift)
        {
            return shift switch
            {
                KarinderyaMode.KarinderyaShift.Tanghalian => TimeOfDay.Lunch,
                KarinderyaMode.KarinderyaShift.Hapunan => TimeOfDay.Dinner,
                _ => TimeOfDay.Breakfast
            };
        }

        public void EndServingSessionContext()
        {
            isTimeOfDayShiftSessionActive = false;
            GameLaunchOptions.UseTimeOfDayShift = false;
            RecipeDatabase.ActiveTimeOfDayShift = null;
        }

        /// <summary>
        /// Called by LevelGameManager when the active TimeOfDay serving shift quota is cleared.
        /// Marks the shift completed, unlocks the next TimeOfDay shift, and persists progress locally.
        /// </summary>
        public bool MarkActiveShiftServingCompleted(out TimeOfDay? newlyUnlockedShift)
        {
            newlyUnlockedShift = null;

            switch (activeShift)
            {
                case TimeOfDay.Breakfast:
                    if (!breakfastServingCompleted) newlyUnlockedShift = TimeOfDay.Lunch;
                    breakfastServingCompleted = true;
                    break;
                case TimeOfDay.Lunch:
                    if (!lunchServingCompleted) newlyUnlockedShift = TimeOfDay.Dinner;
                    lunchServingCompleted = true;
                    break;
                case TimeOfDay.Dinner:
                    dinnerServingCompleted = true;
                    break;
            }

            PersistProgress();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public void ReturnToShiftSelectScene()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            EndServingSessionContext();
            LoadingBridge.CustomStatusMessage = "Returning to Time of Day Selection...";
            LoadingBridge.LoadScene(ShiftSelectSceneName, loadFromSave: true);
        }

        #region Unified Two-Phase Karinderya Mode Progression

        public void LaunchKarinderyaTwoPhaseMode()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            hasPendingTwoPhaseLaunch = false;
            EndServingSessionContext();
            LoadingBridge.CustomStatusMessage = "Select Shift to start Preppin & Cooking...";
            LoadingBridge.LoadScene(KarinderyaTwoPhaseSceneName, loadFromSave: true);
        }

        public bool IsKarinderyaShiftUnlocked(KarinderyaMode.KarinderyaShift shift)
        {
            return IsShiftUnlocked(FromKarinderyaShift(shift));
        }

        public bool IsKarinderyaShiftCompleted(KarinderyaMode.KarinderyaShift shift)
        {
            return IsShiftServingCompleted(FromKarinderyaShift(shift));
        }

        public void MarkKarinderyaShiftCompleted(KarinderyaMode.KarinderyaShift shift, out KarinderyaMode.KarinderyaShift? newlyUnlocked)
        {
            newlyUnlocked = null;
            activeShift = FromKarinderyaShift(shift);
            switch (shift)
            {
                case KarinderyaMode.KarinderyaShift.Almusal:
                    if (!breakfastServingCompleted) newlyUnlocked = KarinderyaMode.KarinderyaShift.Tanghalian;
                    breakfastServingCompleted = true;
                    PlayerPrefs.SetInt(KarinderyaAlmusalClearedKey, 1);
                    break;
                case KarinderyaMode.KarinderyaShift.Tanghalian:
                    if (!lunchServingCompleted) newlyUnlocked = KarinderyaMode.KarinderyaShift.Hapunan;
                    lunchServingCompleted = true;
                    PlayerPrefs.SetInt(KarinderyaTanghalianClearedKey, 1);
                    break;
                case KarinderyaMode.KarinderyaShift.Hapunan:
                    dinnerServingCompleted = true;
                    PlayerPrefs.SetInt(KarinderyaHapunanClearedKey, 1);
                    break;
            }
            PlayerPrefs.Save();
            PersistProgress();
            OnProgressionChanged?.Invoke();
        }

        public void UnlockAllKarinderyaShiftsForDemo()
        {
            PlayerPrefs.SetInt(KarinderyaDemoAllUnlockedKey, 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
        }

        public void MarkNewGameTutorialCompleted()
        {
            if (completedGuidedTutorial) return;
            completedGuidedTutorial = true;
            PersistProgress();
            OnProgressionChanged?.Invoke();
        }

        public int GetShiftBestStars(KarinderyaMode.KarinderyaShift shift)
        {
            return shift switch
            {
                KarinderyaMode.KarinderyaShift.Tanghalian => tanghalianBestStars,
                KarinderyaMode.KarinderyaShift.Hapunan => hapunanBestStars,
                _ => almusalBestStars
            };
        }

        public int GetShiftBestStars(TimeOfDay tod)
        {
            return GetShiftBestStars(ToKarinderyaShift(tod));
        }

        public int GetTotalStarsEarned()
        {
            return almusalBestStars + tanghalianBestStars + hapunanBestStars;
        }

        /// <summary>
        /// Records a finished Two-Phase Karinderya shift result (24-dish quota + 1-3 Stars)
        /// and awards 1 Skill Point per newly earned Star without infinite replay farming.
        /// </summary>
        public void RecordKarinderyaShiftResult(
            KarinderyaMode.KarinderyaShift shift,
            bool quotaMet,
            int earnedStars,
            out KarinderyaMode.KarinderyaShift? newlyUnlocked,
            out int awardedSkillPoints)
        {
            newlyUnlocked = null;
            awardedSkillPoints = 0;

            if (!quotaMet) return;

            int clampedStars = Mathf.Clamp(earnedStars, 1, 3);
            int prevBest = GetShiftBestStars(shift);
            if (clampedStars > prevBest)
            {
                awardedSkillPoints = clampedStars - prevBest;
                skillPoints += awardedSkillPoints;

                switch (shift)
                {
                    case KarinderyaMode.KarinderyaShift.Almusal:
                        almusalBestStars = clampedStars;
                        break;
                    case KarinderyaMode.KarinderyaShift.Tanghalian:
                        tanghalianBestStars = clampedStars;
                        break;
                    case KarinderyaMode.KarinderyaShift.Hapunan:
                        hapunanBestStars = clampedStars;
                        break;
                }
            }

            MarkKarinderyaShiftCompleted(shift, out newlyUnlocked);
        }

        public bool IsKarinderyaUpgradeUnlocked(KarinderyaUpgradeId id)
        {
            return id switch
            {
                KarinderyaUpgradeId.FastRiceCooker => upgFastRiceCooker,
                KarinderyaUpgradeId.FastDishwashing => upgFastDishwashing,
                KarinderyaUpgradeId.WidePrepSweetSpot => upgWidePrepSweetSpot,
                KarinderyaUpgradeId.PatienceBuffer => upgPatienceBuffer,
                KarinderyaUpgradeId.FastDrinkPour => upgFastDrinkPour,
                KarinderyaUpgradeId.ExtraTrayCapacity => upgExtraTrayCapacity,
                _ => false
            };
        }

        public int GetUnlockedKarinderyaUpgradeCount()
        {
            int c = 0;
            if (upgFastRiceCooker) c++;
            if (upgFastDishwashing) c++;
            if (upgWidePrepSweetSpot) c++;
            if (upgPatienceBuffer) c++;
            if (upgFastDrinkPour) c++;
            if (upgExtraTrayCapacity) c++;
            return c;
        }

        public bool TryPurchaseKarinderyaUpgrade(KarinderyaUpgradeId id)
        {
            if (skillPoints <= 0 || IsKarinderyaUpgradeUnlocked(id)) return false;

            skillPoints -= 1;
            switch (id)
            {
                case KarinderyaUpgradeId.FastRiceCooker: upgFastRiceCooker = true; break;
                case KarinderyaUpgradeId.FastDishwashing: upgFastDishwashing = true; break;
                case KarinderyaUpgradeId.WidePrepSweetSpot: upgWidePrepSweetSpot = true; break;
                case KarinderyaUpgradeId.PatienceBuffer: upgPatienceBuffer = true; break;
                case KarinderyaUpgradeId.FastDrinkPour: upgFastDrinkPour = true; break;
                case KarinderyaUpgradeId.ExtraTrayCapacity: upgExtraTrayCapacity = true; break;
            }

            PersistProgress();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public int RefundAllKarinderyaUpgrades()
        {
            int refunded = GetUnlockedKarinderyaUpgradeCount();
            if (refunded <= 0) return 0;

            upgFastRiceCooker = false;
            upgFastDishwashing = false;
            upgWidePrepSweetSpot = false;
            upgPatienceBuffer = false;
            upgFastDrinkPour = false;
            upgExtraTrayCapacity = false;
            skillPoints += refunded;

            PersistProgress();
            OnProgressionChanged?.Invoke();
            return refunded;
        }

        public void OpenUpgradeShopScene()
        {
            Time.timeScale = 1f;
            ProgressionConfig.EndEndlessRun();
            EndServingSessionContext();
            LoadingBridge.CustomStatusMessage = "Opening Karinderya Upgrade Shop...";
            LoadingBridge.LoadScene(UpgradeShopSceneName, loadFromSave: true);
        }

        // --- Live Two-Phase Gameplay Modifiers ---
        public float GetRiceCookerDurationMultiplier() => upgFastRiceCooker ? 0.533f : 1f; // 7.5s -> 4.0s
        public int GetRiceCookerRequiredWaterCups() => upgFastRiceCooker ? 1 : 2;
        public float GetDishwashingSpeedMultiplier() => upgFastDishwashing ? 1.85f : 1f;
        public float GetPrepSweetSpotHalfWidth() => upgWidePrepSweetSpot ? 0.32f : 0.20f; // 64% vs 40%
        public float GetPrepCursorSpeedMultiplier() => upgWidePrepSweetSpot ? 0.76f : 1f;
        public float GetCustomerPatienceMultiplier() => upgPatienceBuffer ? 1.35f : 1f;
        public float GetDrinkFreezeBonusSeconds() => upgPatienceBuffer ? 4.5f : 0f;
        public float GetDrinkRestoreBonusFraction() => upgPatienceBuffer ? 0.15f : 0f;
        public float GetDrinkPourDurationSeconds() => upgFastDrinkPour ? 0.35f : 1.15f;
        public int GetServingTrayDishCapacity() => upgExtraTrayCapacity ? 3 : 2;
        public int GetServingTrayDrinkCapacity() => upgExtraTrayCapacity ? 2 : 1;
        public bool HasSmartPartialTrayDelivery() => upgExtraTrayCapacity;

        public static string GetKarinderyaUpgradeDisplayName(KarinderyaUpgradeId id)
        {
            return id switch
            {
                KarinderyaUpgradeId.FastRiceCooker => "Turbo Rice Cooker",
                KarinderyaUpgradeId.FastDishwashing => "Power Lababo Scrub",
                KarinderyaUpgradeId.WidePrepSweetSpot => "Precision Prep Board",
                KarinderyaUpgradeId.PatienceBuffer => "Warm Suki Hospitality",
                KarinderyaUpgradeId.FastDrinkPour => "Quick-Pour Dispenser",
                KarinderyaUpgradeId.ExtraTrayCapacity => "Large Fiesta Tray",
                _ => "Karinderya Upgrade"
            };
        }

        public static string GetKarinderyaUpgradeSummary(KarinderyaUpgradeId id, bool unlocked)
        {
            string tag = unlocked ? "<color=#4ADE80>ACTIVE:</color> " : "<color=#FDE047>BONUS:</color> ";
            return id switch
            {
                KarinderyaUpgradeId.FastRiceCooker =>
                    $"{tag}4.0s Safe Auto-Cook  |  1 Cup Tubig\nFaster plain rice (Kanin) & Sinangag prep!",
                KarinderyaUpgradeId.FastDishwashing =>
                    $"{tag}+85% Scrub & Rinse Speed\nClean dirty Kawali, Kaldero & Rice Pot in 2 taps!",
                KarinderyaUpgradeId.WidePrepSweetSpot =>
                    $"{tag}64% Safe Sweet Spot  |  76% Cursor Speed\nEffortless Chop (Hiwa) & Mix (Halo) safety!",
                KarinderyaUpgradeId.PatienceBuffer =>
                    $"{tag}+35% Suki Patience  |  +4.5s Drink Freeze\nHappier customers & stronger Kape/Juice rescue!",
                KarinderyaUpgradeId.FastDrinkPour =>
                    $"{tag}0.35s Turbo Pour (was 1.15s)\nServe Kape, Kalamansi & Berry drinks near-instantly!",
                KarinderyaUpgradeId.ExtraTrayCapacity =>
                    $"{tag}3 Dishes + 2 Drinks  |  Smart Split Serve\nCarry multi-orders & serve matching items selectively!",
                _ => string.Empty
            };
        }

        #endregion

        public void ResetAllProgression()
        {
            activeShift = TimeOfDay.Breakfast;
            isTimeOfDayShiftSessionActive = false;
            hasPendingTwoPhaseLaunch = false;
            breakfastServingCompleted = false;
            lunchServingCompleted = false;
            dinnerServingCompleted = false;
            completedGuidedTutorial = false;
            almusalBestStars = 0;
            tanghalianBestStars = 0;
            hapunanBestStars = 0;
            skillPoints = 0;
            upgFastRiceCooker = false;
            upgFastDishwashing = false;
            upgWidePrepSweetSpot = false;
            upgPatienceBuffer = false;
            upgFastDrinkPour = false;
            upgExtraTrayCapacity = false;
            completedPrepDishIds.Clear();

            PlayerPrefs.DeleteKey(KarinderyaAlmusalClearedKey);
            PlayerPrefs.DeleteKey(KarinderyaTanghalianClearedKey);
            PlayerPrefs.DeleteKey(KarinderyaHapunanClearedKey);
            PlayerPrefs.DeleteKey(KarinderyaDemoAllUnlockedKey);
            PlayerPrefs.Save();

            GameLaunchOptions.UseTimeOfDayShift = false;
            GameLaunchOptions.SelectedTimeOfDay = TimeOfDay.Breakfast;
            RecipeDatabase.ActiveTimeOfDayShift = null;

            PersistProgress();
            OnProgressionChanged?.Invoke();
        }

        #endregion

        #region Persistence (SaveSystem JSON + PlayerPrefs Mirror)

        public void LoadPersistedProgress()
        {
            breakfastServingCompleted = false;
            lunchServingCompleted = false;
            dinnerServingCompleted = false;
            completedGuidedTutorial = false;
            almusalBestStars = 0;
            tanghalianBestStars = 0;
            hapunanBestStars = 0;
            skillPoints = 0;
            upgFastRiceCooker = false;
            upgFastDishwashing = false;
            upgWidePrepSweetSpot = false;
            upgPatienceBuffer = false;
            upgFastDrinkPour = false;
            upgExtraTrayCapacity = false;
            completedPrepDishIds.Clear();

            SaveData save = SaveSystem.Current;
            if (save == null && SaveSystem.TryPeek(out SaveData peeked))
            {
                save = peeked;
            }

            bool loadedFromSave = false;
            if (save != null)
            {
                breakfastServingCompleted = save.breakfastServingCompleted;
                lunchServingCompleted = save.lunchServingCompleted;
                dinnerServingCompleted = save.dinnerServingCompleted;
                completedGuidedTutorial = save.completedGuidedTutorial;
                almusalBestStars = Mathf.Clamp(save.almusalBestStars, 0, 3);
                tanghalianBestStars = Mathf.Clamp(save.tanghalianBestStars, 0, 3);
                hapunanBestStars = Mathf.Clamp(save.hapunanBestStars, 0, 3);
                skillPoints = Mathf.Max(0, save.skillPoints);
                upgFastRiceCooker = save.upgFastRiceCooker;
                upgFastDishwashing = save.upgFastDishwashing;
                upgWidePrepSweetSpot = save.upgWidePrepSweetSpot;
                upgPatienceBuffer = save.upgPatienceBuffer;
                upgFastDrinkPour = save.upgFastDrinkPour;
                upgExtraTrayCapacity = save.upgExtraTrayCapacity;

                if (save.completedPrepDishIds != null)
                {
                    for (int i = 0; i < save.completedPrepDishIds.Count; i++)
                    {
                        string id = save.completedPrepDishIds[i];
                        if (!string.IsNullOrEmpty(id)) completedPrepDishIds.Add(id);
                    }
                }
                loadedFromSave = true;
            }

            if (!loadedFromSave && PlayerPrefs.HasKey(PlayerPrefsBackupKey))
            {
                string raw = PlayerPrefs.GetString(PlayerPrefsBackupKey, string.Empty);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    try
                    {
                        var payload = JsonUtility.FromJson<PlayerPrefsProgressionPayload>(raw);
                        if (payload != null)
                        {
                            breakfastServingCompleted = payload.breakfastCompleted;
                            lunchServingCompleted = payload.lunchCompleted;
                            dinnerServingCompleted = payload.dinnerCompleted;
                            completedGuidedTutorial = payload.completedGuidedTutorial;
                            almusalBestStars = Mathf.Clamp(payload.almusalBestStars, 0, 3);
                            tanghalianBestStars = Mathf.Clamp(payload.tanghalianBestStars, 0, 3);
                            hapunanBestStars = Mathf.Clamp(payload.hapunanBestStars, 0, 3);
                            skillPoints = Mathf.Max(0, payload.skillPoints);
                            upgFastRiceCooker = payload.upgFastRiceCooker;
                            upgFastDishwashing = payload.upgFastDishwashing;
                            upgWidePrepSweetSpot = payload.upgWidePrepSweetSpot;
                            upgPatienceBuffer = payload.upgPatienceBuffer;
                            upgFastDrinkPour = payload.upgFastDrinkPour;
                            upgExtraTrayCapacity = payload.upgExtraTrayCapacity;
                            if (payload.completedPrepDishIds != null)
                            {
                                for (int i = 0; i < payload.completedPrepDishIds.Count; i++)
                                {
                                    string id = payload.completedPrepDishIds[i];
                                    if (!string.IsNullOrEmpty(id)) completedPrepDishIds.Add(id);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[GameProgressionManager] Failed to parse PlayerPrefs progression backup: {ex.Message}");
                    }
                }
            }

            // Ensure chain integrity (Lunch unlocked implies Breakfast done; Dinner unlocked implies Lunch done)
            if (dinnerServingCompleted) lunchServingCompleted = true;
            if (lunchServingCompleted) breakfastServingCompleted = true;

            OnProgressionChanged?.Invoke();
        }

        public void PersistProgress()
        {
            // 1. Sync into primary SaveSystem JSON (Desktop file + WebGL localStorage)
            SaveData save = SaveSystem.GetOrCreateCurrent();
            if (save != null)
            {
                save.breakfastServingCompleted = breakfastServingCompleted;
                save.lunchServingCompleted = lunchServingCompleted;
                save.dinnerServingCompleted = dinnerServingCompleted;
                save.completedGuidedTutorial = completedGuidedTutorial;
                save.almusalBestStars = almusalBestStars;
                save.tanghalianBestStars = tanghalianBestStars;
                save.hapunanBestStars = hapunanBestStars;
                save.skillPoints = skillPoints;
                save.upgFastRiceCooker = upgFastRiceCooker;
                save.upgFastDishwashing = upgFastDishwashing;
                save.upgWidePrepSweetSpot = upgWidePrepSweetSpot;
                save.upgPatienceBuffer = upgPatienceBuffer;
                save.upgFastDrinkPour = upgFastDrinkPour;
                save.upgExtraTrayCapacity = upgExtraTrayCapacity;
                save.completedPrepDishIds ??= new List<string>();
                save.completedPrepDishIds.Clear();
                foreach (string id in completedPrepDishIds)
                {
                    save.completedPrepDishIds.Add(id);
                }

                // Keep campaign day / Endless unlock synced cleanly
                int clearedCount = GetCompletedShiftCount();
                if (clearedCount > save.highestDayCleared) save.highestDayCleared = clearedCount;
                if (dinnerServingCompleted) save.endlessModeUnlocked = true;

                SaveSystem.Save();
            }

            // 2. Mirror into PlayerPrefs for instant lightweight local persistence
            var payload = new PlayerPrefsProgressionPayload
            {
                breakfastCompleted = breakfastServingCompleted,
                lunchCompleted = lunchServingCompleted,
                dinnerCompleted = dinnerServingCompleted,
                completedGuidedTutorial = completedGuidedTutorial,
                almusalBestStars = almusalBestStars,
                tanghalianBestStars = tanghalianBestStars,
                hapunanBestStars = hapunanBestStars,
                skillPoints = skillPoints,
                upgFastRiceCooker = upgFastRiceCooker,
                upgFastDishwashing = upgFastDishwashing,
                upgWidePrepSweetSpot = upgWidePrepSweetSpot,
                upgPatienceBuffer = upgPatienceBuffer,
                upgFastDrinkPour = upgFastDrinkPour,
                upgExtraTrayCapacity = upgExtraTrayCapacity,
                completedPrepDishIds = new List<string>(completedPrepDishIds)
            };

            try
            {
                PlayerPrefs.SetString(PlayerPrefsBackupKey, JsonUtility.ToJson(payload));
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameProgressionManager] Could not write PlayerPrefs backup: {ex.Message}");
            }
        }

        #endregion
    }
}
