using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Routing;
using Flow.Launcher.Plugin.OpenTodo.Services;

namespace Flow.Launcher.Plugin.OpenTodo.Results
{
    /// <summary>
    ///     Builds the rows of a query: the add or update row on top, then the tasks.
    /// </summary>
    internal class ResultFactory
    {
        #region Constants + Static Fields

        /// <summary>
        ///     The score of the add/update row; far above the tasks so it always stays first.
        /// </summary>
        public const int TopScore = 1_000_000;

        /// <summary>
        ///     The score of the first task row; each following row gets one less.
        /// </summary>
        private const int TaskBaseScore = 100_000;

        #endregion

        #region Private Fields

        /// <summary>
        ///     The task actions.
        /// </summary>
        private readonly TaskActions _actions;

        /// <summary>
        ///     The Flow API.
        /// </summary>
        private readonly IPublicAPI _api;

        /// <summary>
        ///     The quick-add service.
        /// </summary>
        private readonly QuickAddService _quickAdd;

        /// <summary>
        ///     Runs row actions.
        /// </summary>
        private readonly ActionRunner _runner;

        /// <summary>
        ///     The settings.
        /// </summary>
        private readonly Settings _settings;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the factory.
        /// </summary>
        /// <param name="api">The Flow API.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="quickAdd">The quick-add service.</param>
        /// <param name="actions">The task actions.</param>
        /// <param name="runner">The action runner.</param>
        public ResultFactory(IPublicAPI api, Settings settings, QuickAddService quickAdd, TaskActions actions, ActionRunner runner)
        {
            _api = api;
            _settings = settings;
            _quickAdd = quickAdd;
            _actions = actions;
            _runner = runner;
        }

        #endregion

        #region Public Methods

        #region AddNewRow

        /// <summary>
        ///     The first row when nothing is typed: a hint how to add, selecting it just puts the cursor after the keyword.
        /// </summary>
        /// <returns>The row.</returns>
        public Result AddNewRow() => new()
        {
            Title = "Add new todo",
            SubTitle = "Type it like in the app, e.g. \"Auto abholen morgen #Privat p1\"",
            IcoPath = Icons.Add,
            Glyph = Icons.Glyph("\uE710"),
            Score = TopScore,
            AddSelectedCount = false,
            Action = _ =>
            {
                _runner.ChangeQuery(string.Empty);
                return false;
            }
        };

        #endregion

        #region AddRow

        /// <summary>
        ///     The add row for a typed line: the parsed title and, once known, what the parser recognised.
        /// </summary>
        /// <param name="line">The typed line.</param>
        /// <param name="parsed">The parse result, or null while it is still being read.</param>
        /// <returns>The row.</returns>
        public Result AddRow(string line, QuickAddParseResult? parsed)
        {
            // One key per row: pressing Enter twice on the same row creates the task once.
            var idempotencyKey = Guid.NewGuid().ToString("N");
            var title = string.IsNullOrWhiteSpace(parsed?.Title) ? line : parsed.Title;

            return new Result
            {
                Title = $"Add: {title}",
                SubTitle = parsed is null ? "Reading date, project and labels…" : TaskFormatter.FormatPreview(parsed),
                IcoPath = Icons.Add,
                Glyph = Icons.Glyph("\uE710"),
                Score = TopScore,
                AddSelectedCount = false,
                AsyncAction = _runner.Run(async () =>
                {
                    var outcome = await _quickAdd.CreateAsync(line, idempotencyKey, CancellationToken.None);
                    return WithWarnings($"Added \"{outcome.Task.Title}\"", outcome.Warnings);
                }, ActionRunner.FollowUp.ClearQuery)
            };
        }

        #endregion

        #region ErrorRow

        /// <summary>
        ///     A row explaining a problem; selecting it opens the settings if <paramref name="openSettings" /> is set.
        /// </summary>
        /// <param name="title">The problem.</param>
        /// <param name="subTitle">The detail or hint.</param>
        /// <param name="openSettings">Opens Flow's settings on Enter.</param>
        /// <returns>The row.</returns>
        public Result ErrorRow(string title, string subTitle, bool openSettings = false) => new()
        {
            Title = title,
            SubTitle = subTitle,
            IcoPath = Icons.Error,
            Glyph = Icons.Glyph("\uE783"),
            Score = TopScore,
            AddSelectedCount = false,
            Action = _ =>
            {
                if (openSettings) _api.OpenSettingDialog();
                return openSettings;
            }
        };

        #endregion

        #region OpenAppRow

