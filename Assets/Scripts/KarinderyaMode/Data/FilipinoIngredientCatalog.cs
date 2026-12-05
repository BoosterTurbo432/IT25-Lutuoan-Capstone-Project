using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// ScriptableObject catalog of localized Filipino ingredients for the Two-Phase Karinderya Mode.
    /// Dedicated .cs file matching class name so Unity always binds a valid m_Script GUID to FilipinoIngredientCatalog.asset.
    /// </summary>
    [CreateAssetMenu(
        fileName = "FilipinoIngredientCatalog",
        menuName = "Lutoan/Karinderya Mode/Filipino Ingredient Catalog",
        order = 1)]
    public class FilipinoIngredientCatalog : ScriptableObject
    {
        public const string ResourcePath = "KarinderyaMode/FilipinoIngredientCatalog";

        [SerializeField] private List<FilipinoIngredientEntry> ingredients = new List<FilipinoIngredientEntry>();

        public IReadOnlyList<FilipinoIngredientEntry> Ingredients => ingredients;

        public bool TryGetIngredient(FilipinoIngredientId id, out FilipinoIngredientEntry entry)
        {
            if (ingredients != null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    if (ingredients[i].id == id)
                    {
                        entry = ingredients[i];
                        return true;
                    }
                }
            }

            entry = new FilipinoIngredientEntry
            {
                id = id,
                filipinoName = id.ToString(),
                helperSubtitle = string.Empty,
                categoryLabel = "Sangkap",
                badgeColor = new Color(0.85f, 0.65f, 0.40f, 1f)
            };
            return false;
        }

        public string GetDisplayName(FilipinoIngredientId id)
        {
            return TryGetIngredient(id, out FilipinoIngredientEntry entry) ? entry.filipinoName : id.ToString();
        }

        public Sprite GetIcon(FilipinoIngredientId id)
        {
            return TryGetIngredient(id, out FilipinoIngredientEntry entry) ? entry.icon : null;
        }

        public void SetIcon(FilipinoIngredientId id, Sprite sprite)
        {
            if (ingredients == null) return;
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (ingredients[i].id == id)
                {
                    FilipinoIngredientEntry updated = ingredients[i];
                    updated.icon = sprite;
                    ingredients[i] = updated;
                    return;
                }
            }
        }

        public void PopulateDefaults()
        {
            ingredients = new List<FilipinoIngredientEntry>
            {
                Make(FilipinoIngredientId.Bawang, "Bawang", "Garlic", "Pampalasa", new Color(0.95f, 0.88f, 0.72f, 1f)),
                Make(FilipinoIngredientId.Sibuyas, "Sibuyas", "Onion", "Pampalasa", new Color(0.76f, 0.50f, 0.84f, 1f)),
                Make(FilipinoIngredientId.Kamatis, "Kamatis", "Tomato", "Gulay", new Color(0.92f, 0.34f, 0.28f, 1f)),
                Make(FilipinoIngredientId.Itlog, "Itlog", "Egg", "Protina", new Color(0.98f, 0.84f, 0.42f, 1f)),
                Make(FilipinoIngredientId.Manok, "Manok", "Chicken", "Karne", new Color(0.92f, 0.68f, 0.48f, 1f)),
                Make(FilipinoIngredientId.Baboy, "Baboy", "Pork", "Karne", new Color(0.88f, 0.42f, 0.44f, 1f)),
                Make(FilipinoIngredientId.Longganisa, "Longganisa", "Filipino Sausage", "Karne", new Color(0.78f, 0.28f, 0.22f, 1f)),
                Make(FilipinoIngredientId.Toyo, "Toyo", "Soy Sauce", "Timpla", new Color(0.36f, 0.24f, 0.18f, 1f)),
                Make(FilipinoIngredientId.Suka, "Suka", "Vinegar", "Timpla", new Color(0.86f, 0.88f, 0.74f, 1f)),
                Make(FilipinoIngredientId.Bigas, "Bigas", "Rice (Rice Cooker)", "Kanin", new Color(0.96f, 0.95f, 0.90f, 1f), excludeFromPrepBoard: true),
                Make(FilipinoIngredientId.Gata, "Gata", "Coconut Milk", "Sabaw", new Color(0.94f, 0.92f, 0.84f, 1f)),
                Make(FilipinoIngredientId.Sili, "Sili", "Chili Pepper", "Gulay", new Color(0.88f, 0.24f, 0.20f, 1f)),
                Make(FilipinoIngredientId.Sampalok, "Sampalok", "Tamarind", "Paasim", new Color(0.64f, 0.40f, 0.22f, 1f)),
                Make(FilipinoIngredientId.Bihon, "Bihon", "Rice Noodles", "Pansit", new Color(0.96f, 0.86f, 0.58f, 1f)),
                Make(FilipinoIngredientId.Repolyo, "Repolyo", "Cabbage", "Gulay", new Color(0.46f, 0.82f, 0.48f, 1f)),
                Make(FilipinoIngredientId.Karot, "Karot", "Carrots", "Gulay", new Color(0.96f, 0.54f, 0.20f, 1f)),
                Make(FilipinoIngredientId.BalotNgLumpia, "Balot ng Lumpia", "Lumpia Wrapper", "Pambalot", new Color(0.92f, 0.82f, 0.62f, 1f))
            };
        }

        private static FilipinoIngredientEntry Make(FilipinoIngredientId id, string filName, string hint, string cat, Color col, bool excludeFromPrepBoard = false)
        {
            return new FilipinoIngredientEntry
            {
                id = id,
                filipinoName = filName,
                helperSubtitle = hint,
                categoryLabel = cat,
                excludeFromPrepBoard = excludeFromPrepBoard,
                badgeColor = col
            };
        }

        public static FilipinoIngredientCatalog CreateRuntimeFallback()
        {
            FilipinoIngredientCatalog c = CreateInstance<FilipinoIngredientCatalog>();
            c.hideFlags = HideFlags.HideAndDontSave;
            c.PopulateDefaults();
            return c;
        }
    }
}
