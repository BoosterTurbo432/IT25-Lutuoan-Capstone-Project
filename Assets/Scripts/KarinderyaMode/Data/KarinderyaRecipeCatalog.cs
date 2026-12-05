using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// ScriptableObject catalog holding authentic shift-locked Filipino Karinderya dishes:
    /// - Almusal (Breakfast): Sinangag, Sarciadong Itlog, Longganisa
    /// - Tanghalian (Lunch): Kanin, Pancit Guisado, Lumpiang Shanghai
    /// - Hapunan (Dinner): Kanin, Adobo, Bicol Express, Sinigang
    /// Dedicated .cs file matching class name so Unity always binds a valid m_Script GUID to KarinderyaRecipeCatalog.asset.
    /// </summary>
    [CreateAssetMenu(
        fileName = "KarinderyaRecipeCatalog",
        menuName = "Lutoan/Karinderya Mode/Karinderya Recipe Catalog",
        order = 2)]
    public class KarinderyaRecipeCatalog : ScriptableObject
    {
        public const string ResourcePath = "KarinderyaMode/KarinderyaRecipeCatalog";

        [SerializeField] private List<KarinderyaRecipeEntry> recipes = new List<KarinderyaRecipeEntry>();

        public IReadOnlyList<KarinderyaRecipeEntry> Recipes => recipes;

        public List<KarinderyaRecipeEntry> GetRecipesForShift(KarinderyaShift shift)
        {
            var result = new List<KarinderyaRecipeEntry>();
            if (recipes == null) return result;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (recipes[i] != null && recipes[i].shift == shift)
                {
                    result.Add(recipes[i]);
                }
            }
            return result;
        }

        public KarinderyaRecipeEntry GetById(string recipeId)
        {
            if (recipes == null || string.IsNullOrEmpty(recipeId)) return null;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (recipes[i] != null && recipes[i].recipeId == recipeId) return recipes[i];
            }
            return null;
        }

        public static string GetShiftTitle(KarinderyaShift shift)
        {
            return shift switch
            {
                KarinderyaShift.Almusal => "Almusal (Breakfast)",
                KarinderyaShift.Tanghalian => "Tanghalian (Lunch)",
                KarinderyaShift.Hapunan => "Hapunan (Dinner)",
                _ => shift.ToString()
            };
        }

        public static string GetShiftMenuSummary(KarinderyaShift shift)
        {
            return shift switch
            {
                KarinderyaShift.Almusal => "Sinangag • Sarciadong Itlog • Longganisa  (+ Kape)",
                KarinderyaShift.Tanghalian => "Kanin • Pancit Guisado • Lumpiang Shanghai  (+ Juice / Kape)",
                KarinderyaShift.Hapunan => "Kanin • Adobo • Bicol Express • Sinigang  (+ Juice / Kape)",
                _ => string.Empty
            };
        }

        public static string GetDrinkDisplayName(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => "Kape (Coffee)",
                KarinderyaDrinkId.Kalamansi => "Kalamansi Juice",
                KarinderyaDrinkId.Berry => "Berry Juice",
                _ => "Walang Inumin"
            };
        }

        public static Color GetDrinkColor(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => new Color(0.42f, 0.24f, 0.14f, 1f),
                KarinderyaDrinkId.Kalamansi => new Color(0.84f, 0.86f, 0.28f, 1f),
                KarinderyaDrinkId.Berry => new Color(0.90f, 0.36f, 0.54f, 1f),
                _ => Color.white
            };
        }

        public void PopulateDefaults()
        {
            recipes = new List<KarinderyaRecipeEntry>
            {
                // --- ALMUSAL (BREAKFAST) ---
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_almusal_sinangag",
                    dishName = "Sinangag",
                    englishHint = "Garlic Fried Rice",
                    shift = KarinderyaShift.Almusal,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Gisa,
                    requiresChop = true,
                    requiresMix = true,
                    usesRiceCookerStation = false,
                    requiresCookedKaninBase = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Bawang,
                        FilipinoIngredientId.Toyo
                    },
                    cookDurationSeconds = 4.5f,
                    baseServePoints = 160,
                    dishAccentColor = new Color(0.96f, 0.82f, 0.36f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_almusal_sarciadong_itlog",
                    dishName = "Sarciadong Itlog",
                    englishHint = "Tomato Egg Stew",
                    shift = KarinderyaShift.Almusal,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = true,
                    requiresMix = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Itlog,
                        FilipinoIngredientId.Kamatis,
                        FilipinoIngredientId.Sibuyas
                    },
                    cookDurationSeconds = 4.8f,
                    baseServePoints = 180,
                    dishAccentColor = new Color(0.94f, 0.44f, 0.26f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_almusal_longganisa",
                    dishName = "Longganisa",
                    englishHint = "Filipino Sweet Garlic Sausage",
                    shift = KarinderyaShift.Almusal,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Prito,
                    requiresChop = true,
                    requiresMix = false,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Longganisa,
                        FilipinoIngredientId.Bawang,
                        FilipinoIngredientId.Suka
                    },
                    cookDurationSeconds = 5.0f,
                    baseServePoints = 200,
                    dishAccentColor = new Color(0.78f, 0.26f, 0.22f, 1f)
                },

                // --- TANGHALIAN (LUNCH) ---
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_tanghalian_kanin",
                    dishName = "Kanin",
                    englishHint = "Steamed White Rice",
                    shift = KarinderyaShift.Tanghalian,
                    requiredCookware = KarinderyaCookware.RiceCookerPot,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = false,
                    requiresMix = false,
                    usesRiceCookerStation = true,
                    requiresCookedKaninBase = false,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Bigas
                    },
                    cookDurationSeconds = 8.0f,
                    baseServePoints = 120,
                    dishAccentColor = new Color(0.95f, 0.94f, 0.88f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_tanghalian_pancit_guisado",
                    dishName = "Pancit Guisado",
                    englishHint = "Stir-Fried Bihon Noodles",
                    shift = KarinderyaShift.Tanghalian,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Gisa,
                    requiresChop = true,
                    requiresMix = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Bihon,
                        FilipinoIngredientId.Manok,
                        FilipinoIngredientId.Repolyo,
                        FilipinoIngredientId.Toyo
                    },
                    cookDurationSeconds = 5.2f,
                    baseServePoints = 220,
                    dishAccentColor = new Color(0.90f, 0.68f, 0.30f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_tanghalian_lumpiang_shanghai",
                    dishName = "Lumpiang Shanghai",
                    englishHint = "Crispy Pork Spring Rolls",
                    shift = KarinderyaShift.Tanghalian,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Prito,
                    requiresChop = true,
                    requiresMix = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Baboy,
                        FilipinoIngredientId.Karot,
                        FilipinoIngredientId.Sibuyas,
                        FilipinoIngredientId.BalotNgLumpia
                    },
                    cookDurationSeconds = 5.2f,
                    baseServePoints = 240,
                    dishAccentColor = new Color(0.86f, 0.56f, 0.22f, 1f)
                },

                // --- HAPUNAN (DINNER) ---
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_hapunan_kanin",
                    dishName = "Kanin",
                    englishHint = "Steamed White Rice",
                    shift = KarinderyaShift.Hapunan,
                    requiredCookware = KarinderyaCookware.RiceCookerPot,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = false,
                    requiresMix = false,
                    usesRiceCookerStation = true,
                    requiresCookedKaninBase = false,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Bigas
                    },
                    cookDurationSeconds = 8.0f,
                    baseServePoints = 120,
                    dishAccentColor = new Color(0.95f, 0.94f, 0.88f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_hapunan_adobo",
                    dishName = "Adobo",
                    englishHint = "Soy-Vinegar Braised Pork",
                    shift = KarinderyaShift.Hapunan,
                    requiredCookware = KarinderyaCookware.Kaldero,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = true,
                    requiresMix = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Baboy,
                        FilipinoIngredientId.Toyo,
                        FilipinoIngredientId.Suka,
                        FilipinoIngredientId.Bawang
                    },
                    cookDurationSeconds = 5.5f,
                    baseServePoints = 250,
                    dishAccentColor = new Color(0.54f, 0.30f, 0.20f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_hapunan_bicol_express",
                    dishName = "Bicol Express",
                    englishHint = "Spicy Coconut Pork Stew",
                    shift = KarinderyaShift.Hapunan,
                    requiredCookware = KarinderyaCookware.Kawali,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = true,
                    requiresMix = true,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Baboy,
                        FilipinoIngredientId.Gata,
                        FilipinoIngredientId.Sili,
                        FilipinoIngredientId.Bawang
                    },
                    cookDurationSeconds = 5.4f,
                    baseServePoints = 265,
                    dishAccentColor = new Color(0.92f, 0.72f, 0.44f, 1f)
                },
                new KarinderyaRecipeEntry
                {
                    recipeId = "karinderya_hapunan_sinigang",
                    dishName = "Sinigang",
                    englishHint = "Sour Tamarind Pork Soup",
                    shift = KarinderyaShift.Hapunan,
                    requiredCookware = KarinderyaCookware.Kaldero,
                    cookMethod = KarinderyaCookMethod.Pakulo,
                    requiresChop = true,
                    requiresMix = false,
                    requiredIngredients = new List<FilipinoIngredientId>
                    {
                        FilipinoIngredientId.Baboy,
                        FilipinoIngredientId.Sampalok,
                        FilipinoIngredientId.Kamatis,
                        FilipinoIngredientId.Repolyo
                    },
                    cookDurationSeconds = 5.5f,
                    baseServePoints = 260,
                    dishAccentColor = new Color(0.84f, 0.46f, 0.30f, 1f)
                }
            };
        }

        public void SetDishSprites(string recipeId, Sprite scoopIcon, Sprite platedSprite)
        {
            if (recipes == null || string.IsNullOrEmpty(recipeId)) return;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (recipes[i] != null && recipes[i].recipeId == recipeId)
                {
                    if (scoopIcon != null) recipes[i].dishIcon = scoopIcon;
                    if (platedSprite != null) recipes[i].platedDishSprite = platedSprite;
                    return;
                }
            }
        }

        public static KarinderyaRecipeCatalog CreateRuntimeFallback()
        {
            KarinderyaRecipeCatalog c = CreateInstance<KarinderyaRecipeCatalog>();
            c.hideFlags = HideFlags.HideAndDontSave;
            c.PopulateDefaults();
            return c;
        }
    }
}
