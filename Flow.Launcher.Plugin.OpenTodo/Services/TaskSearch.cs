using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Searches the loaded tasks on the client (the API has no search endpoint).
    /// </summary>
    public static class TaskSearch
    {
        #region Nested Records

        /// <summary>
        ///     One search hit.
        /// </summary>
        /// <param name="Task">The matching task.</param>
        /// <param name="Score">The match score; higher is better.</param>
        /// <param name="Highlight">The matched character positions in the title, or null if the match was on project or labels.</param>
        public sealed record Hit(TaskItem Task, int Score, IList<int>? Highlight);

        /// <summary>
        ///     The result of one fuzzy comparison.
        /// </summary>
        /// <param name="Success">Whether the text matches.</param>
        /// <param name="Score">The score of the match.</param>
        /// <param name="Highlight">The matched character positions.</param>
        public sealed record Match(bool Success, int Score, IList<int>? Highlight);

        #endregion

        #region Delegates

        /// <summary>
        ///     Compares the query with a text; in the plugin this is Flow Launcher's fuzzy search.
        /// </summary>
        /// <param name="query">The typed text.</param>
        /// <param name="text">The text to compare with.</param>
        /// <returns>The match.</returns>
        public delegate Match Matcher(string query, string text);

        #endregion

        #region Public Methods

        #region Search

        /// <summary>
        ///     Finds the tasks matching the query, by title first and by "#project @labels" second (at half the score).
        /// </summary>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="query">The typed text.</param>
        /// <param name="includeCompleted">Also searches finished tasks; they are listed after the open ones.</param>
        /// <param name="matcher">The fuzzy matcher.</param>
        /// <returns>The hits, best first.</returns>
        public static IReadOnlyList<Hit> Search(TaskSnapshot snapshot, string query, bool includeCompleted, Matcher matcher)
        {
            if (string.IsNullOrWhiteSpace(query)) return [];

            var hits = new List<Hit>();
            foreach (var task in snapshot.Tasks)
            {
                if (task.IsDeleted() || (!includeCompleted && task.IsCompleted())) continue;

                var titleMatch = matcher(query, task.Title);
                if (titleMatch.Success)
                {
                    hits.Add(new Hit(task, titleMatch.Score, titleMatch.Highlight));
                    continue;
                }

                var meta = BuildMetaText(snapshot, task);
                if (meta.Length == 0) continue;

                var metaMatch = matcher(query, meta);
                if (metaMatch.Success) hits.Add(new Hit(task, metaMatch.Score / 2, null));
            }

            return hits
                .OrderBy(hit => hit.Task.IsCompleted())
                .ThenByDescending(hit => hit.Score)
                .ThenBy(hit => hit.Task.GetDueDate() ?? DateOnly.MaxValue)
                .ToList();
        }

        #endregion

        #endregion

        #region Private Methods

        #region BuildMetaText

        /// <summary>
        ///     Builds the "#project @label" text a task can also be found by.
        /// </summary>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="task">The task.</param>
        /// <returns>The text, empty if the task has neither.</returns>
        private static string BuildMetaText(TaskSnapshot snapshot, TaskItem task)
        {
            var parts = new List<string>();
            if (snapshot.GetProjectName(task) is { } project) parts.Add($"#{project}");
            parts.AddRange(snapshot.GetLabelNames(task).Select(label => $"@{label}"));
            return string.Join(' ', parts);
        }

        #endregion

        #endregion
    }
}
