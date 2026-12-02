using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     One loaded state of the account: tasks, projects and labels, and when it was loaded.
    /// </summary>
    /// <param name="Tasks">All tasks the API returned.</param>
    /// <param name="Projects">The projects by id.</param>
    /// <param name="Labels">The labels by id.</param>
    /// <param name="LoadedAt">When the state was loaded from the server.</param>
    public sealed record TaskSnapshot(
        IReadOnlyList<TaskItem> Tasks,
        IReadOnlyDictionary<string, ProjectItem> Projects,
        IReadOnlyDictionary<string, LabelItem> Labels,
        DateTimeOffset LoadedAt)
    {
        #region Public Methods

        #region Create

        /// <summary>
        ///     Builds a snapshot from the raw API lists, leaving out deleted projects and labels.
        /// </summary>
        /// <param name="tasks">The tasks.</param>
        /// <param name="projects">The projects.</param>
        /// <param name="labels">The labels.</param>
        /// <param name="loadedAt">When the lists were loaded.</param>
        /// <returns>The snapshot.</returns>
        public static TaskSnapshot Create(IEnumerable<TaskItem> tasks, IEnumerable<ProjectItem> projects, IEnumerable<LabelItem> labels, DateTimeOffset loadedAt) =>
            new(
                tasks.ToList(),
                projects.Where(project => project.DeletedAt is null).GroupBy(project => project.Id).ToDictionary(group => group.Key, group => group.First()),
                labels.Where(label => label.DeletedAt is null).GroupBy(label => label.Id).ToDictionary(group => group.Key, group => group.First()),
                loadedAt);

        #endregion

        #region FindByIdPrefix

        /// <summary>
        ///     Finds the task whose id starts with the given prefix (the short id used in <c>edit:</c> and <c>move:</c> queries).
        /// </summary>
        /// <param name="idPrefix">The id or its beginning.</param>
        /// <returns>The task, or null if none or more than one matches.</returns>
        public TaskItem? FindByIdPrefix(string idPrefix)
        {
            if (string.IsNullOrWhiteSpace(idPrefix)) return null;

            var matches = Tasks.Where(task => task.Id.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        #endregion

        #region GetLabelNames

        /// <summary>
        ///     Returns the names of the task's labels that are known.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <returns>The label names.</returns>
        public IEnumerable<string> GetLabelNames(TaskItem task) =>
            task.Labels.Select(id => Labels.TryGetValue(id, out var label) ? label.Name : null).OfType<string>();

        #endregion

        #region GetProjectName

        /// <summary>
        ///     Returns the name of the task's project.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <returns>The project name, or null for the Inbox or an unknown project.</returns>
        public string? GetProjectName(TaskItem task) =>
            task.ProjectId is not null && Projects.TryGetValue(task.ProjectId, out var project) ? project.Name : null;

        #endregion

        #region WithLabel

        /// <summary>
        ///     Returns a copy with the label added or replaced.
        /// </summary>
        /// <param name="label">The label.</param>
        /// <returns>The new snapshot.</returns>
        public TaskSnapshot WithLabel(LabelItem label)
        {
            var labels = Labels.ToDictionary(pair => pair.Key, pair => pair.Value);
            labels[label.Id] = label;
            return this with { Labels = labels };
        }

        #endregion

        #region WithoutTask

        /// <summary>
        ///     Returns a copy without the task.
        /// </summary>
        /// <param name="taskId">The task id.</param>
        /// <returns>The new snapshot.</returns>
        public TaskSnapshot WithoutTask(string taskId) => this with { Tasks = Tasks.Where(task => task.Id != taskId).ToList() };

        #endregion

        #region WithTask

        /// <summary>
        ///     Returns a copy with the task added or replaced (matched by id).
        /// </summary>
        /// <param name="task">The task as the server returned it.</param>
        /// <returns>The new snapshot.</returns>
        public TaskSnapshot WithTask(TaskItem task)
        {
            var tasks = Tasks.Where(existing => existing.Id != task.Id).ToList();
            tasks.Add(task);
            return this with { Tasks = tasks };
        }

        #endregion

        #endregion
    }
}
