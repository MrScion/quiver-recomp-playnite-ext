using System;
using System.Collections.Generic;
using System.Linq;

namespace QuiverLibrary.Core
{
    /// <summary>
    /// Playnite tells library games apart by an id with case, and this extension's id is a folder name, whose case can
    /// change (an app reinstalled as "BtVSRecomp" after "BtvsRecomp"): the same app may be in Playnite twice.
    /// </summary>
    public static class QuiverGameDuplicates
    {
        /// <summary>
        /// The games by id (no case). In each list the first one is the game to keep up to date, a visible one before a
        /// hidden one; the rest are copies of it, never installed.
        /// </summary>
        public static Dictionary<string, List<T>> Group<T>(IEnumerable<T> games, Func<T, string> id, Func<T, bool> hidden)
        {
            return games
                .Where(g => !string.IsNullOrEmpty(id(g)))
                .GroupBy(id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(x => hidden(x) ? 1 : 0).ToList(), StringComparer.OrdinalIgnoreCase);
        }
    }
}