        /// <summary>
        ///     The second row when nothing is typed: opens the OpenTodo web app in the browser.
        /// </summary>
        /// <returns>The row.</returns>
        public Result OpenAppRow() => new()
        {
            Title = "Open OpenTodo",
            SubTitle = $"Open {_settings.ServerUrl.Trim().TrimEnd('/')} in the browser",
            IcoPath = Icons.Main,
            Glyph = Icons.Glyph("\uE8A7"),
            Score = TopScore - 1,
            AddSelectedCount = false,
            Action = _ =>
            {
                _api.OpenUrl(WebUrl(string.Empty));
                return true;
            }
        };

        #endregion

        #region PickTaskRows

        /// <summary>
        ///     The rows of <c>edit:</c> or <c>move:</c> without a task id: a hint, then the tasks to pick from. Enter on a task
        ///     continues with its edit or move query.
        /// </summary>
        /// <param name="tasks">The tasks with optional title highlights, in display order.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="forEdit">True for edit, false for move.</param>
        /// <returns>The rows, at most <see cref="Settings.MaxResults" /> tasks.</returns>
        public List<Result> PickTaskRows(IEnumerable<(TaskItem Task, IList<int>? Highlight)> tasks, TaskSnapshot snapshot, bool forEdit)
        {
            var verb = forEdit ? "edit" : "move";
            var now = DateTimeOffset.Now;
            var rows = new List<Result>
            {
                new()
                {
                    Title = $"Choose the task to {verb}",
                    SubTitle = "Type to search, Enter on a task continues",
                    IcoPath = Icons.Main,
                    Glyph = Icons.Glyph(forEdit ? "\uE70F" : "\uE8DE"),
                    Score = TopScore,
                    AddSelectedCount = false,
                    Action = _ => false
                }
            };

            rows.AddRange(tasks
                .Take(Math.Max(1, _settings.MaxResults))
                .Select((item, index) => new Result
                {
                    Title = item.Task.Title,
                    SubTitle = $"{(forEdit ? "Edit" : "Move")} · {TaskFormatter.FormatSubtitle(item.Task, snapshot, now)}",
                    IcoPath = item.Task.IsCompleted() ? Icons.Done : Icons.Main,
                    Glyph = Icons.Glyph(forEdit ? "\uE70F" : "\uE8DE"),
                    Score = TaskBaseScore - index,
                    TitleHighlightData = item.Highlight,
                    AddSelectedCount = false,
                    Action = _ =>
                    {
                        _runner.ChangeQuery(forEdit ? QueryRoute.ForEdit(item.Task.Id, item.Task.Title) : QueryRoute.ForMove(item.Task.Id));
                        return false;
                    }
                }));

            return rows;
        }

        #endregion

        #region ProjectRows

        /// <summary>
        ///     The rows of the move query: the Inbox and the projects matching the filter.
        /// </summary>
        /// <param name="task">The task to move.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="filter">Text to filter the projects by.</param>
        /// <returns>The rows.</returns>
        public List<Result> ProjectRows(TaskItem task, TaskSnapshot snapshot, string filter)
        {
            var targets = new List<(string? Id, string Name)> { (null, "Inbox") };
            targets.AddRange(snapshot.Projects.Values.Where(project => !project.Archived).OrderBy(project => project.Position).Select(project => ((string?)project.Id, project.Name)));

            var rows = new List<Result>();
            foreach (var (id, name) in targets)
            {
                var match = string.IsNullOrWhiteSpace(filter) ? null : _api.FuzzySearch(filter, name);
                if (match is { Success: false }) continue;

                var isCurrent = task.ProjectId == id;
                rows.Add(new Result
                {
                    Title = isCurrent ? $"{name} (current)" : name,
                    SubTitle = $"Move \"{task.Title}\" here",
                    IcoPath = Icons.Main,
                    Glyph = Icons.Glyph("\uE8DE"),
                    Score = TaskBaseScore - rows.Count + (match?.Score ?? 0),
                    TitleHighlightData = match?.MatchData,
                    AddSelectedCount = false,
                    AsyncAction = _runner.Run(async () =>
                    {
                        await _actions.MoveAsync(task, id, CancellationToken.None);
                        return $"Moved \"{task.Title}\" to {name}";
                    }, ActionRunner.FollowUp.ClearQuery)
                });
            }

            return rows;
        }

        #endregion

        #region TaskRows

        /// <summary>
        ///     The task rows, scored in the given order.
        /// </summary>
        /// <param name="tasks">The tasks with optional title highlights, in display order.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <returns>The rows, at most <see cref="Settings.MaxResults" />.</returns>
        public List<Result> TaskRows(IEnumerable<(TaskItem Task, IList<int>? Highlight)> tasks, TaskSnapshot snapshot)
        {
            var now = DateTimeOffset.Now;
            return tasks
                .Take(Math.Max(1, _settings.MaxResults))
                .Select((item, index) => TaskRow(item.Task, item.Highlight, snapshot, now, TaskBaseScore - index))
                .ToList();
        }

