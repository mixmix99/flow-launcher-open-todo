using System.Collections.Concurrent;
using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Previews, creates and updates tasks from a quick-add line, using OpenTodo's own parser on the server so the result is
    ///     the same as typing the line in the app (all of the account's languages, projects and labels).
    /// </summary>
    public class QuickAddService
    {
        #region Nested Records

        /// <summary>
        ///     The result of creating or updating a task.
        /// </summary>
        /// <param name="Task">The task as the server returned it.</param>
        /// <param name="Warnings">Follow-up steps that failed (labels, reminders, links); the task itself was saved.</param>
        public sealed record Outcome(TaskItem Task, IReadOnlyList<string> Warnings);

        #endregion

        #region Constants + Static Fields

        /// <summary>
        ///     The number of parse results kept before the cache is emptied.
        /// </summary>
        private const int MaxCacheEntries = 64;

        #endregion

        #region Private Fields

        /// <summary>
        ///     Parse results by line and minute (the parser's answer depends on the current date and time).
        /// </summary>
        private readonly ConcurrentDictionary<string, QuickAddParseResult> _cache = new();

        /// <summary>
        ///     The API client.
        /// </summary>
        private readonly IOpenTodoClient _client;

        /// <summary>
        ///     Returns the current local time; replaceable in tests.
        /// </summary>
        private readonly Func<DateTime> _clock;

        /// <summary>
        ///     The repository, updated with every saved task.
        /// </summary>
        private readonly ITaskRepository _repository;

        /// <summary>
        ///     The settings with the debounce time.
        /// </summary>
        private readonly Settings _settings;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the service.
        /// </summary>
        /// <param name="client">The API client.</param>
        /// <param name="repository">The repository.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="clock">Optional clock, for tests.</param>
        public QuickAddService(IOpenTodoClient client, ITaskRepository repository, Settings settings, Func<DateTime>? clock = null)
        {
            _client = client;
            _repository = repository;
            _settings = settings;
            _clock = clock ?? (() => DateTime.Now);
        }

        #endregion

        #region Public Methods

        #region CreateAsync

        /// <summary>
        ///     Creates a task from a line: parse, create missing labels, create the task, then add reminders and links.
        /// </summary>
        /// <param name="line">The typed line.</param>
        /// <param name="idempotencyKey">A key that makes pressing Enter twice create the task only once.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The created task and any warnings.</returns>
        public async Task<Outcome> CreateAsync(string line, string idempotencyKey, CancellationToken token)
        {
            var parsed = await ParseAsync(line, token);
            if (string.IsNullOrWhiteSpace(parsed.Title)) throw new InvalidOperationException("The line has no title left after reading it.");

            var warnings = new List<string>();
            var labelIds = await ResolveLabelIdsAsync(parsed, warnings, token);
            var body = QuickAddMapper.BuildTaskBody(parsed.Fields, parsed.Title, labelIds.Count > 0 ? labelIds : null);

            var task = await _client.CreateTaskAsync(body, idempotencyKey, token);
            _repository.ApplyTask(task);

            await PostFollowUpsAsync(task, parsed, warnings, token);
            return new Outcome(task, warnings);
        }

        #endregion

        #region ParseAsync

        /// <summary>
        ///     Parses a line on the server, or returns the cached result for the same line in the same minute.
        /// </summary>
        /// <param name="line">The typed line.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The parse result.</returns>
        public async Task<QuickAddParseResult> ParseAsync(string line, CancellationToken token)
        {
            var now = _clock();
            var key = CacheKey(line, now);
            if (_cache.TryGetValue(key, out var cached)) return cached;

            var parsed = await _client.ParseQuickAddAsync(line, now, token);

            if (_cache.Count >= MaxCacheEntries) _cache.Clear();
            _cache[key] = parsed;
            return parsed;
        }

        #endregion

        #region PreviewAsync

        /// <summary>
        ///     Waits until typing pauses (<see cref="Settings.DebounceMs" />), then parses the line. A new keystroke cancels the wait,
        ///     so the parser (60 calls per minute) is only asked for lines the user stopped at.
        /// </summary>
        /// <param name="line">The typed line.</param>
        /// <param name="token">The query's cancellation token.</param>
        /// <returns>The parse result.</returns>
        public async Task<QuickAddParseResult> PreviewAsync(string line, CancellationToken token)
        {
            if (TryGetCached(line, out var cached)) return cached!;

            await Task.Delay(Math.Max(0, _settings.DebounceMs), token);
            return await ParseAsync(line, token);
        }

        #endregion

        #region TryGetCached

        /// <summary>
        ///     Returns the cached parse result of a line, if this minute's result is known.
        /// </summary>
        /// <param name="line">The typed line.</param>
        /// <param name="parsed">The cached result.</param>
        /// <returns>True if a result was cached.</returns>
        public bool TryGetCached(string line, out QuickAddParseResult? parsed) => _cache.TryGetValue(CacheKey(line, _clock()), out parsed);

        #endregion

        #region UpdateAsync

        /// <summary>
        ///     Changes a task from a line: the new title and every field the line names; fields it does not name stay as they are,
        ///     and new labels are added to the existing ones.
        /// </summary>
        /// <param name="task">The task to change.</param>
        /// <param name="line">The typed line.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The changed task and any warnings.</returns>
        public async Task<Outcome> UpdateAsync(TaskItem task, string line, CancellationToken token)
        {
            var parsed = await ParseAsync(line, token);

            var warnings = new List<string>();
            var labelIds = await ResolveLabelIdsAsync(parsed, warnings, token);
            var mergedLabels = labelIds.Count > 0 ? task.Labels.Union(labelIds).ToList() : null;
            var body = QuickAddMapper.BuildTaskBody(parsed.Fields, parsed.Title, mergedLabels);

            var updated = await _client.UpdateTaskAsync(task.Id, body, token);
            _repository.ApplyTask(updated);

            await PostFollowUpsAsync(updated, parsed, warnings, token);
            return new Outcome(updated, warnings);
        }

        #endregion

        #endregion

        #region Private Methods

        #region CacheKey

        /// <summary>
        ///     Builds the cache key of a line at a moment.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="now">The moment.</param>
        /// <returns>The key.</returns>
        private static string CacheKey(string line, DateTime now) => $"{now:yyyyMMddHHmm}|{line.Trim()}";

        #endregion

        #region PostFollowUpsAsync

        /// <summary>
        ///     Adds the reminders and links the line named to the saved task; failures become warnings.
        /// </summary>
        /// <param name="task">The saved task.</param>
        /// <param name="parsed">The parse result.</param>
        /// <param name="warnings">Collects failures.</param>
        /// <param name="token">The cancellation token.</param>
        private async Task PostFollowUpsAsync(TaskItem task, QuickAddParseResult parsed, List<string> warnings, CancellationToken token)
        {
            foreach (var reminder in QuickAddMapper.BuildReminderBodies(parsed.Fields, task.Id, TimeZoneInfo.Local))
            {
                try
                {
                    await _client.CreateReminderAsync(reminder, token);
                }
                catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException)
                {
                    warnings.Add($"Reminder not saved: {exception.Message}");
                }
            }

            foreach (var link in QuickAddMapper.GetLinks(parsed.Fields))
            {
                try
                {
                    await _client.AddLinkAsync(task.Id, link, token);
                }
                catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException)
                {
                    warnings.Add($"Link not attached: {exception.Message}");
                }
            }
        }

        #endregion

        #region ResolveLabelIdsAsync

        /// <summary>
        ///     Returns the ids of the labels the line named, creating the ones that do not exist yet (as the app does on Enter).
        /// </summary>
        /// <param name="parsed">The parse result.</param>
        /// <param name="warnings">Collects labels that could not be created.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The label ids.</returns>
        private async Task<List<string>> ResolveLabelIdsAsync(QuickAddParseResult parsed, List<string> warnings, CancellationToken token)
        {
            var ids = new List<string>();
            foreach (var label in QuickAddMapper.GetLabels(parsed.Fields))
            {
                if (label.Id is not null)
                {
                    ids.Add(label.Id);
                    continue;
                }

                try
                {
                    var created = await _client.CreateLabelAsync(label.Name, token);
                    _repository.ApplyLabel(created);
                    ids.Add(created.Id);
                }
                catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException)
                {
                    warnings.Add($"Label @{label.Name} not created: {exception.Message}");
                }
            }

            return ids.Distinct().ToList();
        }

        #endregion

        #endregion
    }
}
