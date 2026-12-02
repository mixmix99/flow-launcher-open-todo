using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Services;

namespace Flow.Launcher.Plugin.OpenTodo.Tests
{
    /// <summary>
    ///     Tests of the list views and the overdue rule.
    /// </summary>
    public class TaskFilterTests
    {
        #region Constants + Static Fields

        /// <summary>
        ///     "Now" of all tests: 2 December 2026, 18:00 local time.
        /// </summary>
        private static readonly DateTimeOffset Now = new(new DateTime(2026, 12, 2, 18, 0, 0, DateTimeKind.Local));

        #endregion

        #region Public Methods

        #region Completed_ShownWithinDays

        /// <summary>
        ///     Finished tasks follow the open ones, only within the configured days.
        /// </summary>
        [Fact]
        public void Completed_ShownWithinDays()
        {
            var open = Task("open", "2026-12-02");
            var recent = Task("recent", null, completedAt: Now.AddDays(-1));
            var old = Task("old", null, completedAt: Now.AddDays(-10));

            var result = TaskFilter.ForView([old, recent, open], TaskView.AllOpen, Now, includeCompleted: true, completedDays: 3);

            Assert.Equal(["open", "recent"], result.Select(task => task.Id));
        }

        #endregion

        #region Inbox_OnlyWithoutProject

        /// <summary>
        ///     The Inbox shows open tasks without a project.
        /// </summary>
        [Fact]
        public void Inbox_OnlyWithoutProject()
        {
            var inbox = Task("inbox", null);
            var project = Task("project", null);
            project.ProjectId = "p1";

            var result = TaskFilter.ForView([inbox, project], TaskView.Inbox, Now, false, 0);

            Assert.Equal(["inbox"], result.Select(task => task.Id));
        }

        #endregion

        #region IsOverdue_UsesTimeToday

        /// <summary>
        ///     A task due today is overdue only once its time has passed.
        /// </summary>
        [Fact]
        public void IsOverdue_UsesTimeToday()
        {
            Assert.True(TaskFilter.IsOverdue(Task("a", "2026-12-01"), Now));
            Assert.True(TaskFilter.IsOverdue(Task("b", "2026-12-02", "09:00"), Now));
            Assert.False(TaskFilter.IsOverdue(Task("c", "2026-12-02", "20:00"), Now));
            Assert.False(TaskFilter.IsOverdue(Task("d", "2026-12-02"), Now));
            Assert.False(TaskFilter.IsOverdue(Task("e", "2026-12-01", completedAt: Now), Now));
        }

        #endregion

        #region TodayAndOverdue_SortsByDateTimePriority

        /// <summary>
        ///     Today+Overdue keeps open tasks due today or earlier, sorted by date, time and priority; deleted ones are left out.
        /// </summary>
        [Fact]
        public void TodayAndOverdue_SortsByDateTimePriority()
        {
            var overdue = Task("overdue", "2026-11-30");
            var todayLow = Task("todayLow", "2026-12-02");
            var todayHigh = Task("todayHigh", "2026-12-02");
            todayHigh.Priority = 1;
            var todayTimed = Task("todayTimed", "2026-12-02", "08:00");
            var tomorrow = Task("tomorrow", "2026-12-03");
            var undated = Task("undated", null);
            var deleted = Task("deleted", "2026-12-02");
            deleted.DeletedAt = 1;
            var done = Task("done", "2026-12-02", completedAt: Now);

            var result = TaskFilter.ForView([undated, tomorrow, todayLow, deleted, todayHigh, done, todayTimed, overdue], TaskView.TodayAndOverdue, Now, false, 0);

            Assert.Equal(["overdue", "todayTimed", "todayHigh", "todayLow"], result.Select(task => task.Id));
        }

        #endregion

        #region Upcoming_IncludesSevenDays

        /// <summary>
        ///     Upcoming covers overdue tasks and the next seven days.
        /// </summary>
        [Fact]
        public void Upcoming_IncludesSevenDays()
        {
            var result = TaskFilter.ForView([Task("in7", "2026-12-09"), Task("in8", "2026-12-10"), Task("past", "2026-11-01")], TaskView.Upcoming7Days, Now, false, 0);

            Assert.Equal(["past", "in7"], result.Select(task => task.Id));
        }

        #endregion

        #endregion

        #region Private Methods

        #region Task

        /// <summary>
        ///     Creates a task.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <param name="date">The due date, or null.</param>
        /// <param name="time">The due time, or null.</param>
        /// <param name="completedAt">When it was finished, or null.</param>
        /// <returns>The task.</returns>
        private static TaskItem Task(string id, string? date, string? time = null, DateTimeOffset? completedAt = null) => new()
        {
            Id = id,
            Title = id,
            Due = date is null ? null : new DueInfo { Date = date, Time = time },
            CompletedAt = completedAt?.ToUnixTimeMilliseconds()
        };

        #endregion

        #endregion
    }
}
