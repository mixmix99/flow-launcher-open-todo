using System.Globalization;
using System.Text.Json.Serialization;
using Flow.Launcher.Plugin.OpenTodo.Helpers;

namespace Flow.Launcher.Plugin.OpenTodo.Model
{
    /// <summary>
    ///     The persisted plugin settings (stored by Flow Launcher as JSON).
    /// </summary>
    public class Settings
    {
        #region Public Properties

        /// <summary>
        ///     The plain API token, kept in memory only; <see cref="ApiTokenEncrypted" /> is what gets persisted.
        /// </summary>
        [JsonIgnore]
        public string? ApiToken { get; set; }

        /// <summary>
        ///     The API token, encrypted with DPAPI for the current Windows user.
        /// </summary>
        public string? ApiTokenEncrypted
        {
            get => SecureValueProtector.Encrypt(ApiToken);
            set => ApiToken = SecureValueProtector.Decrypt(value);
        }

        /// <summary>
        ///     How long the task list is reused before it is loaded again, in seconds.
        /// </summary>
        public int CacheSeconds { get; set; } = 30;

        /// <summary>
        ///     How many days back finished tasks are shown when <see cref="IncludeCompleted" /> is on.
        /// </summary>
        public int CompletedDays { get; set; } = 3;

        /// <summary>
        ///     Waiting time after the last keystroke before the quick-add line is sent to the parser, in milliseconds.
        /// </summary>
        public int DebounceMs { get; set; } = 300;

        /// <summary>
        ///     The list shown when nothing is typed after the keyword.
        /// </summary>
        public TaskView DefaultView { get; set; } = TaskView.TodayAndOverdue;

        /// <summary>
        ///     Shows recently finished tasks below the open ones in the list.
        /// </summary>
        public bool IncludeCompleted { get; set; }

        /// <summary>
        ///     Keeps Flow Launcher open after adding, completing or changing a task, so several can be handled in a row.
        /// </summary>
        public bool KeepOpenAfterAction { get; set; } = true;

        /// <summary>
        ///     The maximum number of task rows shown.
        /// </summary>
        public int MaxResults { get; set; } = 30;

        /// <summary>
        ///     The languages quick add reads lines in, as comma-separated codes such as "de, en". Empty uses the Windows display and
        ///     format languages plus English. Sent as Accept-Language; the server adds the account's own language when it is not
        ///     "system".
        /// </summary>
        public string QuickAddLanguages { get; set; } = string.Empty;

        /// <summary>
        ///     Includes finished tasks in the search results.
        /// </summary>
        public bool SearchCompleted { get; set; }

        /// <summary>
        ///     The base URL of the OpenTodo server, for example https://todo.example.com.
        /// </summary>
        public string ServerUrl { get; set; } = string.Empty;

        #endregion

        #region Public Methods

        #region GetQuickAddLanguages

        /// <summary>
        ///     Returns the quick-add languages: the configured ones, or the Windows display and format languages plus English.
        /// </summary>
        /// <returns>Distinct two-letter (or region) language codes, English always included.</returns>
        public IReadOnlyList<string> GetQuickAddLanguages()
        {
            var configured = QuickAddLanguages
                .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            if (configured is not { Count: > 0 })
                configured = [CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, CultureInfo.CurrentCulture.TwoLetterISOLanguageName];

            configured.Add("en");
            return configured.Where(code => code.Length > 0 && code != "iv").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        #endregion

        #region IsConfigured

        /// <summary>
        ///     Tells whether the server URL and token are set.
        /// </summary>
        /// <returns>True if both values are present.</returns>
        public bool IsConfigured() => !string.IsNullOrWhiteSpace(ServerUrl) && !string.IsNullOrWhiteSpace(ApiToken);

        #endregion

        #endregion
    }
}
