using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Model;

namespace Flow.Launcher.Plugin.OpenTodo.Results
{
    /// <summary>
    ///     Runs the network actions of result rows: shows the outcome as a Flow message, reports errors, and either closes Flow or
    ///     refreshes the list (<see cref="Settings.KeepOpenAfterAction" />).
    /// </summary>
    internal class ActionRunner
    {
        #region Nested ENUMS

        /// <summary>
        ///     What happens in Flow after a successful action when it stays open.
        /// </summary>
        public enum FollowUp
        {
            /// <summary>
            ///     Empties the query back to the keyword (after adding), ready for the next task.
            /// </summary>
            ClearQuery,

            /// <summary>
            ///     Runs the same query again, so the list shows the change.
            /// </summary>
            Requery,

            /// <summary>
            ///     Leaves the context menu and runs the query again.
            /// </summary>
            BackAndRequery
        }

        #endregion

        #region Constants + Static Fields

        /// <summary>
        ///     The title of Flow messages.
        /// </summary>
        public const string MessageTitle = "OpenTodo";

        #endregion

        #region Private Fields

        /// <summary>
        ///     The Flow API.
        /// </summary>
        private readonly IPublicAPI _api;

        /// <summary>
        ///     Returns the query prefix ("todo " or empty for a global keyword).
        /// </summary>
        private readonly Func<string> _keywordPrefix;

        /// <summary>
        ///     The settings.
        /// </summary>
        private readonly Settings _settings;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the runner.
        /// </summary>
        /// <param name="api">The Flow API.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="keywordPrefix">Returns the query prefix.</param>
        public ActionRunner(IPublicAPI api, Settings settings, Func<string> keywordPrefix)
        {
            _api = api;
            _settings = settings;
            _keywordPrefix = keywordPrefix;
        }

        #endregion

        #region Public Methods

        #region ChangeQuery

        /// <summary>
        ///     Replaces the query text after the keyword and runs it.
        /// </summary>
        /// <param name="search">The text after the keyword.</param>
        public void ChangeQuery(string search) => _api.ChangeQuery(_keywordPrefix() + search, true);

        #endregion

        #region Run

        /// <summary>
        ///     Creates an async row action that runs <paramref name="work" />, shows the message it returns and applies the follow-up.
        /// </summary>
        /// <param name="work">The action; returns the success message, or null for none.</param>
        /// <param name="followUp">What happens afterwards when Flow stays open.</param>
        /// <returns>The row action; true hides Flow.</returns>
        public Func<ActionContext, ValueTask<bool>> Run(Func<Task<string?>> work, FollowUp followUp) => async _ =>
        {
            try
            {
                var message = await work();
                if (!string.IsNullOrWhiteSpace(message)) _api.ShowMsg(MessageTitle, message, Icons.Main);
            }
            catch (Exception exception) when (exception is OpenTodoApiException or HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                _api.ShowMsgError(MessageTitle, ToUserText(exception));
                return false;
            }

            if (!_settings.KeepOpenAfterAction) return true;

            switch (followUp)
            {
                case FollowUp.ClearQuery:
                    ChangeQuery(string.Empty);
                    break;
                case FollowUp.BackAndRequery:
                    _api.BackToQueryResults();
                    _api.ReQuery();
                    break;
                default:
                    _api.ReQuery();
                    break;
            }

            return false;
        };

        #endregion

        #region ToUserText

        /// <summary>
        ///     Turns an exception into a short text for the user.
        /// </summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The text.</returns>
        public static string ToUserText(Exception exception) => exception switch
        {
            OpenTodoApiException api => api.ToUserText(),
            HttpRequestException => $"Cannot reach the OpenTodo server: {exception.Message}",
            TaskCanceledException => "The OpenTodo server did not answer in time.",
            _ => exception.Message
        };

        #endregion

        #endregion
    }
}
