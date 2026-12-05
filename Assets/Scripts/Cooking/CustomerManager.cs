using System;
using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem
{
    [Serializable]
    public class CustomerCharacterEntry
    {
        public string characterName;
        public Sprite portraitSprite;
    }

    /// <summary>
    /// Manages spawning customers into the 3 CustomerSlotUIs with randomized orders
    /// (MealOnly, DrinkOnly, MealAndDrink), applies Hospitality upgrade bonuses,
    /// and scales spawn/patience pressure dynamically across Days 1-3 and Endless Mode.
    /// </summary>
    public class CustomerManager : MonoBehaviour
    {
        public static CustomerManager Instance { get; private set; }

        [Header("Customer Slots")]
        [SerializeField] private List<CustomerSlotUI> customerSlots = new List<CustomerSlotUI>();

        [Header("2D Customer Characters")]
        [SerializeField] private List<CustomerCharacterEntry> characterRoster = new List<CustomerCharacterEntry>();

        [Header("Spawning")]
        [SerializeField] private float initialSpawnDelay = 1.0f;
        [SerializeField] private float spawnInterval = 6.5f;
        [SerializeField] private float basePatienceSeconds = 58f;

        private static readonly Color[] CustomerPalette =
        {
            new Color(0.84f, 0.62f, 0.51f, 1f),
            new Color(0.56f, 0.72f, 0.84f, 1f),
            new Color(0.68f, 0.80f, 0.58f, 1f),
            new Color(0.85f, 0.76f, 0.52f, 1f),
            new Color(0.76f, 0.60f, 0.78f, 1f)
        };

        private float spawnTimer;
        private int totalSpawned;
        private bool spawningEnabled = true;
        private bool slotsInitialized;
        private float mealOnlyChance = 0.45f;
        private float drinkOnlyChance = 0.25f;
        private float hospitalityPatienceMult = 1f;
        private int activeRecipeUnlockDay = 1;
        private TimeOfDay? activeTimeOfDayShift;
        private bool allowDrinkOrders = true;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (LevelGameManager.Instance != null)
            {
                LevelGameManager.Instance.onLevelEnded += HandleLevelEnded;
            }
        }

        private void OnDisable()
        {
            if (LevelGameManager.Instance != null)
            {
                LevelGameManager.Instance.onLevelEnded -= HandleLevelEnded;
            }
        }

        private void Start()
        {
            InitializeSlotsIfNeeded();
            spawnTimer = initialSpawnDelay;
        }

        private void InitializeSlotsIfNeeded()
        {
            if (slotsInitialized) return;
            slotsInitialized = true;
            for (int i = 0; i < customerSlots.Count; i++)
            {
                if (customerSlots[i] != null) customerSlots[i].InitializeEmpty();
            }
        }

        public void ResumeAfterTutorial()
        {
            // Give new students a calm moment after finishing the guided tutorial before Customer 2 arrives
            spawnTimer = 2.5f;
        }

        public void ConfigureForSession(GameMode mode, int day, SaveData save)
        {
            activeTimeOfDayShift = null;
            allowDrinkOrders = true;
            RecipeDatabase.ActiveTimeOfDayShift = null;
            hospitalityPatienceMult = ProgressionConfig.GetCustomerPatienceMultiplier(save);

            if (mode == GameMode.Endless)
            {
                activeRecipeUnlockDay = 3;
                initialSpawnDelay = 0.8f;
                UpdateEndlessDifficulty(0);
            }
            else
            {
                activeRecipeUnlockDay = Mathf.Clamp(day, 1, 3);
                DayShiftConfig cfg = ProgressionConfig.GetDayConfig(day);
                initialSpawnDelay = cfg.initialSpawnDelay;
                spawnInterval = cfg.spawnInterval;
                basePatienceSeconds = cfg.basePatienceSeconds * hospitalityPatienceMult;
                mealOnlyChance = cfg.mealOnlyWeight;
                drinkOnlyChance = cfg.drinkOnlyWeight;
            }

            spawnTimer = initialSpawnDelay;
        }

        /// <summary>
        /// Non-destructive Time-of-Day shift injection: restricts customer orders strictly
        /// to the active shift's 4 prepared items (Breakfast, Lunch, or Dinner).
        /// </summary>
        public void ConfigureForShift(TimeOfDay shift, SaveData save)
        {
            activeTimeOfDayShift = shift;
            RecipeDatabase.ActiveTimeOfDayShift = shift;
            hospitalityPatienceMult = ProgressionConfig.GetCustomerPatienceMultiplier(save);

            TimeOfDayShiftDefinition def = GameProgressionManager.EnsureCreated()?.GetShiftDefinition(shift);
            if (def != null)
            {
                activeRecipeUnlockDay = Mathf.Clamp(def.pantryTier, 1, 3);
                initialSpawnDelay = def.initialSpawnDelay;
                spawnInterval = def.spawnInterval;
                basePatienceSeconds = def.basePatienceSeconds * hospitalityPatienceMult;
                allowDrinkOrders = def.allowDrinkOrders;
                mealOnlyChance = def.allowDrinkOrders ? def.mealOnlyWeight : 1f;
                drinkOnlyChance = def.allowDrinkOrders ? def.drinkOnlyWeight : 0f;
            }
            else
            {
                activeRecipeUnlockDay = Mathf.Clamp((int)shift + 1, 1, 3);
                DayShiftConfig fallback = ProgressionConfig.GetDayConfig(activeRecipeUnlockDay);
                initialSpawnDelay = fallback.initialSpawnDelay;
                spawnInterval = fallback.spawnInterval;
                basePatienceSeconds = fallback.basePatienceSeconds * hospitalityPatienceMult;
                allowDrinkOrders = shift != TimeOfDay.Dinner;
                mealOnlyChance = allowDrinkOrders ? fallback.mealOnlyWeight : 1f;
                drinkOnlyChance = allowDrinkOrders ? fallback.drinkOnlyWeight : 0f;
            }

            spawnTimer = initialSpawnDelay;
        }

        public void RefreshEndlessHospitalityBonus(int rushTier)
        {
            hospitalityPatienceMult = ProgressionConfig.GetCustomerPatienceMultiplier(SaveSystem.Current);
            float baseSeconds = ProgressionConfig.GetEndlessBasePatience(rushTier);
            basePatienceSeconds = baseSeconds * hospitalityPatienceMult;
        }

        public void UpdateEndlessDifficulty(int rushTier)
        {
            spawnInterval = ProgressionConfig.GetEndlessSpawnInterval(rushTier);
            float baseSeconds = ProgressionConfig.GetEndlessBasePatience(rushTier);
            basePatienceSeconds = baseSeconds * hospitalityPatienceMult;
            ProgressionConfig.GetEndlessOrderWeights(rushTier, out mealOnlyChance, out drinkOnlyChance);

            spawnTimer = Mathf.Min(spawnTimer, spawnInterval * 0.6f);
        }

        private void Update()
        {
            if (!spawningEnabled) return;
            if (LevelGameManager.Instance != null &&
                (!LevelGameManager.Instance.IsLevelActive || LevelGameManager.Instance.IsTimerPausedForTutorial))
            {
                return;
            }

            // Smart empty-counter pacing: fast players never wait long when all seats are clear,
            // while new students get the full calm spawnInterval whenever a customer is already seated.
            if (GetOccupiedCount() == 0 && spawnTimer > 2.2f)
            {
                spawnTimer = 2.2f;
            }

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                TrySpawnCustomer();
                spawnTimer = spawnInterval;
            }
        }

        public bool TrySpawnCustomer(bool forceTutorialMeal = false)
        {
            InitializeSlotsIfNeeded();

            var freeSlots = new List<CustomerSlotUI>();
            for (int i = 0; i < customerSlots.Count; i++)
            {
                if (customerSlots[i] != null && !customerSlots[i].IsOccupied)
                {
                    freeSlots.Add(customerSlots[i]);
                }
            }

            if (freeSlots.Count == 0) return false;

            CustomerSlotUI target = forceTutorialMeal ? freeSlots[0] : freeSlots[UnityEngine.Random.Range(0, freeSlots.Count)];
            OrderType orderType = (forceTutorialMeal || !allowDrinkOrders) ? OrderType.MealOnly : RollOrderType();

            RecipeDefinition recipe;
            if (orderType == OrderType.DrinkOnly)
            {
                recipe = null;
            }
            else if (activeTimeOfDayShift.HasValue)
            {
                recipe = forceTutorialMeal
                    ? RecipeDatabase.GetTutorialRecipeForShift(activeTimeOfDayShift.Value)
                    : RecipeDatabase.GetRandomRecipeForShift(activeTimeOfDayShift.Value);
            }
            else
            {
                recipe = forceTutorialMeal
                    ? (RecipeDatabase.GetById("sinigang_kamatis") ?? RecipeDatabase.GetRandomRecipeForDay(1))
                    : RecipeDatabase.GetRandomRecipeForDay(activeRecipeUnlockDay);
            }

            DrinkType drink = (orderType == OrderType.MealOnly || !allowDrinkOrders)
                ? DrinkType.None
                : (UnityEngine.Random.value < 0.5f ? DrinkType.BerryJuice : DrinkType.CalamansiTea);

            Color paletteColor = CustomerPalette[totalSpawned % CustomerPalette.Length];
            string charName = null;
            Sprite charSprite = null;
            if (characterRoster != null && characterRoster.Count > 0)
            {
                CustomerCharacterEntry entry = characterRoster[totalSpawned % characterRoster.Count];
                if (entry != null)
                {
                    charName = entry.characterName;
                    charSprite = entry.portraitSprite;
                }
            }
            totalSpawned++;

            target.AssignOrder(orderType, recipe, drink, paletteColor, basePatienceSeconds, charName, charSprite);
            return true;
        }

        public void ApplyFirePenalty(float patienceFraction = 0.15f)
        {
            for (int i = 0; i < customerSlots.Count; i++)
            {
                if (customerSlots[i] != null && customerSlots[i].IsOccupied)
                {
                    customerSlots[i].ApplyPatiencePenalty(patienceFraction, "Stove Fire!");
                }
            }
        }

        private void HandleLevelEnded(bool _)
        {
            spawningEnabled = false;
        }

        private int GetOccupiedCount()
        {
            int count = 0;
            for (int i = 0; i < customerSlots.Count; i++)
            {
                if (customerSlots[i] != null && customerSlots[i].IsOccupied) count++;
            }
            return count;
        }

        private OrderType RollOrderType()
        {
            float r = UnityEngine.Random.value;
            if (r < mealOnlyChance) return OrderType.MealOnly;
            if (r < mealOnlyChance + drinkOnlyChance) return OrderType.DrinkOnly;
            return OrderType.MealAndDrink;
        }
    }
}
