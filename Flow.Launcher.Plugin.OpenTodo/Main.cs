using System.Windows.Controls;
using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Results;
using Flow.Launcher.Plugin.OpenTodo.Routing;
using Flow.Launcher.Plugin.OpenTodo.Services;
using Flow.Launcher.Plugin.OpenTodo.View;
using Flow.Launcher.Plugin.OpenTodo.ViewModel;

namespace Flow.Launcher.Plugin.OpenTodo
{
    /// <summary>
    ///     The OpenTodo plugin: adds tasks with OpenTodo's quick-add syntax and lists, searches and changes them.
    /// </summary>
    public class Main : IAsyncPlugin, IContextMenu, ISettingProvider, IAsyncReloadable, IResultUpdated, IDisposable
    {
        #region Constants + Static Fields

        /// <summary>
        ///     The log category of the plugin.
        /// </summary>
        private const string LogClass = nameof(Main);

        #endregion

        #region Public events

        /// <summary>
        ///     Raised when the parsed preview of a line arrives after the first rows were already shown.
        /// </summary>
        public event ResultUpdatedEventHandler? ResultsUpdated;

        #endregion

        #region Private Fields

        /// <summary>
        ///     The Flow API.
        /// </summary>
        private IPublicAPI _api = null!;

        /// <summary>
        ///     The API client.
        /// </summary>
        private OpenTodoClient _client = null!;

        /// <summary>
        ///     The plugin context.
        /// </summary>
        private PluginInitContext _context = null!;

        /// <summary>
        ///     Builds context menus.
        /// </summary>
        private ContextMenuFactory _contextMenu = null!;

        /// <summary>
        ///     The HTTP client, disposed with the plugin.
        /// </summary>
        private HttpClient _http = null!;

        /// <summary>
        ///     The quick-add service.
        /// </summary>
        private QuickAddService _quickAdd = null!;

        /// <summary>
        ///     The task repository.
        /// </summary>
        private ITaskRepository _repository = null!;

        /// <summary>
        ///     Builds query rows.
        /// </summary>
        private ResultFactory _results = null!;

        /// <summary>
        ///     The settings.
        /// </summary>
        private Settings _settings = null!;

        /// <summary>
        ///     The settings view model.
        /// </summary>
        private SettingsViewModel _viewModel = null!;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Releases the HTTP client.
        /// </summary>
        public void Dispose()
        {
            _http?.Dispose();
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Public Methods

        #region CreateSettingPanel

        /// <summary>
        ///     Creates the settings panel shown in Flow's plugin settings.
        /// </summary>
        /// <returns>The panel.</returns>
        public Control CreateSettingPanel() => new SettingsView(_viewModel);

        #endregion

        #region InitAsync

        /// <summary>
        ///     Loads the settings, wires the services and starts loading the tasks, so the first query is fast.
        /// </summary>
        /// <param name="context">The plugin context.</param>
        /// <returns>A completed task.</returns>
        public Task InitAsync(PluginInitContext context)
        {
            _context = context;
            _api = context.API;
            _settings = _api.LoadSettingJsonStorage<Settings>();

            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            _client = new OpenTodoClient(_http, _settings, message => _api.LogInfo(LogClass, message, nameof(OpenTodoClient)));
            _repository = new InMemoryTaskRepository(_client, _settings, exception => _api.LogException(LogClass, "Loading tasks failed", exception));
            _quickAdd = new QuickAddService(_client, _repository, _settings);

            var actions = new TaskActions(_client, _repository);
            var runner = new ActionRunner(_api, _settings, KeywordPrefix);
            _results = new ResultFactory(_api, _settings, _quickAdd, actions, runner);
            _contextMenu = new ContextMenuFactory(_api, _settings, actions, runner);
            _viewModel = new SettingsViewModel(_settings, _client, _repository, () => _api.SaveSettingJsonStorage<Settings>());

            if (_settings.IsConfigured()) _repository.Warmup();

            return Task.CompletedTask;
        }

        #endregion

        #region LoadContextMenus

        /// <summary>
        ///     Returns the context menu of a task row.
        /// </summary>
        /// <param name="selectedResult">The selected row.</param>
        /// <returns>The menu rows, empty for rows that are not tasks.</returns>
        public List<Result> LoadContextMenus(Result selectedResult) =>
            selectedResult.ContextData is TaskItem task ? _contextMenu.Build(task) : [];

        #endregion

        #region QueryAsync

        /// <summary>
        ///     Answers a query: the add row and list when empty, the add row with preview and matching tasks for text, and the edit
        ///     and move flows.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="token">Cancelled when the user types on.</param>
        /// <returns>The rows.</returns>
        public async Task<List<Result>> QueryAsync(Plugin.Query query, CancellationToken token)
        {
            if (!_settings.IsConfigured())
                return [_results.ErrorRow("Set up OpenTodo", "Enter the server URL and an API token in the plugin settings (Flow settings → Plugins → OpenTodo)", true)];

            try
            {
                return QueryRoute.Parse(query.Search) switch
                {
                    QueryRoute.Edit edit => await QueryEditAsync(query, edit, token),
                    QueryRoute.Move move => await QueryMoveAsync(move, token),
                    QueryRoute.FreeText text => await QueryFreeTextAsync(query, text.Text, token),
                    _ => await QueryListAsync(token)
                };
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return [];
            }
            catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                _api.LogException(LogClass, "Query failed", exception);
                return [_results.ErrorRow("OpenTodo is not available", ActionRunner.ToUserText(exception))];
            }
        }

