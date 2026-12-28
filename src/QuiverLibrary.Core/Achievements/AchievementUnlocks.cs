using System;
using System.Collections.Generic;
using System.Linq;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>An achievement known to be unlocked, whatever the game's own file says now.</summary>
    public class KnownUnlock
    {
        public string Id { get; set; }

        public string Name { get; set; }

        /// <summary>Local time; null when unknown.</summary>
        public DateTime? Time { get; set; }
    }

    /// <summary>
    /// What is unlocked in Playnite never goes back: the game's achievements and Playnite's are joined, and each keeps
    /// the first time it was unlocked. So a recomp deleted and installed again, or a new profile, loses nothing.
    /// </summary>
    public static class AchievementUnlocks
    {
        /// <summary>Playnite's times have no fractions of a second, the games' do: closer than this is the same time.</summary>
        public static readonly TimeSpan SameTime = TimeSpan.FromSeconds(1);

        /// <summary>Adds the known unlocks to the game's achievements; true when that changed any.</summary>
        public static bool Merge(List<RecompAchievement> achievements, IEnumerable<KnownUnlock> known)
        {
            var changed = false;
            var byId = new Dictionary<string, RecompAchievement>(StringComparer.OrdinalIgnoreCase);
            foreach (var achievement in achievements.Where(a => !string.IsNullOrEmpty(a.Id)))
            {
                byId[achievement.Id] = achievement;
            }

            foreach (var unlock in known.Where(k => !string.IsNullOrEmpty(k?.Id)))
            {
                if (!byId.TryGetValue(unlock.Id, out var achievement))
                {
                    achievement = new RecompAchievement { Id = unlock.Id, Name = unlock.Name ?? unlock.Id };
                    byId[unlock.Id] = achievement;
                    achievements.Add(achievement);
                }

                if (!achievement.Unlocked)
                {
                    achievement.Unlocked = true;
                    achievement.UnlockTime = unlock.Time;
                    changed = true;
                }
                else if (IsEarlier(unlock.Time, achievement.UnlockTime))
                {
                    achievement.UnlockTime = unlock.Time;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>True when <paramref name="time"/> is known and before <paramref name="other"/>, or the other isn't known.</summary>
        public static bool IsEarlier(DateTime? time, DateTime? other)
        {
            return time.HasValue && (!other.HasValue || time.Value < other.Value - SameTime);
        }
    }
}
