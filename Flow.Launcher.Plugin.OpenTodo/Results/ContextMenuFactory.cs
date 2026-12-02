using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Routing;
using Flow.Launcher.Plugin.OpenTodo.Services;

namespace Flow.Launcher.Plugin.OpenTodo.Results
{
    /// <summary>
    ///     Builds the context menu of a task row (Shift+Enter): finish, reschedule, priority, edit, move, trash, open, copy.
    /// </summary>
    internal class ContextMenuFactory
    {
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
        ///     Returns the current time; replaceable in tests.
        /// </summary>
        private readonly Func<DateTime> _clock;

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
        /// <param name="actions">The task actions.</param>
        /// <param name="runner">The action runner.</param>
        /// <param name="clock">Optional clock, for tests.</param>
        public ContextMenuFactory(IPublicAPI api, Settings settings, TaskActions actions, ActionRunner runner, Func<DateTime>? clock = null)
        {
            _api = api;
            _settings = settings;
            _actions = actions;
            _runner = runner;
            _clock = clock ?? (() => DateTime.Now);
        }

        #endregion

        #region Public Methods

        #region Build

        /// <summary>
        ///     Builds the context menu rows of a task.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <returns>The rows, in display order.</returns>
        public List<Result> Build(TaskItem task)
        {
            var today = DateOnly.FromDateTime(_clock());
            var rows = new List<Result>();

            if (task.IsCompleted())
                rows.Add(Row("Reopen", "Mark the task as open again", "\uE7A7", async () =>
                {
                    await _actions.ReopenAsync(task, CancellationToken.None);
                    return $"Reopened \"{task.Title}\"";
                }));
            else
                rows.Add(Row("Complete", "Mark the task as done", "\uE73E", async () =>
                {
                    await _actions.CompleteAsync(task, CancellationToken.None);
                    return $"Done: \"{task.Title}\"";
                }));

            rows.Add(RescheduleRow(task, "Today", today));
            rows.Add(RescheduleRow(task, "Tomorrow", today.AddDays(1)));
            rows.Add(RescheduleRow(task, "Next week", NextWeekStart(today)));
            if (task.Due is not null) rows.Add(RescheduleRow(task, "No date", null));

            for (var priority = 1; priority <= 4; priority++)
            {
                if (priority == task.Priority) continue;

                var value = priority;
                var label = value == 4 ? "No priority (p4)" : $"Priority p{value}";
                rows.Add(Row(label, $"Set the priority of \"{task.Title}\"", "\uE7C1", async () =>
                {
                    await _actions.SetPriorityAsync(task, value, CancellationToken.None);
                    return $"\"{task.Title}\" is now p{value}";
                }));
            }
            rows.Add(QueryRow("Edit…", "Retype title, date, #project, @label or priority with quick-add syntax", "\uE70F",
                QueryRoute.ForEdit(task.Id, task.Title)));
            rows.Add(QueryRow("Move to project…", "Pick the project by typing its name", "\uE8DE", QueryRoute.ForMove(task.Id)));

            rows.Add(Row("Move to trash", "Can be restored in the OpenTodo app", "\uE74D", async () =>
            {
                await _actions.TrashAsync(task, CancellationToken.None);
                return $"Moved \"{task.Title}\" to the trash";
            }));

            rows.Add(new Result
            {
                Title = "Open in browser",
                SubTitle = "Open the task in the OpenTodo web app (Ctrl+Enter on the task does the same)",
                IcoPath = Icons.Main,
                Glyph = Icons.Glyph("\uE8A7"),
                Action = _ =>
                {
                    _api.OpenUrl($"{_settings.ServerUrl.Trim().TrimEnd('/')}/task/{Uri.EscapeDataString(task.Id)}");
                    return true;
                }
            });

            rows.Add(new Result
            {
                Title = "Copy title",
                SubTitle = task.Title,
                IcoPath = Icons.Main,
                Glyph = Icons.Glyph("\uE8C8"),
                Action = _ =>
                {
                    _api.CopyToClipboard(task.Title);
                    return true;
                }
            });

            return rows;
        }

        #endregion

        #endregion

        #region Internal Methods

        #region NextWeekStart

        /// <summary>
        ///     Returns the Monday of next week.
        /// </summary>
        /// <param name="today">The local date.</param>
        /// <returns>The date.</returns>
        internal static DateOnly NextWeekStart(DateOnly today)
        {
            var daysUntilMonday = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
            return today.AddDays(daysUntilMonday == 0 ? 7 : daysUntilMonday);
        }

        #endregion

        #endregion

        #region Private Methods

        #region QueryRow

        /// <summary>
        ///     A row that puts a new query into the box (for edit and move, which need more input).
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="subTitle">The subtitle.</param>
        /// <param name="glyph">The glyph character.</param>
        /// <param name="search">The text after the keyword.</param>
        /// <returns>The row.</returns>
        private Result QueryRow(string title, string subTitle, string glyph, string search) => new()
        {
            Title = title,
            SubTitle = subTitle,
            IcoPath = Icons.Main,
            Glyph = Icons.Glyph(glyph),
            Action = _ =>
            {
                _api.BackToQueryResults();
                _runner.ChangeQuery(search);
                return false;
            }
        };

        #endregion

        #region RescheduleRow

        /// <summary>
        ///     A row that sets the due date.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="label">The label, for example "Tomorrow".</param>
        /// <param name="date">The date, or null to remove it.</param>
        /// <returns>The row.</returns>
        private Result RescheduleRow(TaskItem task, string label, DateOnly? date)
        {
            var today = DateOnly.FromDateTime(_clock());
            var subTitle = date is { } day ? $"Due {TaskFormatter.FormatDate(day, today)} ({day:d})" : "Remove the due date";

            return Row(label, subTitle, "\uE787", async () =>
            {
                await _actions.RescheduleAsync(task, date, CancellationToken.None);
                return date is null ? $"\"{task.Title}\" has no date now" : $"\"{task.Title}\" is due {label.ToLowerInvariant()}";
            });
        }

        #endregion

        #region Row

        /// <summary>
        ///     A row that runs a change and goes back to the refreshed list.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="subTitle">The subtitle.</param>
        /// <param name="glyph">The glyph character.</param>
        /// <param name="work">The change; returns the success message.</param>
        /// <returns>The row.</returns>
        private Result Row(string title, string subTitle, string glyph, Func<Task<string?>> work) => new()
        {
            Title = title,
            SubTitle = subTitle,
            IcoPath = Icons.Main,
            Glyph = Icons.Glyph(glyph),
            AsyncAction = _runner.Run(work, ActionRunner.FollowUp.BackAndRequery)
        };

        #endregion

        #endregion
    }
}
