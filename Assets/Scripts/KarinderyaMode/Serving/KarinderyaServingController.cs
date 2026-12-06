using System;
using System.Collections.Generic;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    [Serializable]
    public class KarinderyaDisplayTraySlotUI
    {
        public Button scoopButton;
        public Image background;
        public Image dishBadgeImage;
        public TMP_Text dishNameText;
        public TMP_Text scoopHintText;
    }

    [Serializable]
    public class KarinderyaCustomerPortraitEntry
    {
        public string sukiName;
        public Sprite portrait;
    }

    /// <summary>
    /// Phase 2 — Serving Mode (3-Minute Timer, Diner Dash-inspired):
    /// - Warm Food Display Trays pre-stocked with ONLY the shift's cooked authentic Karinderya dishes
    /// - Drink Dispenser featuring the new Kape (Coffee) item exclusively in Serving Mode (featured in Almusal!)
    /// - Plates (Plato) + Serving Tray assembly station for smooth order delivery
    /// </summary>
    [DisallowMultipleComponent]
    public class KarinderyaServingController : MonoBehaviour
    {
        [Header("Customer Seats & Portraits")]
        [SerializeField] private KarinderyaCustomerSeat[] customerSeats;
        [SerializeField] private List<KarinderyaCustomerPortraitEntry> sukiRoster = new List<KarinderyaCustomerPortraitEntry>();

        [Header("Warm Food Display Trays (Bandehado)")]
        [SerializeField] private KarinderyaDisplayTraySlotUI[] displayTraySlots;

        [Header("Serving-Only Drink Dispenser (Includes Kape / Coffee!)")]
        [SerializeField] private Button kapeDispenserButton;
        [SerializeField] private GameObject kapeFeaturedBadge;
        [SerializeField] private Button kalamansiDispenserButton;
        [SerializeField] private Button berryDispenserButton;
        [SerializeField] private GameObject kapeIdleVisual;
        [SerializeField] private GameObject kalamansiIdleVisual;
        [SerializeField] private GameObject berryIdleVisual;
        [SerializeField] private UISpriteSheetAnimator kapePourAnimator;
        [SerializeField] private UISpriteSheetAnimator kalamansiPourAnimator;
        [SerializeField] private UISpriteSheetAnimator berryPourAnimator;
        [SerializeField] private Image drinkPourProgressFill;
        [SerializeField] private TMP_Text drinkPourStatusText;

        [Header("Plates & Serving Tray Assembly")]
        [SerializeField] private ServingTrayAssemblyStation servingTrayAssembly;
        [SerializeField] private TMP_Text servingGuideBannerText;
        [SerializeField] private TMP_Text servingStatsText;

        public const int ServingDishQuota = 24;
        private const int ComboBonusPoints = 120;

        private KarinderyaShift activeShift = KarinderyaShift.Almusal;
        private readonly List<KarinderyaRecipeEntry> availableDishes = new List<KarinderyaRecipeEntry>();
        private bool isRunning;
        private bool quotaReachedFired;
        private float spawnTimer;
        private float spawnInterval = 5.4f;
        private int totalSpawned;

        // Animated drink pour state (sped up by Quick-Pour Dispenser upgrade!)
        private bool isPouringDrink;
        private KarinderyaDrinkId pouringDrinkId = KarinderyaDrinkId.None;
        private float pourElapsed;
        private float pourDuration = 1.15f;

        public int CustomersServed { get; private set; }
        public int CustomersLost { get; private set; }
        public int DishesServedCount { get; private set; }
        public int DishQuotaTarget => ServingDishQuota;
        public int DrinksServedCount { get; private set; }
        public int WastedItemsCount { get; private set; }
        public int CombosCompletedCount { get; private set; }
        public int CurrentStreak { get; private set; }
        public int HighestComboStreak { get; private set; } = 1;
        public int ServingScore { get; private set; }
        public float AverageSatisfaction => satisfactionSamples.Count > 0 ? totalSatisfaction / satisfactionSamples.Count : 0f;
        public bool IsPausedForTutorial { get; set; }
        public bool IsPouringDrink => isPouringDrink;
        public ServingTrayAssemblyStation TrayAssembly => servingTrayAssembly;

        public event Action OnAnyCustomerServed;
        public event Action OnDishQuotaReached;

        public KarinderyaCustomerSeat GetFirstOccupiedSeat()
        {
            if (customerSeats == null) return null;
            for (int i = 0; i < customerSeats.Length; i++)
            {
                if (customerSeats[i] != null && customerSeats[i].IsOccupied) return customerSeats[i];
            }
            return null;
        }

        public RectTransform GetDisplayTrayRectForRecipe(string recipeId)
        {
            if (displayTraySlots == null || string.IsNullOrEmpty(recipeId)) return null;
            for (int i = 0; i < availableDishes.Count && i < displayTraySlots.Length; i++)
            {
                if (availableDishes[i] != null && availableDishes[i].recipeId == recipeId)
                {
                    return displayTraySlots[i]?.scoopButton != null ? displayTraySlots[i].scoopButton.transform as RectTransform : null;
                }
            }
            return null;
        }

        public RectTransform GetDrinkButtonRect(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => kapeDispenserButton != null ? kapeDispenserButton.transform as RectTransform : null,
                KarinderyaDrinkId.Kalamansi => kalamansiDispenserButton != null ? kalamansiDispenserButton.transform as RectTransform : null,
                KarinderyaDrinkId.Berry => berryDispenserButton != null ? berryDispenserButton.transform as RectTransform : null,
                _ => null
            };
        }

        private readonly List<float> satisfactionSamples = new List<float>();
        private float totalSatisfaction;

        private void Awake()
        {
            if (kapeDispenserButton != null) kapeDispenserButton.onClick.AddListener(() => HandleDrinkButton(KarinderyaDrinkId.Kape));
            if (kalamansiDispenserButton != null) kalamansiDispenserButton.onClick.AddListener(() => HandleDrinkButton(KarinderyaDrinkId.Kalamansi));
            if (berryDispenserButton != null) berryDispenserButton.onClick.AddListener(() => HandleDrinkButton(KarinderyaDrinkId.Berry));

            if (displayTraySlots != null)
            {
                for (int i = 0; i < displayTraySlots.Length; i++)
                {
                    int captured = i;
                    if (displayTraySlots[i] != null && displayTraySlots[i].scoopButton != null)
                    {
                        displayTraySlots[i].scoopButton.onClick.AddListener(() => HandleDisplayTrayClicked(captured));
                    }
                }
            }

            if (customerSeats != null)
            {
                for (int i = 0; i < customerSeats.Length; i++)
                {
                    KarinderyaCustomerSeat seat = customerSeats[i];
                    if (seat == null) continue;
                    seat.OnOrderServed += HandleCustomerServed;
                    seat.OnHospitalityDrinkServed += HandleHospitalityDrinkServed;
                    seat.OnCustomerExpired += HandleCustomerExpired;
                    seat.OnSeatClicked += HandleCustomerSeatClicked;
                }
            }

            if (servingTrayAssembly != null)
            {
                servingTrayAssembly.OnTrayContentsChanged += RefreshCustomerMatchHighlights;
                servingTrayAssembly.OnTrayDiscardedWithItems += HandleTrayDiscarded;
            }
        }

        private void OnDestroy()
        {
            if (customerSeats != null)
            {
                for (int i = 0; i < customerSeats.Length; i++)
                {
                    KarinderyaCustomerSeat seat = customerSeats[i];
                    if (seat == null) continue;
                    seat.OnOrderServed -= HandleCustomerServed;
                    seat.OnHospitalityDrinkServed -= HandleHospitalityDrinkServed;
                    seat.OnCustomerExpired -= HandleCustomerExpired;
                    seat.OnSeatClicked -= HandleCustomerSeatClicked;
                }
            }

            if (servingTrayAssembly != null)
            {
                servingTrayAssembly.OnTrayContentsChanged -= RefreshCustomerMatchHighlights;
                servingTrayAssembly.OnTrayDiscardedWithItems -= HandleTrayDiscarded;
            }
        }

        public void BeginServingPhase(KarinderyaShift shift, List<KarinderyaRecipeEntry> cookedShiftDishes)
        {
            activeShift = shift;
            availableDishes.Clear();
            if (cookedShiftDishes != null) availableDishes.AddRange(cookedShiftDishes);

            CustomersServed = 0;
            CustomersLost = 0;
            DishesServedCount = 0;
            DrinksServedCount = 0;
            WastedItemsCount = 0;
            CombosCompletedCount = 0;
            CurrentStreak = 0;
            HighestComboStreak = 1;
            ServingScore = 0;
            totalSatisfaction = 0f;
            satisfactionSamples.Clear();
            totalSpawned = 0;
            quotaReachedFired = false;
            StopDrinkPourVisuals();

            spawnInterval = shift switch
            {
                KarinderyaShift.Almusal => 5.8f,
                KarinderyaShift.Tanghalian => 5.2f,
                _ => 4.8f
            };
            spawnTimer = 1.0f;
            isRunning = true;

            servingTrayAssembly?.ClearTraySilent();

            if (customerSeats != null)
            {
                for (int i = 0; i < customerSeats.Length; i++)
                {
                    customerSeats[i]?.InitializeEmpty();
                }
            }

            PopulateDisplayTrays();
            ConfigureDrinkDispenserForShift();
            RefreshStatsUI();

            if (servingGuideBannerText != null)
            {
                servingGuideBannerText.text = shift == KarinderyaShift.Almusal
                    ? $"SERVING QUOTA (0/{ServingDishQuota} Dishes): Scoop Ulam + Pour Kape -> Serve 24 dishes before 3:00!"
                    : $"SERVING QUOTA (0/{ServingDishQuota} Dishes): Assemble Plato + Ulam + Drink & serve 24 dishes to win early!";
            }

            // Spawn first two customers promptly for lively Diner Dash pacing toward the 24-dish quota
            TrySpawnCustomer();
            if (!IsPausedForTutorial) TrySpawnCustomer();
        }

        public void StopServingPhase()
        {
            isRunning = false;
            StopDrinkPourVisuals();
        }

        private void Update()
        {
            if (!isRunning || Time.timeScale <= 0f) return;

            float dt = Time.deltaTime;
            TickDrinkPour(dt);

            if (!IsPausedForTutorial)
            {
                int occupied = 0;
                if (customerSeats != null)
                {
                    for (int i = 0; i < customerSeats.Length; i++)
                    {
                        KarinderyaCustomerSeat seat = customerSeats[i];
                        if (seat == null) continue;
                        if (seat.IsOccupied)
                        {
                            occupied++;
                            seat.TickPatience(dt);
                        }
                    }
                }

                if (occupied < 2 && spawnTimer > 1.35f)
                {
                    spawnTimer = 1.35f;
                }

                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    TrySpawnCustomer();
                    spawnTimer = spawnInterval;
                }
            }

            RefreshCustomerMatchHighlights();
        }

        private void PopulateDisplayTrays()
        {
            if (displayTraySlots == null) return;
            for (int i = 0; i < displayTraySlots.Length; i++)
            {
                KarinderyaDisplayTraySlotUI slot = displayTraySlots[i];
                if (slot == null || slot.scoopButton == null) continue;

                bool hasDish = i < availableDishes.Count;
                slot.scoopButton.gameObject.SetActive(hasDish);
                if (!hasDish) continue;

                KarinderyaRecipeEntry dish = availableDishes[i];
                if (slot.dishNameText != null) slot.dishNameText.text = dish.dishName;
                if (slot.scoopHintText != null) slot.scoopHintText.text = "Tap to Scoop";
                if (slot.dishBadgeImage != null)
                {
                    if (dish.dishIcon != null)
                    {
                        slot.dishBadgeImage.sprite = dish.dishIcon;
                        slot.dishBadgeImage.color = Color.white;
                        slot.dishBadgeImage.preserveAspect = true;
                    }
                    else
                    {
                        slot.dishBadgeImage.color = dish.dishAccentColor;
                    }
                }
            }
        }

        private void ConfigureDrinkDispenserForShift()
        {
            // Keep all 3 beverage dispenser appliances visible & interactive on the counter
            // so the Coffee Machine + Twin Juice Dispenser look complete across all shifts.
            if (kapeDispenserButton != null) kapeDispenserButton.gameObject.SetActive(true);
            if (kapeFeaturedBadge != null) kapeFeaturedBadge.SetActive(activeShift == KarinderyaShift.Almusal);
            if (kalamansiDispenserButton != null) kalamansiDispenserButton.gameObject.SetActive(true);
            if (berryDispenserButton != null) berryDispenserButton.gameObject.SetActive(true);
        }

        private void HandleDisplayTrayClicked(int slotIndex)
        {
            if (!isRunning || servingTrayAssembly == null) return;
            if (slotIndex < 0 || slotIndex >= availableDishes.Count) return;

            if (servingTrayAssembly.TryAddDishToPlate(availableDishes[slotIndex]))
            {
                if (displayTraySlots != null && slotIndex < displayTraySlots.Length && displayTraySlots[slotIndex]?.scoopButton != null)
                {
                    Transform btnTf = displayTraySlots[slotIndex].scoopButton.transform;
                    KarinderyaUIJuice.PunchScale(this, btnTf, 0.14f, 0.20f);
                    KarinderyaUIJuice.SpawnFloatingFeedback(this, btnTf, $"+{availableDishes[slotIndex].dishName}!", new Color(0.99f, 0.88f, 0.36f, 1f), 24f);
                }
            }
        }

        private void HandleDrinkButton(KarinderyaDrinkId drink)
        {
            if (!isRunning || servingTrayAssembly == null) return;
            if (!servingTrayAssembly.CanAddDrink)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (servingGuideBannerText != null)
                {
                    servingGuideBannerText.text = "<color=#FBBF24>Tray drink slot full! Serve a customer or tap Clear Tray.</color>";
                }
                return;
            }
            if (isPouringDrink) return;

            pourDuration = GameProgressionManager.HasInstance
                ? GameProgressionManager.Instance.GetDrinkPourDurationSeconds()
                : 1.15f;
            isPouringDrink = true;
            pouringDrinkId = drink;
            pourElapsed = 0f;
            GameAudioManager.Instance?.PlayDrink();

            GameObject idleVis = GetIdleVisual(drink);
            if (idleVis != null) idleVis.SetActive(false);

            UISpriteSheetAnimator anim = GetPourAnimator(drink);
            if (anim != null)
            {
                anim.gameObject.SetActive(true);
                anim.PlayLoop();
            }
            if (drinkPourStatusText != null)
            {
                drinkPourStatusText.text = $"Pouring {KarinderyaRecipeCatalog.GetDrinkDisplayName(drink)}...";
            }
        }

        private void TickDrinkPour(float dt)
        {
            if (!isPouringDrink) return;

            pourElapsed += dt;
            float ratio = Mathf.Clamp01(pourElapsed / Mathf.Max(0.15f, pourDuration));
            if (drinkPourProgressFill != null) drinkPourProgressFill.fillAmount = ratio;

            if (pourElapsed >= pourDuration)
            {
                KarinderyaDrinkId finishedDrink = pouringDrinkId;
                StopDrinkPourVisuals();
                if (servingTrayAssembly != null && servingTrayAssembly.TryAddDrinkToTray(finishedDrink))
                {
                    RectTransform btnRect = GetDrinkButtonRect(finishedDrink);
                    if (btnRect != null)
                    {
                        KarinderyaUIJuice.PunchScale(this, btnRect, 0.14f, 0.20f);
                        KarinderyaUIJuice.SpawnFloatingFeedback(this, btnRect, $"+{KarinderyaRecipeCatalog.GetDrinkDisplayName(finishedDrink)}!", new Color(0.42f, 0.90f, 1f, 1f), 24f);
                    }
                }
            }
        }

        private void StopDrinkPourVisuals()
        {
            isPouringDrink = false;
            pouringDrinkId = KarinderyaDrinkId.None;
            pourElapsed = 0f;
            if (kapePourAnimator != null) kapePourAnimator.StopAndHide();
            if (kalamansiPourAnimator != null) kalamansiPourAnimator.StopAndHide();
            if (berryPourAnimator != null) berryPourAnimator.StopAndHide();
            if (kapeIdleVisual != null) kapeIdleVisual.SetActive(true);
            if (kalamansiIdleVisual != null) kalamansiIdleVisual.SetActive(true);
            if (berryIdleVisual != null) berryIdleVisual.SetActive(true);
            if (drinkPourProgressFill != null) drinkPourProgressFill.fillAmount = 0f;
            if (drinkPourStatusText != null)
            {
                bool fastPour = GameProgressionManager.HasInstance && GameProgressionManager.Instance.IsKarinderyaUpgradeUnlocked(KarinderyaUpgradeId.FastDrinkPour);
                drinkPourStatusText.text = fastPour ? "<color=#4ADE80>Turbo Pour Ready (0.35s)</color>" : "Tap a Dispenser to Pour";
            }
        }

        private GameObject GetIdleVisual(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => kapeIdleVisual,
                KarinderyaDrinkId.Kalamansi => kalamansiIdleVisual,
                KarinderyaDrinkId.Berry => berryIdleVisual,
                _ => null
            };
        }

        private UISpriteSheetAnimator GetPourAnimator(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => kapePourAnimator,
                KarinderyaDrinkId.Kalamansi => kalamansiPourAnimator,
                KarinderyaDrinkId.Berry => berryPourAnimator,
                _ => null
            };
        }

        private void HandleTrayDiscarded(int discardedItems)
        {
            if (!isRunning || discardedItems <= 0) return;
            WastedItemsCount += discardedItems;
            RefreshStatsUI();
        }

        private void HandleCustomerSeatClicked(KarinderyaCustomerSeat seat)
        {
            if (!isRunning || seat == null || servingTrayAssembly == null) return;
            if (!servingTrayAssembly.HasAnyItem) return;

            if (!seat.TryServeFromTray(servingTrayAssembly) && servingGuideBannerText != null)
            {
                servingGuideBannerText.text = "<color=#FBBF24>Order mismatch! Check the customer's exact dish + drink, or tap Clear Tray.</color>";
            }
        }

        private void HandleCustomerServed(KarinderyaCustomerSeat seat, int points, float satisfaction, bool isComboOrder, int dishesCount, bool hadDrink)
        {
            CustomersServed++;
            DishesServedCount += Mathf.Max(1, dishesCount);
            if (hadDrink) DrinksServedCount++;

            CurrentStreak++;
            if (CurrentStreak > HighestComboStreak) HighestComboStreak = CurrentStreak;

            int streakBonus = CurrentStreak > 1 ? Mathf.Min((CurrentStreak - 1) * 15, 75) : 0;
            int comboBonus = isComboOrder ? ComboBonusPoints : 0;
            if (isComboOrder) CombosCompletedCount++;

            int awardedTotal = points + streakBonus + comboBonus;
            ServingScore += awardedTotal;
            satisfactionSamples.Add(satisfaction);
            totalSatisfaction += satisfaction;
            RefreshStatsUI();

            if (isComboOrder || CurrentStreak >= 2)
            {
                GameAudioManager.Instance?.PlayComboStreak();
            }
            else
            {
                GameAudioManager.Instance?.PlaySatisfied();
            }

            if (servingGuideBannerText != null)
            {
                string bonusTag = isComboOrder
                    ? $" (+{ComboBonusPoints} Combo | Streak x{CurrentStreak})"
                    : (CurrentStreak >= 2 ? $" (Streak x{CurrentStreak} +{streakBonus})" : string.Empty);
                servingGuideBannerText.text = $"<color=#4ADE80>Salamat po! Quota {Mathf.Min(DishesServedCount, ServingDishQuota)}/{ServingDishQuota} Dishes (+{awardedTotal} pts){bonusTag}</color>";
            }

            if (seat != null)
            {
                string popMsg = CurrentStreak >= 2
                    ? $"Salamat! +{awardedTotal} (x{CurrentStreak})"
                    : $"Salamat! +{awardedTotal} pts";
                KarinderyaUIJuice.SpawnFloatingFeedback(this, seat.transform, popMsg, new Color(0.32f, 0.96f, 0.56f, 1f), 32f, 92f, 1.05f);
            }

            OnAnyCustomerServed?.Invoke();

            // 24-Dish Quota Immediate Victory Trigger!
            if (DishesServedCount >= ServingDishQuota && !quotaReachedFired)
            {
                quotaReachedFired = true;
                OnDishQuotaReached?.Invoke();
            }
        }

        private void HandleHospitalityDrinkServed(KarinderyaCustomerSeat seat, int points, float satisfaction)
        {
            DrinksServedCount++;
            ServingScore += points;
            satisfactionSamples.Add(satisfaction);
            totalSatisfaction += satisfaction;
            RefreshStatsUI();

            if (servingGuideBannerText != null)
            {
                servingGuideBannerText.text = $"<color=#38BDF8>Hospitality Drink! Suki #{seat.SeatIndex} patience restored & paused (+{points} pts)!</color>";
            }
            if (seat != null)
            {
                KarinderyaUIJuice.SpawnFloatingFeedback(this, seat.transform, $"Hospitality! +{points}", new Color(0.36f, 0.88f, 1f, 1f), 28f);
            }
        }

        private void HandleCustomerExpired(KarinderyaCustomerSeat seat)
        {
            CustomersLost++;
            CurrentStreak = 0;
            satisfactionSamples.Add(0f);
            RefreshStatsUI();

            if (servingGuideBannerText != null)
            {
                servingGuideBannerText.text = $"<color=#EF4444>Customer #{seat.SeatIndex} ran out of patience! Streak reset — keep serving!</color>";
            }
        }

        private void TrySpawnCustomer()
        {
            if (customerSeats == null || availableDishes.Count == 0) return;

            var freeSeats = new List<KarinderyaCustomerSeat>();
            for (int i = 0; i < customerSeats.Length; i++)
            {
                if (customerSeats[i] != null && !customerSeats[i].IsOccupied)
                {
                    freeSeats.Add(customerSeats[i]);
                }
            }
            if (freeSeats.Count == 0) return;

            KarinderyaCustomerSeat target = freeSeats[UnityEngine.Random.Range(0, freeSeats.Count)];
            var orderDishes = BuildShiftCustomerDishes();
            KarinderyaDrinkId orderDrink = RollShiftDrink(orderDishes.Count == 0);

            string sukiName = $"Suki #{totalSpawned + 1}";
            Sprite portrait = null;
            if (sukiRoster != null && sukiRoster.Count > 0)
            {
                KarinderyaCustomerPortraitEntry entry = sukiRoster[totalSpawned % sukiRoster.Count];
                if (entry != null)
                {
                    sukiName = entry.sukiName;
                    portrait = entry.portrait;
                }
            }
            totalSpawned++;

            float patience = activeShift switch
            {
                KarinderyaShift.Almusal => 78f,
                KarinderyaShift.Tanghalian => 70f,
                _ => 65f
            };
            if (orderDishes.Count >= 2) patience += 8f;
            float patienceMult = GameProgressionManager.HasInstance
                ? GameProgressionManager.Instance.GetCustomerPatienceMultiplier()
                : 1f;
            patience *= patienceMult;

            target.AssignOrder(sukiName, portrait, orderDishes, orderDrink, patience);
            RefreshCustomerMatchHighlights();
        }

        private List<KarinderyaRecipeEntry> BuildShiftCustomerDishes()
        {
            var result = new List<KarinderyaRecipeEntry>();
            if (availableDishes.Count == 0) return result;

            var riceOptions = availableDishes.FindAll(d =>
                d != null && (d.dishName.Equals("Kanin", StringComparison.OrdinalIgnoreCase) ||
                              d.dishName.Equals("Sinangag", StringComparison.OrdinalIgnoreCase)));
            var ulamOptions = availableDishes.FindAll(d =>
                d != null && !d.dishName.Equals("Kanin", StringComparison.OrdinalIgnoreCase) &&
                             !d.dishName.Equals("Sinangag", StringComparison.OrdinalIgnoreCase));

            // 64% chance of a classic Filipino 2-dish Karinderya plate combo: Rice (Kanin OR Sinangag) + Ulam!
            if (riceOptions.Count > 0 && ulamOptions.Count > 0 && UnityEngine.Random.value < 0.64f)
            {
                KarinderyaRecipeEntry chosenRice = riceOptions[UnityEngine.Random.Range(0, riceOptions.Count)];
                KarinderyaRecipeEntry chosenUlam = ulamOptions[UnityEngine.Random.Range(0, ulamOptions.Count)];
                result.Add(chosenRice);
                result.Add(chosenUlam);
                return result;
            }

            // Otherwise single-dish order (including solo Plain Kanin, solo Sinangag, or solo Ulam for variety!)
            KarinderyaRecipeEntry primary = availableDishes[UnityEngine.Random.Range(0, availableDishes.Count)];
            result.Add(primary);
            return result;
        }

        private KarinderyaDrinkId RollShiftDrink(bool forceDrink)
        {
            if (activeShift == KarinderyaShift.Almusal)
            {
                // Kape (Coffee) is the signature Breakfast drink!
                if (forceDrink || UnityEngine.Random.value < 0.68f)
                {
                    return UnityEngine.Random.value < 0.78f ? KarinderyaDrinkId.Kape : KarinderyaDrinkId.Kalamansi;
                }
                return KarinderyaDrinkId.None;
            }

            if (activeShift == KarinderyaShift.Tanghalian)
            {
                if (!forceDrink && UnityEngine.Random.value > 0.55f) return KarinderyaDrinkId.None;
                float r = UnityEngine.Random.value;
                if (r < 0.45f) return KarinderyaDrinkId.Kalamansi;
                if (r < 0.80f) return KarinderyaDrinkId.Berry;
                return KarinderyaDrinkId.Kape;
            }

            // Hapunan (Dinner)
            if (!forceDrink && UnityEngine.Random.value > 0.42f) return KarinderyaDrinkId.None;
            return UnityEngine.Random.value < 0.55f ? KarinderyaDrinkId.Kalamansi : KarinderyaDrinkId.Kape;
        }

        private void RefreshCustomerMatchHighlights()
        {
            if (customerSeats == null) return;
            for (int i = 0; i < customerSeats.Length; i++)
            {
                if (customerSeats[i] != null)
                {
                    customerSeats[i].UpdateTrayCheckmarks(servingTrayAssembly);
                    bool highlight = customerSeats[i].DoesTrayMatchOrder(servingTrayAssembly) ||
                                     customerSeats[i].CanAcceptHospitalityDrink(servingTrayAssembly);
                    customerSeats[i].SetMatchHighlight(highlight);
                }
            }
        }

        private void RefreshStatsUI()
        {
            if (servingStatsText != null)
            {
                string streakTxt = CurrentStreak > 1 ? $"Streak x{CurrentStreak}" : "Streak x1";
                servingStatsText.text = $"Quota: <color=#FDE047>{Mathf.Min(DishesServedCount, ServingDishQuota)}/{ServingDishQuota}</color> Dishes  |  Served: {CustomersServed}  |  {streakTxt}  |  Score: {ServingScore:N0}";
            }
        }
    }
}
