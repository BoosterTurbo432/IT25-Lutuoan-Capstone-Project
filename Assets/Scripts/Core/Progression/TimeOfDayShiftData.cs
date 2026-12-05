using System;
using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem
{
    /// <summary>
    /// Top-level daily carinderia shift progression stages in Lutoan.
    /// </summary>
    public enum TimeOfDay
    {
        Breakfast = 0,
        Lunch = 1,
        Dinner = 2
    }

    public enum ShiftItemCategory
    {
        Meal = 0,
        Drink = 1
    }

    /// <summary>
    /// Serializable definition for one sequential Cooking-Mama-style prep station
    /// belonging to a TimeOfDay shift.
    /// </summary>
    [Serializable]
    public struct ShiftDishDefinition
    {
        public string dishId;
        public string displayName;
        public string prepActionLabel;
        public ShiftItemCategory category;
        public string linkedRecipeId;
        public DrinkType linkedDrinkType;
        [TextArea(1, 3)]
        public string prepInstructions;
        public Sprite placeholderIcon;
    }

    /// <summary>
    /// Serializable configuration for one TimeOfDay shift (Breakfast, Lunch, or Dinner),
    /// its 4 sequential prep dishes, and serving phase parameters.
    /// </summary>
    [Serializable]
    public class TimeOfDayShiftDefinition
    {
        public TimeOfDay shift;
        public string shiftDisplayName;
        public string subtitle;
        public int pantryTier = 1;
        public float shiftDurationSeconds = 210f;
        public int customerQuota = 5;
        public float initialSpawnDelay = 2.0f;
        public float spawnInterval = 13.5f;
        public float basePatienceSeconds = 85f;
        public float mealOnlyWeight = 0.60f;
        public float drinkOnlyWeight = 0.20f;
        public bool allowDrinkOrders = true;
        public Color themeAccentColor = new Color(0.95f, 0.68f, 0.25f, 1f);
        public List<ShiftDishDefinition> dishes = new List<ShiftDishDefinition>();

        public string GetMenuPreviewLine()
        {
            if (dishes == null || dishes.Count == 0) return string.Empty;
            var names = new List<string>(dishes.Count);
            for (int i = 0; i < dishes.Count; i++)
            {
                names.Add(dishes[i].displayName);
            }
            return string.Join("  •  ", names);
        }
    }

    /// <summary>
    /// ScriptableObject catalog holding all TimeOfDay shift definitions and their 4 sequential dishes.
    /// Artists and designers can customize icons, labels, and quotas directly in the Inspector
    /// at Assets/Resources/ShiftProgressionCatalog.asset.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ShiftProgressionCatalog",
        menuName = "Lutoan/Progression/Shift Progression Catalog",
        order = 1)]
    public class ShiftProgressionCatalog : ScriptableObject
    {
        public const string ResourcePath = "ShiftProgressionCatalog";

        [SerializeField] private List<TimeOfDayShiftDefinition> shifts = new List<TimeOfDayShiftDefinition>();

        public IReadOnlyList<TimeOfDayShiftDefinition> Shifts => shifts;

        public TimeOfDayShiftDefinition GetShift(TimeOfDay shift)
        {
            if (shifts != null)
            {
                for (int i = 0; i < shifts.Count; i++)
                {
                    if (shifts[i] != null && shifts[i].shift == shift)
                    {
                        return shifts[i];
                    }
                }
            }
            return null;
        }

        public void PopulateDefaults()
        {
            shifts = new List<TimeOfDayShiftDefinition>
            {
                new TimeOfDayShiftDefinition
                {
                    shift = TimeOfDay.Breakfast,
                    shiftDisplayName = "Breakfast",
                    subtitle = "Morning Silog & Brewed Coffee",
                    pantryTier = 1,
                    shiftDurationSeconds = 210f,
                    customerQuota = 5,
                    initialSpawnDelay = 2.0f,
                    spawnInterval = 14.0f,
                    basePatienceSeconds = 85f,
                    mealOnlyWeight = 0.60f,
                    drinkOnlyWeight = 0.25f,
                    allowDrinkOrders = true,
                    themeAccentColor = new Color(0.96f, 0.68f, 0.24f, 1f),
                    dishes = new List<ShiftDishDefinition>
                    {
                        new ShiftDishDefinition
                        {
                            dishId = "breakfast_fried_rice",
                            displayName = "Fried Rice",
                            prepActionLabel = "Prepare Fried Rice",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_breakfast_fried_rice",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Toss garlic rice in the hot pan until fragrant and golden."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "breakfast_sarciadong_itlog",
                            displayName = "Sarciadong Itlog",
                            prepActionLabel = "Prepare Sarciadong Itlog",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_breakfast_sarciadong_itlog",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Simmer sweet tomatoes and fold in beaten eggs for savory sarciado."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "breakfast_longganisa",
                            displayName = "Longganisa",
                            prepActionLabel = "Prepare Longganisa",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_breakfast_longganisa",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Caramelize garlicky Filipino sausages in the pan until glossy."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "breakfast_coffee_section",
                            displayName = "Coffee Section",
                            prepActionLabel = "Prepare Coffee Section",
                            category = ShiftItemCategory.Drink,
                            linkedRecipeId = string.Empty,
                            linkedDrinkType = DrinkType.BerryJuice,
                            prepInstructions = "Brew fresh barako coffee and stock the morning drink dispenser."
                        }
                    }
                },
                new TimeOfDayShiftDefinition
                {
                    shift = TimeOfDay.Lunch,
                    shiftDisplayName = "Lunch",
                    subtitle = "Midday Carinderia Favorites & Juice",
                    pantryTier = 2,
                    shiftDurationSeconds = 210f,
                    customerQuota = 7,
                    initialSpawnDelay = 1.8f,
                    spawnInterval = 11.5f,
                    basePatienceSeconds = 74f,
                    mealOnlyWeight = 0.50f,
                    drinkOnlyWeight = 0.25f,
                    allowDrinkOrders = true,
                    themeAccentColor = new Color(0.24f, 0.76f, 0.46f, 1f),
                    dishes = new List<ShiftDishDefinition>
                    {
                        new ShiftDishDefinition
                        {
                            dishId = "lunch_rice",
                            displayName = "Rice",
                            prepActionLabel = "Prepare Rice",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_lunch_rice",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Rinse and steam a fresh kaldero of fluffy white rice."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "lunch_pancit_guisado",
                            displayName = "Pancit Guisado",
                            prepActionLabel = "Prepare Pancit Guisado",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_lunch_pancit_guisado",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Stir-fry noodles with savory aromatics and crisp garden greens."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "lunch_lumpia",
                            displayName = "Lumpia",
                            prepActionLabel = "Prepare Lumpia",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_lunch_lumpia",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Roll seasoned pork-veggie filling tight and fry until crispy golden."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "lunch_juice_section",
                            displayName = "Juice Section",
                            prepActionLabel = "Prepare Juice Section",
                            category = ShiftItemCategory.Drink,
                            linkedRecipeId = string.Empty,
                            linkedDrinkType = DrinkType.CalamansiTea,
                            prepInstructions = "Chill fresh berry and calamansi juice dispensers for the lunch rush."
                        }
                    }
                },
                new TimeOfDayShiftDefinition
                {
                    shift = TimeOfDay.Dinner,
                    shiftDisplayName = "Dinner",
                    subtitle = "Hearty Evening Ulam & Hot Sinigang",
                    pantryTier = 3,
                    shiftDurationSeconds = 210f,
                    customerQuota = 9,
                    initialSpawnDelay = 1.5f,
                    spawnInterval = 9.5f,
                    basePatienceSeconds = 66f,
                    mealOnlyWeight = 1.0f,
                    drinkOnlyWeight = 0.0f,
                    allowDrinkOrders = false,
                    themeAccentColor = new Color(0.42f, 0.48f, 0.92f, 1f),
                    dishes = new List<ShiftDishDefinition>
                    {
                        new ShiftDishDefinition
                        {
                            dishId = "dinner_rice",
                            displayName = "Rice",
                            prepActionLabel = "Prepare Rice",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_dinner_rice",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Steam a full evening batch of warm rice for dinner ulam."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "dinner_adobo",
                            displayName = "Adobo",
                            prepActionLabel = "Prepare Adobo",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_dinner_adobo",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Braise tender pork in soy sauce, vinegar, garlic, and bay leaves."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "dinner_bicol_express",
                            displayName = "Bicol Express",
                            prepActionLabel = "Prepare Bicol Express",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_dinner_bicol_express",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Simmer pork strips with spicy peppers and rich creamy coconut sauce."
                        },
                        new ShiftDishDefinition
                        {
                            dishId = "dinner_sinigang_soup",
                            displayName = "Sinigang Soup Section",
                            prepActionLabel = "Prepare Sinigang Soup Section",
                            category = ShiftItemCategory.Meal,
                            linkedRecipeId = "shift_dinner_sinigang_soup",
                            linkedDrinkType = DrinkType.None,
                            prepInstructions = "Simmer sour tamarind broth with pork, tomatoes, and leafy vegetables."
                        }
                    }
                }
            };
        }

        public static ShiftProgressionCatalog CreateDefaultRuntimeCatalog()
        {
            ShiftProgressionCatalog runtimeCatalog = CreateInstance<ShiftProgressionCatalog>();
            runtimeCatalog.hideFlags = HideFlags.HideAndDontSave;
            runtimeCatalog.PopulateDefaults();
            return runtimeCatalog;
        }
    }
}
