namespace Flow.Launcher.Plugin.OpenTodo.Routing
{
    /// <summary>
    ///     What the text after the action keyword asks for.
    /// </summary>
    public abstract record QueryRoute
    {
        #region Nested Records

        /// <summary>
        ///     Nothing typed: the add row and the configured list.
        /// </summary>
        public sealed record Empty : QueryRoute;

        /// <summary>
        ///     Free text: the add row with the parsed preview and the matching tasks.
        /// </summary>
        /// <param name="Text">The typed text.</param>
        public sealed record FreeText(string Text) : QueryRoute;

        /// <summary>
        ///     <c>edit:&lt;id&gt; text</c>: change the task from a quick-add line. Without an id (<c>edit: text</c>) the task is
        ///     picked first and <paramref name="Text" /> searches for it.
        /// </summary>
        /// <param name="TaskId">The task id or its beginning; empty if no id was typed.</param>
        /// <param name="Text">The new line, or the task search when no id was typed.</param>
        public sealed record Edit(string TaskId, string Text) : QueryRoute;

        /// <summary>
        ///     <c>move:&lt;id&gt; filter</c>: pick the project to move the task to. Without an id (<c>move: text</c>) the task is
        ///     picked first and <paramref name="Filter" /> searches for it.
        /// </summary>
        /// <param name="TaskId">The task id or its beginning; empty if no id was typed.</param>
        /// <param name="Filter">Text to filter the projects by, or the task search when no id was typed.</param>
        public sealed record Move(string TaskId, string Filter) : QueryRoute;

        #endregion

        #region Constants + Static Fields

        /// <summary>
        ///     The prefix of edit queries.
        /// </summary>
        public const string EditPrefix = "edit:";

        /// <summary>
        ///     The prefix of move queries.
        /// </summary>
        public const string MovePrefix = "move:";

        /// <summary>
        ///     The number of id characters used in edit and move queries; enough to be unique, short enough to read.
        /// </summary>
        public const int ShortIdLength = 8;

        #endregion

        #region Public Methods

        #region ForEdit

        /// <summary>
        ///     Builds the edit query of a task, prefilled with its title.
        /// </summary>
        /// <param name="taskId">The full task id.</param>
        /// <param name="title">The task title.</param>
        /// <returns>The text after the keyword.</returns>
        public static string ForEdit(string taskId, string title) => $"{EditPrefix}{ShortId(taskId)} {title}";

        #endregion

        #region ForMove

        /// <summary>
        ///     Builds the move query of a task.
        /// </summary>
        /// <param name="taskId">The full task id.</param>
        /// <returns>The text after the keyword.</returns>
        public static string ForMove(string taskId) => $"{MovePrefix}{ShortId(taskId)} ";

        #endregion

        #region Parse

        /// <summary>
        ///     Works out the route from the text after the action keyword.
        /// </summary>
        /// <param name="search">The text after the keyword.</param>
        /// <returns>The route.</returns>
        public static QueryRoute Parse(string? search)
        {
            var text = (search ?? string.Empty).TrimStart();
            if (text.Length == 0) return new Empty();

            if (TrySplit(text, EditPrefix, out var editId, out var editText)) return new Edit(editId, editText);
            if (TrySplit(text, MovePrefix, out var moveId, out var filter)) return new Move(moveId, filter);

            return new FreeText(text.TrimEnd());
        }

        #endregion

        #region ShortId

        /// <summary>
        ///     Returns the short form of a task id used in edit and move queries.
        /// </summary>
        /// <param name="id">The full id.</param>
        /// <returns>The short id.</returns>
        public static string ShortId(string id) => id.Length <= ShortIdLength ? id : id[..ShortIdLength];

        #endregion

        #endregion

        #region Private Methods

        #region TrySplit

        /// <summary>
        ///     Splits "prefix:id rest" into id and rest. "prefix: rest" gives an empty id.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="prefix">The prefix including the colon.</param>
        /// <param name="id">The id after the prefix, empty if none was typed.</param>
        /// <param name="rest">The text after the id.</param>
        /// <returns>True if the text starts with the prefix.</returns>
        private static bool TrySplit(string text, string prefix, out string id, out string rest)
        {
            id = rest = string.Empty;
            if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;

            var remainder = text[prefix.Length..];
            var space = remainder.IndexOf(' ');
            id = space < 0 ? remainder : remainder[..space];
            rest = space < 0 ? string.Empty : remainder[(space + 1)..].Trim();
            return true;
        }

        #endregion

        #endregion
    }
}
