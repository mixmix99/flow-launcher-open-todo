using System.Globalization;

namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     A due date with optional wall-clock time and time zone. Without <see cref="Tz" /> the due is floating (the viewer's own day).
    /// </summary>
    public class DueInfo
    {
        #region Public Properties

        /// <summary>
        ///     The date as YYYY-MM-DD.
        /// </summary>
        public string Date { get; set; } = string.Empty;

        /// <summary>
        ///     The optional wall-clock time as HH:MM.
        /// </summary>
        public string? Time { get; set; }

        /// <summary>
        ///     The optional IANA time zone, only used together with <see cref="Time" />.
        /// </summary>
        public string? Tz { get; set; }

        #endregion

        #region Public Methods

        #region GetDate

        /// <summary>
        ///     Parses <see cref="Date" />.
        /// </summary>
        /// <returns>The date, or null if it is empty or malformed.</returns>
        public DateOnly? GetDate() =>
            DateOnly.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

        #endregion

        #region GetTime

        /// <summary>
        ///     Parses <see cref="Time" />.
        /// </summary>
        /// <returns>The time, or null if it is empty or malformed.</returns>
        public TimeOnly? GetTime() =>
            TimeOnly.TryParseExact(Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

        #endregion

        #endregion
    }
}
