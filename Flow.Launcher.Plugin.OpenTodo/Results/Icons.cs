namespace Flow.Launcher.Plugin.OpenTodo.Results
{
    /// <summary>
    ///     Icon paths (relative to the plugin folder) and Segoe Fluent glyphs used by the result rows. Flow shows the glyph when glyph
    ///     icons are enabled and the image otherwise.
    /// </summary>
    internal static class Icons
    {
        #region Constants + Static Fields

        /// <summary>
        ///     The image of the add and update rows.
        /// </summary>
        public const string Add = "Images\\add.png";

        /// <summary>
        ///     The image of finished tasks.
        /// </summary>
        public const string Done = "Images\\done.png";

        /// <summary>
        ///     The image of error rows.
        /// </summary>
        public const string Error = "Images\\error.png";

        /// <summary>
        ///     The plugin's main image, used for open tasks and actions.
        /// </summary>
        public const string Main = "Images\\icon.png";

        /// <summary>
        ///     The font family of the glyphs.
        /// </summary>
        private const string GlyphFont = "/Resources/#Segoe Fluent Icons";

        #endregion

        #region Public Methods

        #region Glyph

        /// <summary>
        ///     Creates a Segoe Fluent glyph.
        /// </summary>
        /// <param name="code">The glyph character, for example "\uE710".</param>
        /// <returns>The glyph.</returns>
        public static GlyphInfo Glyph(string code) => new(GlyphFont, code);

        #endregion

        #endregion
    }
}