        #endregion

        #region ReloadDataAsync

        /// <summary>
        ///     Marks the loaded tasks as outdated ("Reload plugin data" in Flow).
        /// </summary>
        /// <returns>A completed task.</returns>
        public Task ReloadDataAsync()
        {
            _repository.Invalidate();
            return Task.CompletedTask;
        }

        #endregion

        #endregion

        #region Private Methods

        #region BuildFreeTextRows

        /// <summary>
        ///     Builds the add row and the search rows. Once the line is parsed, the search uses the parsed title, so "Auto abholen
        ///     morgen" finds "Auto abholen".
        /// </summary>
        /// <param name="line">The typed text.</param>
        /// <param name="parsed">The parse result, or null while it is still being read.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <returns>The rows.</returns>
        private List<Result> BuildFreeTextRows(string line, QuickAddParseResult? parsed, TaskSnapshot snapshot)
        {
            var searchText = string.IsNullOrWhiteSpace(parsed?.Title) ? line : parsed.Title;
            return [_results.AddRow(line, parsed), .. SearchRows(searchText, snapshot)];
        }

        #endregion

        #region KeywordPrefix

        /// <summary>
        ///     Returns the text that starts a query of this plugin: the action keyword and a space, or nothing for a global keyword.
        /// </summary>
        /// <returns>The prefix.</returns>
        private string KeywordPrefix()
        {
            var keyword = _context.CurrentPluginMetadata.ActionKeywords?.FirstOrDefault() ?? _context.CurrentPluginMetadata.ActionKeyword;
            return string.IsNullOrWhiteSpace(keyword) || keyword == Plugin.Query.GlobalPluginWildcardSign ? string.Empty : $"{keyword} ";
        }

        #endregion

        #region PickTaskRows

        /// <summary>
        ///     <c>edit:</c> or <c>move:</c> without a task id: the tasks to pick from, the configured list while nothing is typed,
        ///     otherwise the tasks matching the text.
        /// </summary>
        /// <param name="search">The text after the prefix.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="forEdit">True for edit, false for move.</param>
        /// <returns>The rows.</returns>
        private List<Result> PickTaskRows(string search, TaskSnapshot snapshot, bool forEdit)
        {
            var tasks = string.IsNullOrWhiteSpace(search)
                ? TaskFilter.ForView(snapshot.Tasks, _settings.DefaultView, DateTimeOffset.Now, _settings.IncludeCompleted, _settings.CompletedDays)
                    .Select(task => (task, (IList<int>?)null))
                : Search(search, snapshot).Select(hit => (hit.Task, hit.Highlight));

            return _results.PickTaskRows(tasks, snapshot, forEdit);
        }

        #endregion

        #region PushPreviewAsync

        /// <summary>
        ///     Waits for the parsed preview of a line and replaces the shown rows with it, unless the user typed on meanwhile.
        /// </summary>
        /// <param name="query">The query the rows belong to.</param>
        /// <param name="line">The typed line.</param>
        /// <param name="buildRows">Builds the full rows from the parse result.</param>
        /// <param name="buildErrorRows">Builds the rows when parsing failed.</param>
        /// <param name="token">The query's cancellation token.</param>
        private async Task PushPreviewAsync(Plugin.Query query, string line, Func<QuickAddParseResult, List<Result>> buildRows,
            Func<Exception, List<Result>> buildErrorRows, CancellationToken token)
        {
            List<Result> rows;
            try
            {
                var parsed = await _quickAdd.PreviewAsync(line, token);
                rows = buildRows(parsed);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException or TaskCanceledException)
            {
                _api.LogException(LogClass, "Quick-add parse failed", exception);
                rows = buildErrorRows(exception);
            }

            if (token.IsCancellationRequested) return;

            ResultsUpdated?.Invoke(this, new ResultUpdatedEventArgs { Query = query, Results = rows, Token = token });
        }