        #endregion

        #region UpdateRow

        /// <summary>
        ///     The update row of an edit query.
        /// </summary>
        /// <param name="task">The task to change.</param>
        /// <param name="line">The typed line, empty while nothing is typed yet.</param>
        /// <param name="parsed">The parse result, or null while it is still being read.</param>
        /// <returns>The row.</returns>
        public Result UpdateRow(TaskItem task, string line, QuickAddParseResult? parsed)
        {
            if (string.IsNullOrWhiteSpace(line))
                return new Result
                {
                    Title = $"Edit: {task.Title}",
                    SubTitle = "Type the new title, date, #project, @label or priority; what you leave out stays as it is",
                    IcoPath = Icons.Add,
                    Glyph = Icons.Glyph("\uE70F"),
                    Score = TopScore,
                    AddSelectedCount = false,
                    Action = _ => false
                };

            var title = string.IsNullOrWhiteSpace(parsed?.Title) ? task.Title : parsed.Title;
            return new Result
            {
                Title = $"Update: {title}",
                SubTitle = parsed is null ? "Reading date, project and labels…" : TaskFormatter.FormatPreview(parsed),
                IcoPath = Icons.Add,
                Glyph = Icons.Glyph("\uE70F"),
                Score = TopScore,
                AddSelectedCount = false,
                AsyncAction = _runner.Run(async () =>
                {
                    var outcome = await _quickAdd.UpdateAsync(task, line, CancellationToken.None);
                    return WithWarnings($"Updated \"{outcome.Task.Title}\"", outcome.Warnings);
                }, ActionRunner.FollowUp.ClearQuery)
            };
        }

        #endregion

        #endregion

        #region Private Methods

        #region OpenInBrowser

        /// <summary>
        ///     Opens the task in the OpenTodo web app.
        /// </summary>
        /// <param name="task">The task.</param>
        private void OpenInBrowser(TaskItem task) => _api.OpenUrl(WebUrl($"task/{Uri.EscapeDataString(task.Id)}"));

        #endregion

        #region WebUrl

        /// <summary>
        ///     Builds an address in the OpenTodo web app from the server URL.
        /// </summary>
        /// <param name="path">The path below the server, without a leading slash; empty for the start page.</param>
        /// <returns>The address.</returns>
        private string WebUrl(string path) => $"{_settings.ServerUrl.Trim().TrimEnd('/')}/{path}";

        #endregion

        #region TaskRow

        /// <summary>
        ///     One task row. Enter finishes the task (or opens it again), Ctrl+Enter opens it in the web app, Shift+Enter shows the
        ///     context menu.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="highlight">The matched title positions, or null.</param>
        /// <param name="snapshot">The loaded state.</param>
        /// <param name="now">The current time.</param>
        /// <param name="score">The row's score.</param>
        /// <returns>The row.</returns>
        private Result TaskRow(TaskItem task, IList<int>? highlight, TaskSnapshot snapshot, DateTimeOffset now, int score)
        {
            var completed = task.IsCompleted();
            var toggle = _runner.Run(async () =>
            {
                if (completed)
                {
                    await _actions.ReopenAsync(task, CancellationToken.None);
                    return $"Reopened \"{task.Title}\"";
                }

                var updated = await _actions.CompleteAsync(task, CancellationToken.None);
                return updated.IsCompleted() ? $"Done: \"{task.Title}\"" : $"Done: \"{task.Title}\", next on {updated.Due?.Date}";
            }, ActionRunner.FollowUp.Requery);

            return new Result
            {
                Title = task.Title,
                SubTitle = TaskFormatter.FormatSubtitle(task, snapshot, now),
                IcoPath = completed ? Icons.Done : Icons.Main,
                Glyph = Icons.Glyph(completed ? "\uE73E" : "\uE739"),
                Score = score,
                TitleHighlightData = highlight,
                AddSelectedCount = false,
                ContextData = task,
                CopyText = task.Title,
                AsyncAction = context =>
                {
                    if (!context.SpecialKeyState.CtrlPressed) return toggle(context);

                    OpenInBrowser(task);
                    return ValueTask.FromResult(true);
                }
            };
        }

        #endregion

        #region WithWarnings

        /// <summary>
        ///     Appends warnings to a success message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="warnings">The warnings.</param>
        /// <returns>The combined text.</returns>
        private static string WithWarnings(string message, IReadOnlyList<string> warnings) =>
            warnings is { Count: > 0 } ? $"{message}\n{string.Join("\n", warnings)}" : message;

        #endregion

        #endregion
    }
}
