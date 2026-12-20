using System;
using System.Collections.Generic;
using System.Linq;
using Playnite.SDK;

namespace QuiverLibrary.Playnite
{
    /// <summary>
    /// Summary notifications: what a library update finds for several apps at once (setups to run again, apps that
    /// couldn't be made portable, new GitHub releases) is announced in one notification per kind instead of one per app.
    /// Clicking it acts on the app straight away when there is one, or lets the player pick one when there are several.
    /// </summary>
    public partial class QuiverLibraryPlugin
    {
        /// <summary>How many names a summary lists before "and N more".</summary>
        private const int SummaryNames = 5;

        /// <summary>One app in a summary: what the chooser shows and what picking it does.</summary>
        internal sealed class SummaryItem : GenericItemOption
        {
            public Action Act { get; }

            public SummaryItem(string name, string description, Action act) : base(name, description)
            {
                Act = act;
            }
        }

        /// <summary>
        /// Shows (or replaces) the summary notification <paramref name="id"/>. The items are read again when it is
        /// clicked, so the ones dealt with meanwhile are left out.
        /// </summary>
        private void NotifySummary(string id, string text, NotificationType type, Func<List<SummaryItem>> items, string caption)
        {
            PlayniteApi.Notifications.Add(new NotificationMessage(id, text, type, () => OpenSummary(id, items, caption)));
        }

        private void OpenSummary(string id, Func<List<SummaryItem>> items, string caption)
        {
            List<SummaryItem> list;
            try
            {
                list = items() ?? new List<SummaryItem>();
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Cannot list the apps of the notification {id}.");
                PlayniteApi.Dialogs.ShowErrorMessage(e.Message, caption);
                return;
            }

            if (list.Count == 0)
            {
                PlayniteApi.Notifications.Remove(id);
                PlayniteApi.Dialogs.ShowMessage(Loc("LOCQuiverSummaryNothingLeft"), caption);
                return;
            }

            var picked = list.Count == 1
                ? list[0]
                : PlayniteApi.Dialogs.ChooseItemWithSearch(
                    list.Cast<GenericItemOption>().ToList(),
                    search => list
                        .Where(o => string.IsNullOrWhiteSpace(search) ||
                                    o.Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                                    (o.Description ?? "").IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0)
                        .Cast<GenericItemOption>()
                        .ToList(),
                    null,
                    caption) as SummaryItem;
            picked?.Act();
        }

        /// <summary>"A, B, C, D, E and 2 more" (localized), for a summary's text.</summary>
        internal static string SummaryList(IList<string> names)
        {
            var shown = string.Join(", ", names.Take(SummaryNames));
            return names.Count > SummaryNames
                ? string.Format(Loc("LOCQuiverSummaryAndMore"), shown, names.Count - SummaryNames)
                : shown;
        }
    }
}
