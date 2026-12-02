using System.Text.Json.Nodes;

namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     The answer of <c>POST /api/v1/quick-add/parse</c>.
    /// </summary>
    public class QuickAddParseResult
    {
        #region Nested Classes

        /// <summary>
        ///     A preview chip: one recognised part of the line, with its text in the account's language.
        /// </summary>
        public class Chip
        {
            #region Public Properties

            /// <summary>
            ///     End offset in the line, in UTF-16 code units.
            /// </summary>
            public int End { get; set; }

            /// <summary>
            ///     The kind: due, deadline, evening, daypart, energy, someday, project, label, priority, estimate, recurrence, reminder,
            ///     link or unmatched.
            /// </summary>
            public string Kind { get; set; } = string.Empty;

            /// <summary>
            ///     Start offset in the line, in UTF-16 code units.
            /// </summary>
            public int Start { get; set; }

            /// <summary>
            ///     The display text of the chip.
            /// </summary>
            public string Text { get; set; } = string.Empty;

            #endregion
        }

        #endregion

        #region Public Properties

        /// <summary>
        ///     The preview chips in line order.
        /// </summary>
        public List<Chip> Chips { get; set; } = [];

        /// <summary>
        ///     Only what the line sets, in the form <c>POST /api/v1/tasks</c> takes, plus <c>labels</c> as <c>[{id?, name}]</c>,
        ///     <c>reminders</c>, <c>links</c> and <c>spent_minutes</c>, which need extra requests. Kept as raw JSON so new task
        ///     fields the server learns are passed through without a plugin update.
        /// </summary>
        public JsonObject Fields { get; set; } = [];

        /// <summary>
        ///     The title left after the recognised parts were removed.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        ///     The <c>#name</c> tokens that name no project; they stay in the title.
        /// </summary>
        public List<string> Unmatched { get; set; } = [];

        #endregion
    }
}
