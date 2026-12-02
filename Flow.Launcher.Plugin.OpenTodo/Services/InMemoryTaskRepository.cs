using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Keeps tasks, projects and labels in memory for <see cref="Settings.CacheSeconds" />. An outdated state is still returned
    ///     at once while a fresh one loads in the background, so typing never waits for the network once something is loaded.
    /// </summary>
    public class InMemoryTaskRepository : ITaskRepository
    {
        #region Private Fields

        /// <summary>
        ///     The API client.
        /// </summary>
        private readonly IOpenTodoClient _client;

        /// <summary>
        ///     Returns the current time; replaceable in tests.
        /// </summary>
        private readonly Func<DateTimeOffset> _clock;

        /// <summary>
        ///     Guards <see cref="_loading" /> and <see cref="_snapshot" />.
        /// </summary>
        private readonly Lock _lock = new();

        /// <summary>
        ///     Receives errors of background loads, which nobody awaits.
        /// </summary>
        private readonly Action<Exception>? _logError;

        /// <summary>
        ///     The settings with the cache time.
        /// </summary>
        private readonly Settings _settings;

        /// <summary>
        ///     The running load, shared by all callers, or null.
        /// </summary>
        private Task<TaskSnapshot>? _loading;

        /// <summary>
        ///     The last loaded state, or null before the first load.
        /// </summary>
        private TaskSnapshot? _snapshot;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the repository.
        /// </summary>
        /// <param name="client">The API client.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="logError">Optional logger for background load errors.</param>
        /// <param name="clock">Optional clock, for tests.</param>
        public InMemoryTaskRepository(IOpenTodoClient client, Settings settings, Action<Exception>? logError = null, Func<DateTimeOffset>? clock = null)
        {
            _client = client;
            _settings = settings;
            _logError = logError;
            _clock = clock ?? (() => DateTimeOffset.Now);
        }

        #endregion

        #region Public Methods

        #region ApplyLabel

        /// <inheritdoc />
        public void ApplyLabel(LabelItem label)
        {
            lock (_lock)
                _snapshot = _snapshot?.WithLabel(label);
        }

        #endregion

        #region ApplyTask

        /// <inheritdoc />
        public void ApplyTask(TaskItem task)
        {
            lock (_lock)
                _snapshot = _snapshot?.WithTask(task);
        }

        #endregion

        #region GetSnapshotAsync

        /// <inheritdoc />
        public async Task<TaskSnapshot> GetSnapshotAsync(CancellationToken token)
        {
            TaskSnapshot? snapshot;
            lock (_lock)
                snapshot = _snapshot;

            if (snapshot is not null)
            {
                // Outdated: show it now and refresh in the background (StartLoad logs errors).
                if (_clock() - snapshot.LoadedAt >= TimeSpan.FromSeconds(Math.Max(0, _settings.CacheSeconds)))
                    _ = StartLoad();

                return snapshot;
            }

            // Nothing loaded yet: wait for the shared load, but let a new keystroke abandon the wait (not the load).
            return await StartLoad().WaitAsync(token);
        }

        #endregion

        #region Invalidate

        /// <inheritdoc />
        public void Invalidate()
        {
            lock (_lock)
                _snapshot = _snapshot is null ? null : _snapshot with { LoadedAt = DateTimeOffset.MinValue };
        }

        #endregion

        #region RemoveTask

        /// <inheritdoc />
        public void RemoveTask(string taskId)
        {
            lock (_lock)
                _snapshot = _snapshot?.WithoutTask(taskId);
        }

        #endregion

        #region Warmup

        /// <inheritdoc />
        public void Warmup() => _ = StartLoad();

        #endregion

        #endregion

        #region Private Methods

        #region LoadAsync

        /// <summary>
        ///     Loads tasks, projects and labels in parallel and stores the result.
        /// </summary>
        /// <returns>The new snapshot.</returns>
        private async Task<TaskSnapshot> LoadAsync()
        {
            // Not tied to a query's token: the result is shared and a keystroke must not throw away a nearly finished load.
            var tasks = _client.GetTasksAsync(CancellationToken.None);
            var projects = _client.GetProjectsAsync(CancellationToken.None);
            var labels = _client.GetLabelsAsync(CancellationToken.None);
            await Task.WhenAll(tasks, projects, labels);

            var snapshot = TaskSnapshot.Create(tasks.Result, projects.Result, labels.Result, _clock());
            lock (_lock)
                _snapshot = snapshot;

            return snapshot;
        }

        #endregion

        #region StartLoad

        /// <summary>
        ///     Starts a load unless one is running, and returns the running load.
        /// </summary>
        /// <returns>The load task.</returns>
        private Task<TaskSnapshot> StartLoad()
        {
            lock (_lock)
            {
                if (_loading is { IsCompleted: false }) return _loading;

                _loading = LoadAsync();
                _loading.ContinueWith(task => _logError?.Invoke(task.Exception!.GetBaseException()), CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                return _loading;
            }
        }

        #endregion

        #endregion
    }
}
