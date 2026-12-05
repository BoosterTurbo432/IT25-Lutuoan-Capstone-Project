using System;
using System.Collections.Generic;
using System.Globalization;

namespace CookingSystem
{
    /// <summary>
    /// Everything that gets written to the save file. Plain serializable fields only (JsonUtility).
    /// To extend: add new public fields with sensible defaults, bump <see cref="LatestVersion"/>,
    /// and handle older files inside <see cref="Upgrade"/>.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int LatestVersion = 4;

        // --- Meta ---
        public int version = LatestVersion;
        public string createdAtUtc;
        public string lastSavedAtUtc;
        public float totalPlayTimeSeconds;

        // --- Progress ---
        public int currentDay = 1;
        public int highestDayCleared;
        public int skillPoints;
        public bool endlessModeUnlocked;
        public int endlessHighScore;
        public int endlessBestServed;

        // --- Time-of-Day Progression (Breakfast -> Lunch -> Dinner + Sequential Dish Prep) ---
        public bool breakfastServingCompleted;
        public bool lunchServingCompleted;
        public bool dinnerServingCompleted;
        public bool completedGuidedTutorial;
        public List<string> completedPrepDishIds = new List<string>();

        // --- Two-Phase Karinderya Star Ratings (0..3 per shift -> 1 SP per Star) ---
        public int almusalBestStars;
        public int tanghalianBestStars;
        public int hapunanBestStars;

        // --- Two-Phase Karinderya Upgrade Shop Unlocks (3 Kitchen + 3 Serving) ---
        public bool upgFastRiceCooker;
        public bool upgFastDishwashing;
        public bool upgWidePrepSweetSpot;
        public bool upgPatienceBuffer;
        public bool upgFastDrinkPour;
        public bool upgExtraTrayCapacity;

        // --- Carinderia Kitchen Upgrades (Ranks 0..3) ---
        public int prepMasteryLevel;
        public int fastBurnerLevel;
        public int hospitalityLevel;

        public int coins;
        public int highScore;
        public int dishesServed;
        public List<string> unlockedRecipes = new List<string>();
        public List<string> completedLessons = new List<string>();

        public static SaveData CreateNew()
        {
            return new SaveData
            {
                createdAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };
        }

        /// <summary>Last save time converted to the player's local time zone.</summary>
        public bool TryGetLastSavedLocalTime(out DateTime localTime)
        {
            if (DateTime.TryParse(lastSavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime utc))
            {
                localTime = utc.ToLocalTime();
                return true;
            }

            localTime = default;
            return false;
        }

        /// <summary>Repairs missing data and migrates files written by older versions of the game.</summary>
        internal void Upgrade()
        {
            unlockedRecipes ??= new List<string>();
            completedLessons ??= new List<string>();
            completedPrepDishIds ??= new List<string>();
            if (dinnerServingCompleted) lunchServingCompleted = true;
            if (lunchServingCompleted) breakfastServingCompleted = true;
            if (dinnerServingCompleted) endlessModeUnlocked = true;
            if (currentDay < 1) currentDay = 1;
            if (currentDay > 3) currentDay = 3;
            if (highestDayCleared < 0) highestDayCleared = 0;
            if (skillPoints < 0) skillPoints = 0;
            almusalBestStars = Math.Clamp(almusalBestStars, 0, 3);
            tanghalianBestStars = Math.Clamp(tanghalianBestStars, 0, 3);
            hapunanBestStars = Math.Clamp(hapunanBestStars, 0, 3);
            // In the 3-Day Demo shop, upgrades are instant full-bonus unlocks (0 = locked, 1 = unlocked)
            prepMasteryLevel = prepMasteryLevel > 0 ? 1 : 0;
            fastBurnerLevel = fastBurnerLevel > 0 ? 1 : 0;
            hospitalityLevel = hospitalityLevel > 0 ? 1 : 0;
            if (highestDayCleared >= 3) endlessModeUnlocked = true;

            version = LatestVersion;
        }
    }
}
