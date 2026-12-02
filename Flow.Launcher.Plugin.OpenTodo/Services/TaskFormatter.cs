using System.Globalization;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Builds the display texts of task rows and of the quick-add preview.
    /// </summary>
    public static class TaskFormatter
    {
        #region Constants + Static Fields

        /// <summary>
        ///     The symbol shown in front of each quick-add chip kind.
        /// </summary>
        private static readonly Dictionary<string, string> ChipSymbols = new(StringComparer.OrdinalIgnoreCase)
        {
            ["due"] = "📅",
            ["deadline"] = "⚑",
            ["evening"] = "🌙",
            ["daypart"] = "◐",
            ["energy"] = "⚡",
            ["someday"] = "💤",
            ["project"] = "#",
            ["label"] = "@",
            ["priority"] = "❗",
            ["estimate"] = "⏱",
            ["recurrence"] = "↻",
            ["reminder"] = "⏰",
            ["link"] = "🔗",
            ["unmatched"] = "⚠"
        };

        /// <summary>
        ///     The separator between subtitle parts.
        /// </summary>
        private const string Separator = " · ";

        #endregion

        #region Public Methods

        #region FormatDate

        /// <summary>
        ///     Formats a date relative to today: Today, Tomorrow, Yesterday, a weekday within the next week, else a short date.
        /// </summary>
        /// <param name="date">The date.</param>
        /// <param name="today">The local date.</param>
        /// <returns>The text.</returns>
        public static string FormatDate(DateOnly date, DateOnly today)
        {
            var days = date.DayNumber - today.DayNumber;
            return days switch
            {
                0 => "Today",
                1 => "Tomorrow",
                -1 => "Yesterday",
                > 1 and < 7 => date.ToString("dddd", CultureInfo.CurrentCulture),
                _ when date.Year == today.Year => date.ToString("ddd d. MMM", CultureInfo.CurrentCulture),
                _ => date.ToString("d. MMM yyyy", CultureInfo.CurrentCulture)
            };
        }

        #endregion

        #region FormatPreview

        /// <summary>
        ///     Builds the subtitle of the add row from the parser's chips, for example "📅 morgen · #Privat · ❗ p1".
        /// </summary>
        /// <param name="parsed">The parse result.</param>
        /// <returns>The subtitle, or a hint if nothing besides the title was recognised.</returns>
        public static string FormatPreview(QuickAddParseResult parsed)
        {
            var parts = parsed.Chips
                .Where(chip => !string.IsNullOrWhiteSpace(chip.Text))
                .Select(chip => ChipSymbols.TryGetValue(chip.Kind, out var symbol) ? FormatChip(symbol, chip.Text) : chip.Text)
                .ToList();

            return parts is { Count: > 0 } ? string.Join(Separator, parts) : "No date, project or label recognised · Inbox";
        }

        #endregion

        #region FormatSubtitle

        /// <summary>
        ///     Builds the subtitle of a task row: due, deadline, project, priority, labels and recurrence, or when it was finished.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="snapshot">The loaded state, for project and label names.</param>
        /// <param name="now">The current local time.</param>
        /// <returns>The subtitle.</returns>
        public static string FormatSubtitle(TaskItem task, TaskSnapshot snapshot, DateTimeOffset now)
        {
            var today = DateOnly.FromDateTime(now.LocalDateTime);
            var parts = new List<string>();

            if (task.CompletedAt is { } completedAt)
                parts.Add($"✓ Done {FormatDate(DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(completedAt).LocalDateTime), today)}");
            else if (task.GetDueDate() is { } due)
            {
                var text = $"📅 {FormatDate(due, today)}";
                if (task.Due?.GetTime() is { } time) text += $" {time:HH\\:mm}";
                if (TaskFilter.IsOverdue(task, now)) text = $"⚠ Overdue · {text}";
                parts.Add(text);
            }

            if (DateOnly.TryParseExact(task.Deadline, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadline))
                parts.Add($"⚑ by {FormatDate(deadline, today)}");

            parts.Add(snapshot.GetProjectName(task) is { } project ? $"#{project}" : "Inbox");

            if (task.Priority is >= 1 and <= 3) parts.Add($"p{task.Priority}");

            parts.AddRange(snapshot.GetLabelNames(task).Select(label => $"@{label}"));

            if (!string.IsNullOrWhiteSpace(task.Recurrence)) parts.Add($"↻ {task.Recurrence}");

            return string.Join(Separator, parts);
        }

        #endregion

        #endregion

        #region Private Methods

        #region FormatChip

        /// <summary>
        ///     Puts the symbol in front of a chip text, without doubling a "#" or "@" the text already has.
        /// </summary>
        /// <param name="symbol">The symbol.</param>
        /// <param name="text">The chip text.</param>
        /// <returns>The formatted chip.</returns>
        private static string FormatChip(string symbol, string text)
        {
            if (symbol is "#" or "@") return text.StartsWith(symbol, StringComparison.Ordinal) ? text : symbol + text;

            return $"{symbol} {text}";
        }

        #endregion

        #endregion
    }
}
