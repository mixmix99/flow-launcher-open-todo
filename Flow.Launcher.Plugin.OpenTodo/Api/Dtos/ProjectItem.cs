namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     A project as returned by <c>GET /api/v1/projects</c>.
    /// </summary>
    public class ProjectItem
    {
        #region Public Properties

        /// <summary>
        ///     Archived projects are hidden from the move menu.
        /// </summary>
        public bool Archived { get; set; }

        /// <summary>
        ///     When the project was deleted, in Unix milliseconds, or null.
        /// </summary>
        public long? DeletedAt { get; set; }

        /// <summary>
        ///     The project's id.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        ///     The project's name.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        ///     The parent project id for sub-projects, or null.
        /// </summary>
        public string? ParentId { get; set; }

        /// <summary>
        ///     The sort order among sibling projects.
        /// </summary>
        public double Position { get; set; }

        #endregion
    }
}
