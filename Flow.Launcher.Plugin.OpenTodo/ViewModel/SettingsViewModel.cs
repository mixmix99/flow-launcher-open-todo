using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Results;
using Flow.Launcher.Plugin.OpenTodo.Services;

namespace Flow.Launcher.Plugin.OpenTodo.ViewModel
{
    /// <summary>
    ///     The view model of the settings panel: the settings themselves, the list views to choose from and the connection test.
    /// </summary>
    public class SettingsViewModel : BaseModel
    {
        #region Nested Records

        /// <summary>
        ///     A list view with its display name, for the selection box.
        /// </summary>
        /// <param name="Value">The view.</param>
        /// <param name="Name">The display name.</param>
        public sealed record ViewOption(TaskView Value, string Name);

        #endregion

        #region Public Properties

        /// <summary>
        ///     The result of the last connection test.
        /// </summary>
        public string ConnectionStatus
        {
            get => _connectionStatus;
            private set
            {
                _connectionStatus = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        ///     The hint next to the language field: what an empty field means on this computer.
        /// </summary>
        public string LanguagesHint => $"Empty = Windows languages + English ({string.Join(", ", new Settings().GetQuickAddLanguages())})";

        /// <summary>
        ///     The settings the panel edits.
        /// </summary>
        public Settings Settings { get; }

        /// <summary>
        ///     The list views for the default view selection.
        /// </summary>
        public IReadOnlyList<ViewOption> TaskViews { get; } =
        [
            new(TaskView.TodayAndOverdue, "Today and overdue"),
            new(TaskView.Upcoming7Days, "Upcoming 7 days"),
            new(TaskView.AllOpen, "All open"),
            new(TaskView.Inbox, "Inbox")
        ];

        #endregion

        #region Private Fields

        /// <summary>
        ///     The API client, for the connection test.
        /// </summary>
        private readonly IOpenTodoClient _client;

        /// <summary>
        ///     The repository, reloaded after the connection changed.
        /// </summary>
        private readonly ITaskRepository _repository;

        /// <summary>
        ///     Saves the settings to Flow's storage.
        /// </summary>
        private readonly Action _save;

        /// <summary>
        ///     Backing field of <see cref="ConnectionStatus" />.
        /// </summary>
        private string _connectionStatus = string.Empty;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the view model.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="client">The API client.</param>
        /// <param name="repository">The repository.</param>
        /// <param name="save">Saves the settings.</param>
        public SettingsViewModel(Settings settings, IOpenTodoClient client, ITaskRepository repository, Action save)
        {
            Settings = settings;
            _client = client;
            _repository = repository;
            _save = save;
        }

        #endregion

        #region Public Methods

        #region Persist

        /// <summary>
        ///     Writes the settings to Flow's storage without reloading anything.
        /// </summary>
        public void Persist() => _save();

        #endregion

        #region Save

        /// <summary>
        ///     Saves the settings and reloads the tasks, so a changed server or token applies at once.
        /// </summary>
        public void Save()
        {
            _save();
            _repository.Invalidate();
            if (Settings.IsConfigured()) _repository.Warmup();
        }

        #endregion

        #region TestConnectionAsync

        /// <summary>
        ///     Saves the settings and checks server URL and token with <c>GET /api/v1/me</c>.
        /// </summary>
        public async Task TestConnectionAsync()
        {
            Save();
            if (!Settings.IsConfigured())
            {
                ConnectionStatus = "Enter the server URL and the API token first.";
                return;
            }

            ConnectionStatus = "Testing…";
            try
            {
                var me = await _client.GetMeAsync(CancellationToken.None);
                var scope = me["auth"]?["scope"]?.GetValue<string>();
                ConnectionStatus = scope is null ? "Connected." : $"Connected (token scope: {scope}).";
            }
            catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
            {
                ConnectionStatus = ActionRunner.ToUserText(exception);
            }
        }

        #endregion

        #endregion
    }
}
