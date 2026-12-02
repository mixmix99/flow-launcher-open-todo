namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     A label as returned by <c>GET /api/v1/labels</c>.
    /// </summary>
    public class LabelItem
    {
        #region Public Properties

        /// <summary>
        ///     When the label was deleted, in Unix milliseconds, or null.
        /// </summary>
        public long? DeletedAt { get; set; }

        /// <summary>
        ///     The label's id.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        ///     The label's name.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        #endregion
    }
}