        #endregion

        #region QueryEditAsync

        /// <summary>
        ///     The edit flow: the update row with the parsed preview.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="edit">The route.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The rows.</returns>
        private async Task<List<Result>> QueryEditAsync(Plugin.Query query, QueryRoute.Edit edit, CancellationToken token)
        {
            var snapshot = await _repository.GetSnapshotAsync(token);
            if (edit.TaskId.Length == 0) return PickTaskRows(edit.Text, snapshot, true);
            if (snapshot.FindByIdPrefix(edit.TaskId) is not { } task)
                return [_results.ErrorRow("Task not found", $"No single task has an id starting with \"{edit.TaskId}\"")];

            if (string.IsNullOrWhiteSpace(edit.Text)) return [_results.UpdateRow(task, string.Empty, null)];
            if (_quickAdd.TryGetCached(edit.Text, out var cached)) return [_results.UpdateRow(task, edit.Text, cached)];

            _ = PushPreviewAsync(query, edit.Text,
                parsed => [_results.UpdateRow(task, edit.Text, parsed)],
                exception => [_results.UpdateRow(task, edit.Text, null), _results.ErrorRow("Preview not available", ActionRunner.ToUserText(exception))],
                token);

            return [_results.UpdateRow(task, edit.Text, null)];
        }

        #endregion

        #region QueryFreeTextAsync

        /// <summary>
        ///     Free text: the add row (with the parsed preview once it arrives) and the tasks matching the text.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="line">The typed text.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The first rows; the preview follows through <see cref="ResultsUpdated" />.</returns>
        private async Task<List<Result>> QueryFreeTextAsync(Plugin.Query query, string line, CancellationToken token)
        {
            var snapshot = await _repository.GetSnapshotAsync(token);

            if (_quickAdd.TryGetCached(line, out var cached)) return BuildFreeTextRows(line, cached, snapshot);

            _ = PushPreviewAsync(query, line,
                parsed => BuildFreeTextRows(line, parsed, snapshot),
                exception => [_results.AddRow(line, null), _results.ErrorRow("Preview not available", ActionRunner.ToUserText(exception)), .. SearchRows(line, snapshot)],
                token);

            return BuildFreeTextRows(line, null, snapshot);
        }

        #endregion

        #region QueryListAsync

        /// <summary>
        ///     Nothing typed: the "Add new todo" row, the "Open OpenTodo" row and the configured list.
        /// </summary>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The rows.</returns>
        private async Task<List<Result>> QueryListAsync(CancellationToken token)
        {
            var snapshot = await _repository.GetSnapshotAsync(token);
            var tasks = TaskFilter.ForView(snapshot.Tasks, _settings.DefaultView, DateTimeOffset.Now, _settings.IncludeCompleted, _settings.CompletedDays);

            return [_results.AddNewRow(), _results.OpenAppRow(), .. _results.TaskRows(tasks.Select(task => (task, (IList<int>?)null)), snapshot)];
        }

        #endregion

        #region QueryMoveAsync

        /// <summary>
        ///     The move flow: the projects to pick from.
        /// </summary>
        /// <param name="move">The route.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The rows.</returns>
        private async Task<List<Result>> QueryMoveAsync(QueryRoute.Move move, CancellationToken token)
        {
            var snapshot = await _repository.GetSnapshotAsync(token);
            if (move.TaskId.Length == 0) return PickTaskRows(move.Filter, snapshot, false);
            if (snapshot.FindByIdPrefix(move.TaskId) is not { } task)
                return [_results.ErrorRow("Task not found", $"No single task has an id starting with \"{move.TaskId}\"")];

            var rows = _results.ProjectRows(task, snapshot, move.Filter);
            return rows is { Count: > 0 } ? rows : [_results.ErrorRow("No project matches", $"No project name matches \"{move.Filter}\"")];
        }

        #endregion

        #region Search

        /// <summary>
        ///     The tasks matching a text, using Flow's fuzzy search.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <returns>The hits, best first.</returns>
        private IEnumerable<TaskSearch.Hit> Search(string text, TaskSnapshot snapshot) =>
            TaskSearch.Search(snapshot, text, _settings.SearchCompleted, (search, candidate) =>
            {
                var match = _api.FuzzySearch(search, candidate);
                return new TaskSearch.Match(match.Success, match.Score, match.MatchData);
            });

        #endregion

        #region SearchRows

        /// <summary>
        ///     The task rows matching a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <returns>The rows.</returns>
        private List<Result> SearchRows(string text, TaskSnapshot snapshot) =>
            _results.TaskRows(Search(text, snapshot).Select(hit => (hit.Task, hit.Highlight)), snapshot);

        #endregion

        #endregion
    }
}
