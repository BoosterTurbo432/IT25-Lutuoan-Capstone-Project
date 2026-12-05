using System;
using System.Collections.Generic;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    [Serializable]
    public class KitchenQueueSlotUI
    {
        public GameObject root;
        public Image background;
        public TMP_Text dishNameText;
        public TMP_Text statusText;
    }

    [Serializable]
    public class FilipinoPantrySlotUI
    {
        public Button button;
        public Image background;
        public Image highlightRing;
        public Image iconImage;
        public TMP_Text filipinoNameText;
        public TMP_Text helperHintText;
        public GameObject addedCheckBadge;
    }

    /// <summary>
    /// Phase 1 — Kitchen Mode (3-Minute Timer, Cooking Mama-inspired):
    /// Streamlined, newbie-friendly step-by-step Filipino kitchen prep:
    /// 1. Select/Add Filipino Ingredients (Sangkap) with glowing cues
    /// 2. Chop (Hiwa) + Mix (Halo) with Knife Safety Guardrail (Iwas-Hiwa)
    /// 3. Cook on Kawali (Pan) / Kaldero (Pot) with Heat/Fire Safety Prompt (Iwas-Sunog)
    /// 4. Wash Dirty Cookware at the Sink (Lababo) before reusing for the next dish
    /// </summary>
    [DisallowMultipleComponent]
    public class KarinderyaKitchenController : MonoBehaviour
    {
        private enum KitchenSubStep
        {
            SelectIngredients = 0,
            ChopWithSafety = 1,
            MixIngredients = 2,
            ReadyToCook = 3,
            CookingOnStove = 4,
            TransferToDisplay = 5,
            WashDirtyCookware = 6,
            AllDishesComplete = 7
        }

        [Header("Top Step Guide & Dish Queue")]
        [SerializeField] private TMP_Text activeDishBannerText;
        [SerializeField] private TMP_Text stepGuideInstructionText;
        [SerializeField] private Image[] stepRailPills; // 0=Sangkap, 1=Prep, 2=Luto, 3=Hugas
        [SerializeField] private KitchenQueueSlotUI[] dishQueueSlots;

        [Header("Filipino Pantry (Sangkap)")]
        [SerializeField] private FilipinoPantrySlotUI[] pantrySlots;

        [Header("Prep Board (Hiwa / Halo + Knife Safety)")]
        [SerializeField] private TMP_Text prepBoardStatusText;
        [SerializeField] private TMP_Text prepSafetyAlertText;
        [SerializeField] private Image prepTimingTrack;
        [SerializeField] private RectTransform prepSafeGreenZone;
        [SerializeField] private RectTransform prepCursorRect;
        [SerializeField] private Image prepKnifeHazardBanner;
        [SerializeField] private Image prepStepProgressFill;
        [SerializeField] private UISpriteSheetAnimator chopAnimator;
        [SerializeField] private UISpriteSheetAnimator mixAnimator;
        [SerializeField] private Button prepActionButton;
        [SerializeField] private TMP_Text prepActionButtonLabel;

        [Header("Stove Station (Kawali / Kaldero + Fire Safety)")]
        [SerializeField] private Image stoveCookwareImage;
        [SerializeField] private Image stoveCookProgressFill;
        [SerializeField] private Image stoveHeatBarFill;
        [SerializeField] private GameObject stoveDirtyBadge;
        [SerializeField] private GameObject stoveFireOverlay;
        [SerializeField] private UISpriteSheetAnimator stoveFireAnimator;
        [SerializeField] private UISpriteSheetAnimator stoveFoamAnimator;
        [SerializeField] private TMP_Text stoveStatusText;
        [SerializeField] private Button startCookButton;
        [SerializeField] private TMP_Text startCookButtonLabel;
        [SerializeField] private Button lowerHeatSafetyButton;
        [SerializeField] private Button fireExtinguisherButton;
        [SerializeField] private Button sendToSinkButton;

        [Header("Cookware Sprites")]
        [SerializeField] private Sprite cleanPanSprite;
        [SerializeField] private Sprite cookedPanSprite;
        [SerializeField] private Sprite overcookedPanSprite;
        [SerializeField] private Sprite cleanPotSprite;
        [SerializeField] private Sprite cookedPotSprite;
        [SerializeField] private Sprite overcookedPotSprite;

        [Header("Kitchen-Mode-Only Dishwashing Sink & Rice Cooker")]
        [SerializeField] private DishwashingSinkStation dishwashingSink;
        [SerializeField] private RiceCookerStation riceCookerStation;

        private FilipinoIngredientCatalog ingredientCatalog;
        private List<KarinderyaRecipeEntry> allShiftDishes = new List<KarinderyaRecipeEntry>();
        private readonly List<KarinderyaRecipeEntry> shiftDishes = new List<KarinderyaRecipeEntry>(); // Stove/Prep-board viand queue
        private KarinderyaRecipeEntry riceCookerKaninDish;
        private bool kaninDishCompleted;
        private bool hasHarvestedKaninForSinangag;
        private readonly List<KarinderyaRecipeEntry> cookedDishes = new List<KarinderyaRecipeEntry>();
        private readonly List<FilipinoIngredientId> activePantryList = new List<FilipinoIngredientId>();
        private readonly HashSet<FilipinoIngredientId> addedIngredientsForDish = new HashSet<FilipinoIngredientId>();

        private int currentDishIndex;
        private KitchenSubStep currentStep = KitchenSubStep.SelectIngredients;
        private bool isRunning;

        // Cookware dirty tracking (enforces Sink dishwashing before reuse)
        private bool isKawaliDirty;
        private bool isKalderoDirty;
        private KarinderyaCookware pendingDirtyWare;

        // Chop / Mix & Knife Safety state
        private float cursorPos = 0.5f;
        private float cursorDir = 1f;
        private int prepHitsDone;
        private int prepHitsRequired = 3;
        private float knifeHazardTimer;
        private bool isKnifeHazardActive;
        private float knifeSafetyCooldown;

        // Stove & Fire Safety state
        private float cookElapsed;
        private float heatLevel = 0.35f;
        private bool isHeatWarningActive;
        private bool isStoveOnFire;
        private float foamEffectTimer;

        // Safety & Kitchen metrics
        public int KitchenSafetyBonusScore { get; private set; }
        public int SafetyMistakesCount { get; private set; }
        public int BurntOrWastedCount { get; private set; }
        public int DishesWashedCount { get; private set; }
        public IReadOnlyList<KarinderyaRecipeEntry> CookedDishes => cookedDishes;

        // Read-only properties for newbie-friendly Guided Tutorial cursor targeting
        public int CurrentStepCode => (int)currentStep;
        public bool IsKnifeHazardActive => isKnifeHazardActive;
        public bool IsHeatWarningActive => isHeatWarningActive;
        public bool IsStoveOnFire => isStoveOnFire;
        public bool IsSinkHoldingDirtyCookware => dishwashingSink != null && dishwashingSink.HasDirtyCookware;
        public string ActiveDishDisplayName => CurrentDish != null ? CurrentDish.dishName : string.Empty;
        public RectTransform PrepActionButtonRect => prepActionButton != null ? prepActionButton.transform as RectTransform : null;
        public RectTransform StartCookButtonRect => startCookButton != null ? startCookButton.transform as RectTransform : null;
        public RectTransform LowerHeatButtonRect => lowerHeatSafetyButton != null ? lowerHeatSafetyButton.transform as RectTransform : null;
        public RectTransform FireExtinguisherButtonRect => fireExtinguisherButton != null ? fireExtinguisherButton.transform as RectTransform : null;
        public RectTransform SendToSinkButtonRect => sendToSinkButton != null ? sendToSinkButton.transform as RectTransform : null;
        public RectTransform SinkStationRect => dishwashingSink != null ? dishwashingSink.transform as RectTransform : null;
        public RectTransform StoveCookwareRect => stoveCookwareImage != null ? stoveCookwareImage.transform as RectTransform : null;
        public RiceCookerStation RiceCooker => riceCookerStation;
        public bool CurrentDishNeedsCookedKanin => CurrentDish != null && CurrentDish.requiresCookedKaninBase && !hasHarvestedKaninForSinangag;
        public bool IsWaitingForRiceCookerOnly => currentStep == KitchenSubStep.AllDishesComplete && riceCookerKaninDish != null && !kaninDishCompleted;

        public RectTransform GetPantryRectForIngredient(FilipinoIngredientId targetId)
        {
            if (pantrySlots == null) return null;
            for (int i = 0; i < activePantryList.Count && i < pantrySlots.Length; i++)
            {
                if (activePantryList[i] == targetId)
                {
                    return pantrySlots[i]?.button != null ? pantrySlots[i].button.transform as RectTransform : null;
                }
            }
            return null;
        }

        public RectTransform GetNextNeededIngredientRect(out string filipinoName)
        {
            filipinoName = string.Empty;
            KarinderyaRecipeEntry dish = CurrentDish;
            if (dish == null || pantrySlots == null) return null;

            for (int i = 0; i < activePantryList.Count && i < pantrySlots.Length; i++)
            {
                FilipinoIngredientId id = activePantryList[i];
                if (dish.requiredIngredients.Contains(id) && !addedIngredientsForDish.Contains(id))
                {
                    filipinoName = ingredientCatalog != null ? ingredientCatalog.GetDisplayName(id) : id.ToString();
                    return pantrySlots[i]?.button != null ? pantrySlots[i].button.transform as RectTransform : null;
                }
            }
            return null;
        }

        public event Action<List<KarinderyaRecipeEntry>> OnAllShiftDishesCooked;
        public event Action OnCookwareWashedClean;

        private void Awake()
        {
            if (prepActionButton != null) prepActionButton.onClick.AddListener(HandlePrepActionClick);
            if (startCookButton != null) startCookButton.onClick.AddListener(HandleCookOrTransferClick);
            if (lowerHeatSafetyButton != null) lowerHeatSafetyButton.onClick.AddListener(HandleLowerHeatClick);
            if (fireExtinguisherButton != null) fireExtinguisherButton.onClick.AddListener(HandleExtinguishFireClick);
            if (sendToSinkButton != null) sendToSinkButton.onClick.AddListener(HandleSendToSinkClick);

            if (dishwashingSink != null)
            {
                dishwashingSink.OnCookwareCleaned += HandleCookwareCleaned;
            }
            if (riceCookerStation != null)
            {
                riceCookerStation.OnKaninHarvested += HandleRiceCookerKaninHarvested;
                riceCookerStation.OnStateChanged += RefreshAllUI;
            }

            if (pantrySlots != null)
            {
                for (int i = 0; i < pantrySlots.Length; i++)
                {
                    int captured = i;
                    if (pantrySlots[i] != null && pantrySlots[i].button != null)
                    {
                        pantrySlots[i].button.onClick.AddListener(() => HandlePantrySlotClicked(captured));
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (dishwashingSink != null)
            {
                dishwashingSink.OnCookwareCleaned -= HandleCookwareCleaned;
            }
            if (riceCookerStation != null)
            {
                riceCookerStation.OnKaninHarvested -= HandleRiceCookerKaninHarvested;
                riceCookerStation.OnStateChanged -= RefreshAllUI;
            }
        }

        public void BeginKitchenPhase(List<KarinderyaRecipeEntry> recipesForShift, FilipinoIngredientCatalog catalog)
        {
            ingredientCatalog = catalog;
            allShiftDishes = recipesForShift != null ? new List<KarinderyaRecipeEntry>(recipesForShift) : new List<KarinderyaRecipeEntry>();
            shiftDishes.Clear();
            riceCookerKaninDish = null;
            kaninDishCompleted = false;
            hasHarvestedKaninForSinangag = false;

            bool shiftHasSinangag = false;
            for (int i = 0; i < allShiftDishes.Count; i++)
            {
                KarinderyaRecipeEntry rec = allShiftDishes[i];
                if (rec == null) continue;
                if (rec.usesRiceCookerStation)
                {
                    riceCookerKaninDish = rec;
                }
                else
                {
                    shiftDishes.Add(rec);
                    if (rec.requiresCookedKaninBase) shiftHasSinangag = true;
                }
            }

            cookedDishes.Clear();
            currentDishIndex = 0;
            isKawaliDirty = false;
            isKalderoDirty = false;
            KitchenSafetyBonusScore = 0;
            SafetyMistakesCount = 0;
            BurntOrWastedCount = 0;
            DishesWashedCount = 0;
            isRunning = true;

            dishwashingSink?.ResetToIdle();
            riceCookerStation?.ResetForShift(usedAsSinangagBase: shiftHasSinangag && riceCookerKaninDish == null);
            BuildShiftPantryList();
            BeginCurrentDish();
        }

        public void StopKitchenPhase()
        {
            isRunning = false;
            riceCookerStation?.StopStation();
            GameAudioManager.Instance?.StopOvercookedAlert();
            HidePrepAnimators();
        }

        private KarinderyaRecipeEntry CurrentDish =>
            (currentDishIndex >= 0 && currentDishIndex < shiftDishes.Count) ? shiftDishes[currentDishIndex] : null;

        private void BuildShiftPantryList()
        {
            activePantryList.Clear();
            var seen = new HashSet<FilipinoIngredientId>();

            // Always show Bigas first in the Filipino Pantry whenever this shift uses the Rice Cooker
            bool shiftUsesRiceCooker = riceCookerKaninDish != null || shiftDishes.Exists(d => d != null && d.requiresCookedKaninBase);
            if (shiftUsesRiceCooker && seen.Add(FilipinoIngredientId.Bigas))
            {
                activePantryList.Add(FilipinoIngredientId.Bigas);
            }

            for (int i = 0; i < allShiftDishes.Count; i++)
            {
                List<FilipinoIngredientId> reqs = allShiftDishes[i].requiredIngredients;
                if (reqs == null) continue;
                for (int j = 0; j < reqs.Count; j++)
                {
                    if (seen.Add(reqs[j]))
                    {
                        activePantryList.Add(reqs[j]);
                    }
                }
            }

            if (pantrySlots == null) return;
            for (int i = 0; i < pantrySlots.Length; i++)
            {
                FilipinoPantrySlotUI slot = pantrySlots[i];
                if (slot == null || slot.button == null) continue;

                bool hasItem = i < activePantryList.Count;
                slot.button.gameObject.SetActive(hasItem);
                if (!hasItem) continue;

                FilipinoIngredientId id = activePantryList[i];
                FilipinoIngredientEntry entry;
                if (ingredientCatalog != null)
                {
                    ingredientCatalog.TryGetIngredient(id, out entry);
                }
                else
                {
                    entry = new FilipinoIngredientEntry { id = id, filipinoName = id.ToString(), helperSubtitle = string.Empty, badgeColor = Color.white };
                }

                if (slot.filipinoNameText != null) slot.filipinoNameText.text = entry.filipinoName;
                if (slot.helperHintText != null) slot.helperHintText.text = entry.helperSubtitle;
                if (slot.iconImage != null)
                {
                    if (entry.icon != null)
                    {
                        slot.iconImage.sprite = entry.icon;
                        slot.iconImage.color = Color.white;
                    }
                    else
                    {
                        slot.iconImage.color = entry.badgeColor;
                    }
                }
            }
        }

        private void BeginCurrentDish()
        {
            addedIngredientsForDish.Clear();
            prepHitsDone = 0;
            cookElapsed = 0f;
            heatLevel = 0.30f;
            isHeatWarningActive = false;
            isStoveOnFire = false;
            isKnifeHazardActive = false;
            knifeSafetyCooldown = 0f;
            knifeHazardTimer = 2.6f;

            GameAudioManager.Instance?.StopOvercookedAlert();
            HidePrepAnimators();

            if (CurrentDish == null)
            {
                currentStep = KitchenSubStep.AllDishesComplete;
                RefreshAllUI();
                CheckIfAllShiftDishesComplete();
                return;
            }

            // Enforce dishwashing if required cookware is dirty
            if (IsCookwareDirty(CurrentDish.requiredCookware))
            {
                currentStep = KitchenSubStep.WashDirtyCookware;
                pendingDirtyWare = CurrentDish.requiredCookware;
                if (dishwashingSink != null && !dishwashingSink.HasDirtyCookware)
                {
                    dishwashingSink.LoadDirtyCookware(pendingDirtyWare);
                }
            }
            else
            {
                currentStep = KitchenSubStep.SelectIngredients;
            }

            RefreshAllUI();
        }

        private void Update()
        {
            if (!isRunning || Time.timeScale <= 0f) return;

            if (foamEffectTimer > 0f)
            {
                foamEffectTimer -= Time.deltaTime;
                if (foamEffectTimer <= 0f && stoveFoamAnimator != null)
                {
                    stoveFoamAnimator.StopAndHide();
                }
            }

            if (currentStep == KitchenSubStep.ChopWithSafety)
            {
                UpdateChopSafetyMinigame(Time.deltaTime);
            }
            else if (currentStep == KitchenSubStep.CookingOnStove)
            {
                UpdateStoveCookingAndSafety(Time.deltaTime);
            }

            UpdateAliveCookwareMotion();
            UpdatePantryGlowPulse();
        }

        private void UpdateAliveCookwareMotion()
        {
            if (stoveCookwareImage == null) return;
            Transform wareTf = stoveCookwareImage.transform;

            if (currentStep == KitchenSubStep.CookingOnStove)
            {
                if (isStoveOnFire)
                {
                    float jitter = Mathf.Sin(Time.time * 42f) * 6.5f;
                    float scale = 1f + Mathf.Sin(Time.time * 22f) * 0.06f;
                    wareTf.localRotation = Quaternion.Euler(0f, 0f, jitter);
                    wareTf.localScale = new Vector3(scale, scale, 1f);
                    if (fireExtinguisherButton != null && fireExtinguisherButton.gameObject.activeSelf)
                    {
                        float ePulse = 1f + Mathf.Sin(Time.time * 10f) * 0.06f;
                        fireExtinguisherButton.transform.localScale = new Vector3(ePulse, ePulse, 1f);
                    }
                }
                else if (isHeatWarningActive)
                {
                    float jitter = Mathf.Sin(Time.time * 30f) * 4.2f;
                    float scale = 1f + Mathf.Sin(Time.time * 16f) * 0.045f;
                    wareTf.localRotation = Quaternion.Euler(0f, 0f, jitter);
                    wareTf.localScale = new Vector3(scale, scale, 1f);
                    if (lowerHeatSafetyButton != null && lowerHeatSafetyButton.gameObject.activeSelf)
                    {
                        float hPulse = 1f + Mathf.Sin(Time.time * 9f) * 0.05f;
                        lowerHeatSafetyButton.transform.localScale = new Vector3(hPulse, hPulse, 1f);
                    }
                }
                else
                {
                    // Warm lively simmering wobble while cooking safely
                    float wobble = Mathf.Sin(Time.time * 9.5f) * 2.6f;
                    float simmer = 1f + Mathf.Sin(Time.time * 7.5f) * 0.032f;
                    wareTf.localRotation = Quaternion.Euler(0f, 0f, wobble);
                    wareTf.localScale = new Vector3(simmer, 2f - simmer, 1f);
                }
            }
            else if (currentStep == KitchenSubStep.TransferToDisplay)
            {
                float readyBounce = 1f + Mathf.Sin(Time.time * 5.5f) * 0.04f;
                wareTf.localRotation = Quaternion.identity;
                wareTf.localScale = new Vector3(readyBounce, readyBounce, 1f);
            }
            else
            {
                wareTf.localRotation = Quaternion.identity;
                wareTf.localScale = Vector3.one;
            }
        }

        #region Step 1: Filipino Pantry Selection

        private void HandleRiceCookerKaninHarvested()
        {
            if (!isRunning) return;

            KitchenSafetyBonusScore += 45;

            if (riceCookerKaninDish != null && !kaninDishCompleted)
            {
                kaninDishCompleted = true;
                if (!cookedDishes.Contains(riceCookerKaninDish))
                {
                    cookedDishes.Insert(0, riceCookerKaninDish);
                }
                if (prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = "<color=#4ADE80>Kanin transferred to Bandehado! Wash the dirty inner pot at Lababo if needed.</color>";
                }
            }
            else
            {
                hasHarvestedKaninForSinangag = true;
                if (prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = "<color=#4ADE80>Cooked Kanin ready! Use it to fry Sinangag in your Kawali!</color>";
                }
            }

            RefreshAllUI();
            CheckIfAllShiftDishesComplete();
        }

        private void CheckIfAllShiftDishesComplete()
        {
            bool allStoveViandsDone = currentDishIndex >= shiftDishes.Count;
            bool kaninRequirementMet = riceCookerKaninDish == null || kaninDishCompleted;

            if (allStoveViandsDone && kaninRequirementMet)
            {
                isRunning = false;
                riceCookerStation?.StopStation();
                OnAllShiftDishesCooked?.Invoke(new List<KarinderyaRecipeEntry>(cookedDishes));
            }
        }

        private void HandlePantrySlotClicked(int slotIndex)
        {
            if (!isRunning || slotIndex < 0 || slotIndex >= activePantryList.Count) return;

            FilipinoIngredientId clicked = activePantryList[slotIndex];

            // Raw Bigas is strictly excluded from knife-chopping & bowl-mixing -> routes straight to Rice Cooker Station!
            bool isExcludedFromPrep = clicked == FilipinoIngredientId.Bigas ||
                                      (ingredientCatalog != null &&
                                       ingredientCatalog.TryGetIngredient(clicked, out FilipinoIngredientEntry ingEntry) &&
                                       ingEntry.excludeFromPrepBoard);
            if (isExcludedFromPrep)
            {
                if (riceCookerStation != null && riceCookerStation.TryLoadRawBigas())
                {
                    if (prepSafetyAlertText != null)
                    {
                        prepSafetyAlertText.text = "<color=#38BDF8>Bigas loaded into Rice Cooker! Step 2: Rinse at Lababo Sink.</color>";
                    }
                    RefreshAllUI();
                }
                return;
            }

            if (currentStep != KitchenSubStep.SelectIngredients || CurrentDish == null) return;
            if (!CurrentDish.requiredIngredients.Contains(clicked))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (pantrySlots != null && slotIndex < pantrySlots.Length && pantrySlots[slotIndex]?.button != null)
                {
                    KarinderyaUIJuice.ShakeHorizontal(this, pantrySlots[slotIndex].button.transform as RectTransform, 8f, 0.22f);
                }
                if (prepSafetyAlertText != null)
                {
                    string name = ingredientCatalog != null ? ingredientCatalog.GetDisplayName(clicked) : clicked.ToString();
                    prepSafetyAlertText.text = $"<color=#FBBF24>Hindi kailangan ang {name} para sa {CurrentDish.dishName}!</color>";
                }
                return;
            }

            if (addedIngredientsForDish.Add(clicked))
            {
                GameAudioManager.Instance?.PlayTapPickup();
                string name = ingredientCatalog != null ? ingredientCatalog.GetDisplayName(clicked) : clicked.ToString();
                if (pantrySlots != null && slotIndex < pantrySlots.Length && pantrySlots[slotIndex]?.button != null)
                {
                    Transform slotTf = pantrySlots[slotIndex].button.transform;
                    KarinderyaUIJuice.PunchScale(this, slotTf, 0.16f, 0.20f);
                    KarinderyaUIJuice.SpawnFloatingFeedback(this, slotTf, $"+{name}!", new Color(0.45f, 0.96f, 0.58f, 1f), 24f);
                }
                if (prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = $"<color=#4ADE80>Nadagdag ang {name}!</color>";
                }

                if (addedIngredientsForDish.Count >= CurrentDish.requiredIngredients.Count)
                {
                    AdvanceToPrepStep();
                }
                else
                {
                    RefreshAllUI();
                }
            }
        }

        private void AdvanceToPrepStep()
        {
            if (CurrentDish == null) return;

            prepHitsDone = 0;
            if (CurrentDish.requiresChop)
            {
                currentStep = KitchenSubStep.ChopWithSafety;
                prepHitsRequired = 3;
                cursorPos = 0.15f;
                cursorDir = 1f;
                knifeHazardTimer = 2.4f;
                isKnifeHazardActive = false;
                if (chopAnimator != null)
                {
                    chopAnimator.gameObject.SetActive(true);
                    chopAnimator.PlayLoop();
                }
            }
            else if (CurrentDish.requiresMix)
            {
                currentStep = KitchenSubStep.MixIngredients;
                prepHitsRequired = 3;
                if (mixAnimator != null)
                {
                    mixAnimator.gameObject.SetActive(true);
                    mixAnimator.PlayLoop();
                }
            }
            else
            {
                currentStep = KitchenSubStep.ReadyToCook;
            }

            RefreshAllUI();
        }

        #endregion

        #region Step 2: Chop / Mix + Knife Safety Guardrail

        private void UpdateChopSafetyMinigame(float dt)
        {
            if (knifeSafetyCooldown > 0f)
            {
                knifeSafetyCooldown -= dt;
                return;
            }

            // Gentle, student-friendly sweep speed (slowed further by Precision Prep Board upgrade!)
            float cursorMult = GameProgressionManager.HasInstance
                ? GameProgressionManager.Instance.GetPrepCursorSpeedMultiplier()
                : 1f;
            cursorPos += cursorDir * dt * 0.72f * cursorMult;
            if (cursorPos >= 0.96f) { cursorPos = 0.96f; cursorDir = -1f; }
            else if (cursorPos <= 0.04f) { cursorPos = 0.04f; cursorDir = 1f; }

            // Periodic Knife Safety Guardrail warning ("Mag-ingat sa Daliri!")
            knifeHazardTimer -= dt;
            if (knifeHazardTimer <= 0f)
            {
                isKnifeHazardActive = !isKnifeHazardActive;
                knifeHazardTimer = isKnifeHazardActive ? 1.15f : UnityEngine.Random.Range(2.4f, 3.6f);
                if (prepKnifeHazardBanner != null)
                {
                    prepKnifeHazardBanner.gameObject.SetActive(isKnifeHazardActive);
                }
                if (isKnifeHazardActive && prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = "<color=#EF4444>MAG-INGAT! Fingers near blade — WAIT before chopping!</color>";
                }
                else if (!isKnifeHazardActive && prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = "<color=#4ADE80>Safe! Click HIWA while cursor is in the green zone.</color>";
                }
            }

            UpdateCursorVisual();
        }

        private void HandlePrepActionClick()
        {
            if (!isRunning || CurrentDish == null) return;

            if (currentStep == KitchenSubStep.ChopWithSafety)
            {
                if (knifeSafetyCooldown > 0f) return;

                if (isKnifeHazardActive)
                {
                    // Knife Safety Triggered: newbie-friendly coaching pause instead of instant fail
                    SafetyMistakesCount++;
                    knifeSafetyCooldown = 0.65f;
                    isKnifeHazardActive = false;
                    knifeHazardTimer = 2.8f;
                    if (prepKnifeHazardBanner != null) prepKnifeHazardBanner.gameObject.SetActive(false);
                    GameAudioManager.Instance?.PlayNotSatisfied();
                    if (prepActionButton != null)
                    {
                        KarinderyaUIJuice.ShakeHorizontal(this, prepActionButton.transform as RectTransform, 11f, 0.26f);
                        KarinderyaUIJuice.SpawnFloatingFeedback(this, prepActionButton.transform, "INGAT SA DALIRI!", new Color(0.98f, 0.36f, 0.36f, 1f), 28f);
                    }
                    if (prepSafetyAlertText != null)
                    {
                        prepSafetyAlertText.text = "<color=#EF4444>Ingat sa Daliri! Always pause when the blade guard flashes red.</color>";
                    }
                    return;
                }

                float sweetHalf = GameProgressionManager.HasInstance
                    ? GameProgressionManager.Instance.GetPrepSweetSpotHalfWidth()
                    : 0.24f;
                bool inGreen = Mathf.Abs(cursorPos - 0.5f) <= sweetHalf;
                if (inGreen)
                {
                    prepHitsDone++;
                    KitchenSafetyBonusScore += 25;
                    GameAudioManager.Instance?.PlayChop();
                    if (prepActionButton != null)
                    {
                        KarinderyaUIJuice.PunchScale(this, prepActionButton.transform, 0.14f, 0.18f);
                        KarinderyaUIJuice.SpawnFloatingFeedback(this, prepActionButton.transform, "MAGALING! +25", new Color(0.32f, 0.94f, 0.52f, 1f), 28f);
                    }
                    if (chopAnimator != null) KarinderyaUIJuice.PunchScale(this, chopAnimator.transform, 0.22f, 0.20f);
                    if (prepSafetyAlertText != null)
                    {
                        prepSafetyAlertText.text = $"<color=#4ADE80>Magaling! Clean & Safe Chop ({prepHitsDone}/{prepHitsRequired})</color>";
                    }
                }
                else
                {
                    // Generous beginner forgiveness: still counts progress slowly so newbies never stall
                    prepHitsDone++;
                    GameAudioManager.Instance?.PlayChop();
                    if (prepActionButton != null)
                    {
                        KarinderyaUIJuice.PunchScale(this, prepActionButton.transform, 0.10f, 0.16f);
                        KarinderyaUIJuice.SpawnFloatingFeedback(this, prepActionButton.transform, "OKAY CHOP!", new Color(0.99f, 0.86f, 0.32f, 1f), 25f);
                    }
                    if (prepSafetyAlertText != null)
                    {
                        prepSafetyAlertText.text = $"<color=#FDE047>Okay chop! Aim for the green center ({prepHitsDone}/{prepHitsRequired})</color>";
                    }
                }

                if (prepHitsDone >= prepHitsRequired)
                {
                    if (chopAnimator != null) chopAnimator.StopAndHide();
                    if (CurrentDish.requiresMix)
                    {
                        currentStep = KitchenSubStep.MixIngredients;
                        prepHitsDone = 0;
                        prepHitsRequired = 3;
                        if (mixAnimator != null)
                        {
                            mixAnimator.gameObject.SetActive(true);
                            mixAnimator.PlayLoop();
                        }
                    }
                    else
                    {
                        currentStep = KitchenSubStep.ReadyToCook;
                    }
                }
                RefreshAllUI();
            }
            else if (currentStep == KitchenSubStep.MixIngredients)
            {
                prepHitsDone++;
                KitchenSafetyBonusScore += 15;
                GameAudioManager.Instance?.PlayMix();
                if (prepActionButton != null)
                {
                    KarinderyaUIJuice.PunchScale(this, prepActionButton.transform, 0.14f, 0.18f);
                    KarinderyaUIJuice.SpawnFloatingFeedback(this, prepActionButton.transform, "HALO! +15", new Color(0.45f, 0.94f, 0.62f, 1f), 26f);
                }
                if (mixAnimator != null) KarinderyaUIJuice.PunchScale(this, mixAnimator.transform, 0.22f, 0.20f);
                if (prepSafetyAlertText != null)
                {
                    prepSafetyAlertText.text = $"<color=#4ADE80>Halo nang maayos! ({prepHitsDone}/{prepHitsRequired})</color>";
                }

                if (prepHitsDone >= prepHitsRequired)
                {
                    if (mixAnimator != null) mixAnimator.StopAndHide();
                    currentStep = KitchenSubStep.ReadyToCook;
                }
                RefreshAllUI();
            }
        }

        #endregion

        #region Step 3: Stove Cooking + Heat/Fire Safety Guardrail

        private void HandleCookOrTransferClick()
        {
            if (!isRunning || CurrentDish == null) return;

            if (currentStep == KitchenSubStep.ReadyToCook)
            {
                if (CurrentDish.requiresCookedKaninBase && !hasHarvestedKaninForSinangag)
                {
                    GameAudioManager.Instance?.PlayNotSatisfied();
                    if (stoveStatusText != null)
                    {
                        stoveStatusText.text = "<color=#FBBF24>Need Cooked Kanin first!</color>\nCook & harvest Kanin in the Rice Cooker on the right.";
                    }
                    return;
                }

                if (IsCookwareDirty(CurrentDish.requiredCookware))
                {
                    GameAudioManager.Instance?.PlayNotSatisfied();
                    currentStep = KitchenSubStep.WashDirtyCookware;
                    pendingDirtyWare = CurrentDish.requiredCookware;
                    dishwashingSink?.LoadDirtyCookware(pendingDirtyWare);
                    RefreshAllUI();
                    return;
                }

                currentStep = KitchenSubStep.CookingOnStove;
                cookElapsed = 0f;
                heatLevel = 0.35f;
                isHeatWarningActive = false;
                isStoveOnFire = false;
                GameAudioManager.Instance?.PlayCooked();
                RefreshAllUI();
            }
            else if (currentStep == KitchenSubStep.TransferToDisplay)
            {
                TransferCookedDishAndMarkDirty();
            }
        }

        private void UpdateStoveCookingAndSafety(float dt)
        {
            if (CurrentDish == null) return;

            if (isStoveOnFire)
            {
                // Cooking pauses safely while fire must be extinguished
                return;
            }

            cookElapsed += dt;
            heatLevel += dt * 0.145f;

            if (heatLevel >= 0.72f && !isHeatWarningActive)
            {
                isHeatWarningActive = true;
                if (lowerHeatSafetyButton != null) lowerHeatSafetyButton.gameObject.SetActive(true);
                if (stoveStatusText != null)
                {
                    stoveStatusText.text = "<color=#F59E0B>Masyadong Mainit! Tap 'Hinaan ang Apoy'!</color>";
                }
            }

            if (heatLevel >= 1.0f)
            {
                heatLevel = 1.0f;
                TriggerStoveFire();
                return;
            }

            float cookRatio = Mathf.Clamp01(cookElapsed / Mathf.Max(2f, CurrentDish.cookDurationSeconds));
            if (stoveCookProgressFill != null) stoveCookProgressFill.fillAmount = cookRatio;
            if (stoveHeatBarFill != null)
            {
                stoveHeatBarFill.fillAmount = Mathf.Clamp01(heatLevel);
                stoveHeatBarFill.color = heatLevel >= 0.72f
                    ? new Color(0.94f, 0.27f, 0.27f, 1f)
                    : (heatLevel >= 0.50f ? new Color(0.96f, 0.72f, 0.14f, 1f) : new Color(0.24f, 0.80f, 0.45f, 1f));
            }

            if (cookElapsed >= CurrentDish.cookDurationSeconds)
            {
                isHeatWarningActive = false;
                if (lowerHeatSafetyButton != null) lowerHeatSafetyButton.gameObject.SetActive(false);
                currentStep = KitchenSubStep.TransferToDisplay;
                GameAudioManager.Instance?.PlaySatisfied();
                RefreshAllUI();
            }
        }

        private void HandleLowerHeatClick()
        {
            if (!isRunning || currentStep != KitchenSubStep.CookingOnStove || isStoveOnFire) return;

            heatLevel = 0.28f;
            isHeatWarningActive = false;
            KitchenSafetyBonusScore += 40;
            GameAudioManager.Instance?.PlayTapPickup();
            if (stoveCookwareImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, stoveCookwareImage.transform, 0.14f, 0.20f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, stoveCookwareImage.transform, "+40 SAFE HEAT!", new Color(0.32f, 0.94f, 0.56f, 1f), 28f);
            }
            if (lowerHeatSafetyButton != null) lowerHeatSafetyButton.gameObject.SetActive(false);
            if (stoveStatusText != null)
            {
                stoveStatusText.text = "<color=#4ADE80>Apoy hininaan! Safe simmering (+40 Safety Bonus)</color>";
            }
        }

        private void TriggerStoveFire()
        {
            isStoveOnFire = true;
            isHeatWarningActive = false;
            SafetyMistakesCount++;
            BurntOrWastedCount++;
            if (lowerHeatSafetyButton != null) lowerHeatSafetyButton.gameObject.SetActive(false);
            if (stoveFireOverlay != null) stoveFireOverlay.SetActive(true);
            if (stoveFireAnimator != null) stoveFireAnimator.PlayLoop();
            if (fireExtinguisherButton != null) fireExtinguisherButton.gameObject.SetActive(true);
            GameAudioManager.Instance?.StartOvercookedAlert();
            RefreshStovePanel();
            if (stoveStatusText != null)
            {
                stoveStatusText.text = "<color=#EF4444>SUNOG! Tap Fire Extinguisher now!</color>";
            }
        }

        private void HandleExtinguishFireClick()
        {
            if (!isStoveOnFire) return;

            isStoveOnFire = false;
            heatLevel = 0.25f;
            GameAudioManager.Instance?.StopOvercookedAlert();
            GameAudioManager.Instance?.PlayFireExtinguisher();

            if (stoveFireOverlay != null) stoveFireOverlay.SetActive(false);
            if (stoveFireAnimator != null) stoveFireAnimator.StopAndHide();
            if (fireExtinguisherButton != null) fireExtinguisherButton.gameObject.SetActive(false);

            if (stoveFoamAnimator != null)
            {
                stoveFoamAnimator.PlayOneShot(0.72f);
                foamEffectTimer = 0.75f;
            }

            if (stoveStatusText != null)
            {
                stoveStatusText.text = "<color=#38BDF8>Apoy napatay! Continuing to cook safely...</color>";
            }
        }

        private void TransferCookedDishAndMarkDirty()
        {
            if (CurrentDish == null) return;

            cookedDishes.Add(CurrentDish);
            KarinderyaCookware usedWare = CurrentDish.requiredCookware;
            SetCookwareDirty(usedWare, true);
            pendingDirtyWare = usedWare;
            GameAudioManager.Instance?.PlaySatisfied();
            if (stoveCookwareImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, stoveCookwareImage.transform, 0.20f, 0.26f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, stoveCookwareImage.transform, $"{CurrentDish.dishName} LUTO NA!", new Color(0.99f, 0.86f, 0.32f, 1f), 30f);
            }

            bool moreDishesRemain = currentDishIndex + 1 < shiftDishes.Count;
            if (!moreDishesRemain)
            {
                // All shift dishes cooked! Transition straight to Serving Mode (Phase 2)
                currentDishIndex++;
                BeginCurrentDish();
                return;
            }

            // Dishwashing Mechanic (Kitchen Mode Only): used pan/pot is now dirty and must be scrubbed at Sink
            currentStep = KitchenSubStep.WashDirtyCookware;
            RefreshAllUI();
        }

        #endregion

        #region Step 4: Dishwashing Handoff (Lababo)

        private void HandleSendToSinkClick()
        {
            if (!isRunning || currentStep != KitchenSubStep.WashDirtyCookware || dishwashingSink == null) return;
            if (dishwashingSink.IsBusy)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (stoveStatusText != null)
                {
                    stoveStatusText.text = "<color=#FBBF24>Lababo Sink is busy!</color> Finish rinsing/washing at the Sink first.";
                }
                return;
            }
            GameAudioManager.Instance?.PlayTapPickup();
            dishwashingSink.LoadDirtyCookware(pendingDirtyWare);
            RefreshAllUI();
        }

        private void HandleCookwareCleaned(KarinderyaCookware cleanedWare)
        {
            if (cleanedWare == KarinderyaCookware.RiceCookerPot)
            {
                DishesWashedCount++;
                KitchenSafetyBonusScore += 50;
                RefreshAllUI();
                return;
            }

            SetCookwareDirty(cleanedWare, false);
            DishesWashedCount++;
            KitchenSafetyBonusScore += 50;
            OnCookwareWashedClean?.Invoke();

            if (currentStep == KitchenSubStep.WashDirtyCookware)
            {
                currentDishIndex++;
                BeginCurrentDish();
            }
            else
            {
                RefreshAllUI();
            }
        }

        private bool IsCookwareDirty(KarinderyaCookware ware)
        {
            return ware == KarinderyaCookware.Kawali ? isKawaliDirty : isKalderoDirty;
        }

        private void SetCookwareDirty(KarinderyaCookware ware, bool dirty)
        {
            if (ware == KarinderyaCookware.Kawali) isKawaliDirty = dirty;
            else isKalderoDirty = dirty;
        }

        #endregion

        #region UI Refresh

        private void RefreshAllUI()
        {
            RefreshQueueSlots();
            RefreshStepRail();
            RefreshPantryHighlights();
            RefreshPrepPanel();
            RefreshStovePanel();

            KarinderyaRecipeEntry dish = CurrentDish;
            if (activeDishBannerText != null)
            {
                if (dish == null)
                {
                    activeDishBannerText.text = IsWaitingForRiceCookerOnly
                        ? "<color=#FDE047>All Viands Done! Finish & transfer Kanin from the Rice Cooker!</color>"
                        : "<color=#4ADE80>Lahat ng Ulam Luto na! Preparing Serving Counter...</color>";
                }
                else
                {
                    string kaninHint = dish.requiresCookedKaninBase && !hasHarvestedKaninForSinangag
                        ? " + <color=#38BDF8>Needs Kanin (Rice Cooker)</color>"
                        : string.Empty;
                    activeDishBannerText.text = $"Niluluto ({currentDishIndex + 1}/{shiftDishes.Count}): <color=#FDE047>{dish.dishName}</color> ({dish.englishHint}) — {dish.GetCookwareFilipinoLabel()}{kaninHint}";
                }
            }

            if (stepGuideInstructionText != null)
            {
                if (IsWaitingForRiceCookerOnly)
                {
                    stepGuideInstructionText.text = "RICE COOKER: Finish cooking & transfer Kanin to Bandehado to open Serving Mode!";
                }
                else
                {
                    stepGuideInstructionText.text = currentStep switch
                    {
                        KitchenSubStep.SelectIngredients => "STEP 1 (SANGKAP): Tap glowing ingredients for the board, or tap Bigas for the Rice Cooker!",
                        KitchenSubStep.ChopWithSafety => "STEP 2 (HIWA + SAFETY): Click HIWA on green — WAIT when red Blade Guard flashes!",
                        KitchenSubStep.MixIngredients => "STEP 2 (HALO): Click HALO 3 times to mix & season!",
                        KitchenSubStep.ReadyToCook => CurrentDishNeedsCookedKanin
                            ? "RICE COOKER NEEDED: Cook & harvest Kanin in the Rice Cooker (right) before frying Sinangag!"
                            : $"STEP 3 (LUTO): Click 'Lutuin' to start {dish?.GetMethodLabel() ?? "cooking"} on the stove!",
                        KitchenSubStep.CookingOnStove => "STEP 3 (STOVE SAFETY): Watch the heat bar! Tap 'Hinaan ang Apoy' if heat turns red.",
                        KitchenSubStep.TransferToDisplay => "STEP 3 DONE: Click 'Ilagay sa Bandehado' to move the hot dish to the display tray!",
                        KitchenSubStep.WashDirtyCookware => "STEP 4 (HUGAS-PINGGAN): Pan/Pot is dirty! Send to Sink (Lababo) and scrub until 100% clean!",
                        _ => "Lahat ng ulam handa na! Moving to 3-Minute Serving Mode..."
                    };
                }
            }
        }

        private void RefreshQueueSlots()
        {
            if (dishQueueSlots == null) return;
            for (int i = 0; i < dishQueueSlots.Length; i++)
            {
                KitchenQueueSlotUI slot = dishQueueSlots[i];
                if (slot == null || slot.root == null) continue;

                bool active = i < allShiftDishes.Count;
                slot.root.SetActive(active);
                if (!active) continue;

                KarinderyaRecipeEntry rec = allShiftDishes[i];
                bool isDone = cookedDishes.Contains(rec);
                bool isRiceDish = rec.usesRiceCookerStation;
                bool isCurrent = !isDone && !isRiceDish && CurrentDish == rec;

                if (slot.dishNameText != null) slot.dishNameText.text = $"{i + 1}. {rec.dishName}";
                if (slot.statusText != null)
                {
                    if (isDone) slot.statusText.text = "<color=#4ADE80>LUTO NA ✓</color>";
                    else if (isRiceDish)
                    {
                        slot.statusText.text = riceCookerStation != null && riceCookerStation.IsCooking
                            ? "<color=#FDE047>AUTO-COOKING...</color>"
                            : (riceCookerStation != null && riceCookerStation.IsKaninReady
                                ? "<color=#4ADE80>KANIN READY!</color>"
                                : "<color=#38BDF8>RICE COOKER</color>");
                    }
                    else if (isCurrent) slot.statusText.text = "<color=#FDE047>NILULUTO...</color>";
                    else slot.statusText.text = "<color=#94A3B8>SUSUNOD</color>";
                }
                if (slot.background != null)
                {
                    slot.background.color = isDone
                        ? new Color(0.14f, 0.34f, 0.20f, 0.95f)
                        : (isCurrent || (isRiceDish && riceCookerStation != null && riceCookerStation.CurrentState != RiceCookerState.Empty)
                            ? new Color(0.42f, 0.26f, 0.12f, 0.98f)
                            : new Color(0.16f, 0.13f, 0.11f, 0.90f));
                }
            }
        }

        private void RefreshStepRail()
        {
            if (stepRailPills == null || stepRailPills.Length < 4) return;

            int activeStage = currentStep switch
            {
                KitchenSubStep.SelectIngredients => 0,
                KitchenSubStep.ChopWithSafety => 1,
                KitchenSubStep.MixIngredients => 1,
                KitchenSubStep.ReadyToCook => 2,
                KitchenSubStep.CookingOnStove => 2,
                KitchenSubStep.TransferToDisplay => 2,
                KitchenSubStep.WashDirtyCookware => 3,
                _ => 4
            };

            for (int i = 0; i < 4; i++)
            {
                if (stepRailPills[i] == null) continue;
                if (i < activeStage) stepRailPills[i].color = new Color(0.16f, 0.64f, 0.34f, 1f);
                else if (i == activeStage) stepRailPills[i].color = new Color(0.95f, 0.64f, 0.16f, 1f);
                else stepRailPills[i].color = new Color(0.24f, 0.20f, 0.18f, 0.85f);
            }
        }

        private void RefreshPantryHighlights()
        {
            if (pantrySlots == null) return;
            KarinderyaRecipeEntry dish = CurrentDish;
            bool shiftStillNeedsKanin = (riceCookerKaninDish != null && !kaninDishCompleted) ||
                                        (dish != null && dish.requiresCookedKaninBase && !hasHarvestedKaninForSinangag);
            bool riceCookerReadyForBigas = riceCookerStation != null && riceCookerStation.CurrentState == RiceCookerState.Empty;

            for (int i = 0; i < pantrySlots.Length; i++)
            {
                FilipinoPantrySlotUI slot = pantrySlots[i];
                if (slot == null || i >= activePantryList.Count) continue;

                FilipinoIngredientId id = activePantryList[i];
                if (id == FilipinoIngredientId.Bigas)
                {
                    bool bigasLoadedOrDone = !riceCookerReadyForBigas || !shiftStillNeedsKanin;
                    bool highlightBigas = shiftStillNeedsKanin && riceCookerReadyForBigas;
                    if (slot.addedCheckBadge != null) slot.addedCheckBadge.SetActive(bigasLoadedOrDone && !highlightBigas);
                    if (slot.highlightRing != null) slot.highlightRing.enabled = highlightBigas;
                    if (slot.button != null) slot.button.interactable = riceCookerStation != null && riceCookerStation.CurrentState == RiceCookerState.Empty;
                    if (slot.background != null)
                    {
                        slot.background.color = highlightBigas
                            ? new Color(0.18f, 0.36f, 0.46f, 0.98f)
                            : (bigasLoadedOrDone ? new Color(0.16f, 0.36f, 0.22f, 0.95f) : new Color(0.18f, 0.15f, 0.13f, 0.88f));
                    }
                    continue;
                }

                bool needed = dish != null && dish.requiredIngredients.Contains(id);
                bool added = addedIngredientsForDish.Contains(id);

                if (slot.addedCheckBadge != null) slot.addedCheckBadge.SetActive(added);
                if (slot.highlightRing != null) slot.highlightRing.enabled = currentStep == KitchenSubStep.SelectIngredients && needed && !added;
                if (slot.button != null) slot.button.interactable = currentStep == KitchenSubStep.SelectIngredients && !added;
                if (slot.background != null)
                {
                    slot.background.color = added
                        ? new Color(0.16f, 0.36f, 0.22f, 0.95f)
                        : (needed && currentStep == KitchenSubStep.SelectIngredients
                            ? new Color(0.38f, 0.26f, 0.14f, 0.98f)
                            : new Color(0.18f, 0.15f, 0.13f, 0.88f));
                }
            }
        }

        private void UpdatePantryGlowPulse()
        {
            if (pantrySlots == null) return;
            float a = Mathf.Lerp(0.45f, 1.0f, (Mathf.Sin(Time.time * 5f) + 1f) * 0.5f);
            for (int i = 0; i < pantrySlots.Length; i++)
            {
                if (pantrySlots[i] != null && pantrySlots[i].highlightRing != null && pantrySlots[i].highlightRing.enabled)
                {
                    pantrySlots[i].highlightRing.color = new Color(0.98f, 0.82f, 0.22f, a);
                }
            }
        }

        private void RefreshPrepPanel()
        {
            bool showTiming = currentStep == KitchenSubStep.ChopWithSafety;
            if (prepTimingTrack != null) prepTimingTrack.gameObject.SetActive(showTiming);
            if (prepSafeGreenZone != null)
            {
                float sweetHalf = GameProgressionManager.HasInstance
                    ? GameProgressionManager.Instance.GetPrepSweetSpotHalfWidth()
                    : 0.24f;
                prepSafeGreenZone.anchorMin = new Vector2(Mathf.Clamp(0.5f - sweetHalf, 0.05f, 0.45f), 0.10f);
                prepSafeGreenZone.anchorMax = new Vector2(Mathf.Clamp(0.5f + sweetHalf, 0.55f, 0.95f), 0.90f);
                prepSafeGreenZone.offsetMin = Vector2.zero;
                prepSafeGreenZone.offsetMax = Vector2.zero;
            }
            if (prepKnifeHazardBanner != null && !showTiming) prepKnifeHazardBanner.gameObject.SetActive(false);

            bool canPressPrep = currentStep == KitchenSubStep.ChopWithSafety || currentStep == KitchenSubStep.MixIngredients;
            if (prepActionButton != null) prepActionButton.interactable = canPressPrep;

            if (prepActionButtonLabel != null)
            {
                if (currentStep == KitchenSubStep.ChopWithSafety) prepActionButtonLabel.text = $"HIWA! Chop ({prepHitsDone}/{prepHitsRequired})";
                else if (currentStep == KitchenSubStep.MixIngredients) prepActionButtonLabel.text = $"HALO! Mix ({prepHitsDone}/{prepHitsRequired})";
                else prepActionButtonLabel.text = "Prep Board Ready";
            }

            if (prepStepProgressFill != null)
            {
                if (currentStep == KitchenSubStep.SelectIngredients && CurrentDish != null)
                {
                    prepStepProgressFill.fillAmount = CurrentDish.requiredIngredients.Count > 0
                        ? (float)addedIngredientsForDish.Count / CurrentDish.requiredIngredients.Count
                        : 0f;
                }
                else if (canPressPrep)
                {
                    prepStepProgressFill.fillAmount = (float)prepHitsDone / Mathf.Max(1, prepHitsRequired);
                }
                else
                {
                    prepStepProgressFill.fillAmount = 1f;
                }
            }

            if (prepBoardStatusText != null && CurrentDish != null)
            {
                prepBoardStatusText.text = currentStep switch
                {
                    KitchenSubStep.SelectIngredients => $"Sangkap: {addedIngredientsForDish.Count}/{CurrentDish.requiredIngredients.Count} Added",
                    KitchenSubStep.ChopWithSafety => $"Hiwain (Chop) — {prepHitsDone}/{prepHitsRequired} (Watch Knife Safety!)",
                    KitchenSubStep.MixIngredients => $"Haluin (Mix) — {prepHitsDone}/{prepHitsRequired}",
                    _ => $"Prepped {CurrentDish.dishName} ✓"
                };
            }
        }

        private void RefreshStovePanel()
        {
            KarinderyaRecipeEntry dish = CurrentDish;
            KarinderyaCookware activeWare = dish != null ? dish.requiredCookware : pendingDirtyWare;
            bool dirty = IsCookwareDirty(activeWare);

            if (stoveCookwareImage != null)
            {
                bool isCooked = currentStep == KitchenSubStep.TransferToDisplay;
                Sprite spr;
                if (isStoveOnFire)
                {
                    spr = activeWare == KarinderyaCookware.Kawali
                        ? (overcookedPanSprite != null ? overcookedPanSprite : cookedPanSprite)
                        : (overcookedPotSprite != null ? overcookedPotSprite : cookedPotSprite);
                }
                else
                {
                    spr = activeWare == KarinderyaCookware.Kawali
                        ? (isCooked ? cookedPanSprite : cleanPanSprite)
                        : (isCooked ? cookedPotSprite : cleanPotSprite);
                }
                if (spr != null) stoveCookwareImage.sprite = spr;
                stoveCookwareImage.color = dirty ? new Color(0.55f, 0.44f, 0.36f, 1f) : Color.white;
            }

            if (stoveDirtyBadge != null) stoveDirtyBadge.SetActive(dirty);
            if (lowerHeatSafetyButton != null && currentStep != KitchenSubStep.CookingOnStove) lowerHeatSafetyButton.gameObject.SetActive(false);
            if (fireExtinguisherButton != null && !isStoveOnFire) fireExtinguisherButton.gameObject.SetActive(false);
            if (stoveFireOverlay != null && !isStoveOnFire) stoveFireOverlay.SetActive(false);

            bool showSendToSink = currentStep == KitchenSubStep.WashDirtyCookware && (dishwashingSink == null || !dishwashingSink.HasDirtyCookware);
            if (sendToSinkButton != null) sendToSinkButton.gameObject.SetActive(showSendToSink);

            bool canCookOrTransfer = currentStep == KitchenSubStep.ReadyToCook || currentStep == KitchenSubStep.TransferToDisplay;
            if (startCookButton != null) startCookButton.interactable = canCookOrTransfer;

            if (startCookButtonLabel != null)
            {
                if (currentStep == KitchenSubStep.ReadyToCook && dish != null)
                {
                    startCookButtonLabel.text = CurrentDishNeedsCookedKanin
                        ? "Need Kanin (Rice Cooker)"
                        : $"Lutuin ({dish.GetMethodLabel()})";
                }
                else if (currentStep == KitchenSubStep.TransferToDisplay)
                {
                    startCookButtonLabel.text = "Ilagay sa Bandehado ✓";
                }
                else if (currentStep == KitchenSubStep.CookingOnStove)
                {
                    startCookButtonLabel.text = "Niluluto...";
                }
                else if (currentStep == KitchenSubStep.WashDirtyCookware)
                {
                    startCookButtonLabel.text = "MARUMI — Wash First!";
                }
                else
                {
                    startCookButtonLabel.text = "Finish Prep First";
                }
            }

            if (stoveStatusText != null)
            {
                if (currentStep == KitchenSubStep.WashDirtyCookware)
                {
                    string wareName = pendingDirtyWare == KarinderyaCookware.Kawali ? "Kawali" : "Kaldero";
                    stoveStatusText.text = dishwashingSink != null && dishwashingSink.HasDirtyCookware
                        ? $"<color=#38BDF8>Scrub the {wareName} at the Sink (Lababo)!</color>"
                        : $"<color=#FBBF24>{wareName} is dirty! Send it to the Sink to wash.</color>";
                }
                else if (currentStep == KitchenSubStep.TransferToDisplay && dish != null)
                {
                    stoveStatusText.text = $"<color=#4ADE80>{dish.dishName} is cooked! Transfer to Display Tray.</color>";
                }
                else if (currentStep == KitchenSubStep.ReadyToCook && dish != null)
                {
                    stoveStatusText.text = $"Ready to cook in clean {dish.GetCookwareFilipinoLabel()}!";
                }
                else if (currentStep != KitchenSubStep.CookingOnStove)
                {
                    stoveStatusText.text = "Stove Idle — Prep ingredients on the board first.";
                }
            }

            if (stoveCookProgressFill != null && currentStep != KitchenSubStep.CookingOnStove && currentStep != KitchenSubStep.TransferToDisplay)
            {
                stoveCookProgressFill.fillAmount = 0f;
            }
            if (stoveHeatBarFill != null && currentStep != KitchenSubStep.CookingOnStove)
            {
                stoveHeatBarFill.fillAmount = 0f;
            }
        }

        private void UpdateCursorVisual()
        {
            if (prepTimingTrack == null || prepCursorRect == null) return;
            float trackW = prepTimingTrack.rectTransform.rect.width;
            if (trackW <= 1f) trackW = 460f;
            float x = Mathf.Lerp(-trackW * 0.48f, trackW * 0.48f, cursorPos);
            prepCursorRect.anchoredPosition = new Vector2(x, 0f);
        }

        private void HidePrepAnimators()
        {
            if (chopAnimator != null) chopAnimator.StopAndHide();
            if (mixAnimator != null) mixAnimator.StopAndHide();
            if (stoveFireAnimator != null) stoveFireAnimator.StopAndHide();
            if (stoveFoamAnimator != null) stoveFoamAnimator.StopAndHide();
            if (stoveFireOverlay != null) stoveFireOverlay.SetActive(false);
        }

        #endregion
    }
}
