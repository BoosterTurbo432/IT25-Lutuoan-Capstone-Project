using System;
using System.Collections.Generic;
using UnityEngine;

namespace CookingSystem.KarinderyaMode
{
    public enum KarinderyaShift
    {
        Almusal = 0,     // Breakfast
        Tanghalian = 1,  // Lunch
        Hapunan = 2      // Dinner
    }

    public enum KarinderyaPhase
    {
        ShiftSelect = 0,
        KitchenMode = 1,
        PhaseTransition = 2,
        ServingMode = 3,
        Results = 4
    }

    public enum KarinderyaCookware
    {
        Kawali = 0,        // Frying Pan / Wok
        Kaldero = 1,       // Cooking Pot
        RiceCookerPot = 2  // Removable Rice Cooker Inner Pot
    }

    public enum KarinderyaCookMethod
    {
        Gisa = 0,     // Sauté
        Pakulo = 1,   // Simmer / Steam
        Prito = 2     // Pan-Fry / Deep-Fry
    }

    public enum KarinderyaDrinkId
    {
        None = 0,
        Kape = 1,         // Brewed Coffee (Serving Mode exclusive, highlighted in Almusal)
        Kalamansi = 2,    // Calamansi Juice
        Berry = 3         // Berry Juice
    }

    public enum FilipinoIngredientId
    {
        Bawang = 0,
        Sibuyas = 1,
        Kamatis = 2,
        Itlog = 3,
        Manok = 4,
        Baboy = 5,
        Longganisa = 6,
        Toyo = 7,
        Suka = 8,
        Bigas = 9,
        Gata = 10,
        Sili = 11,
        Sampalok = 12,
        Bihon = 13,
        Repolyo = 14,
        Karot = 15,
        BalotNgLumpia = 16
    }

    [Serializable]
    public struct FilipinoIngredientEntry
    {
        public FilipinoIngredientId id;
        public string filipinoName;
        public string helperSubtitle;
        public string categoryLabel;
        public bool excludeFromPrepBoard;
        public Color badgeColor;
        public Sprite icon;
    }

    [Serializable]
    public class KarinderyaRecipeEntry
    {
        public string recipeId;
        public string dishName;
        public string englishHint;
        public KarinderyaShift shift;
        public KarinderyaCookware requiredCookware;
        public KarinderyaCookMethod cookMethod;
        public bool requiresChop = true;
        public bool requiresMix = true;
        [Tooltip("True for Plain Rice (Kanin) cooked exclusively via the 4-step Rice Cooker Station (no chop/mix).")]
        public bool usesRiceCookerStation;
        [Tooltip("True for Sinangag (Fried Rice), which uses cooked Kanin from the Rice Cooker as its base on the stove.")]
        public bool requiresCookedKaninBase;
        public List<FilipinoIngredientId> requiredIngredients = new List<FilipinoIngredientId>();
        public float cookDurationSeconds = 5.0f;
        public int baseServePoints = 180;
        public Color dishAccentColor = new Color(0.95f, 0.72f, 0.28f, 1f);
        public Sprite dishIcon;
        public Sprite platedDishSprite;

        public string GetCookwareFilipinoLabel()
        {
            return requiredCookware switch
            {
                KarinderyaCookware.Kawali => "Kawali (Pan)",
                KarinderyaCookware.RiceCookerPot => "Rice Cooker",
                _ => "Kaldero (Pot)"
            };
        }

        public string GetMethodLabel()
        {
            return cookMethod switch
            {
                KarinderyaCookMethod.Gisa => "Gisa (Sauté)",
                KarinderyaCookMethod.Prito => "Prito (Pan-Fry)",
                _ => "Pakulo / Saing (Simmer)"
            };
        }
    }
}
