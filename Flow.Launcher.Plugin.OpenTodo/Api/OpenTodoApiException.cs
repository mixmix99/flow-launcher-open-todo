using System.Net;

namespace Flow.Launcher.Plugin.OpenTodo.Api
{
    /// <summary>
    ///     A failed OpenTodo API request, with the HTTP status and the stable error code of the error envelope.
    /// </summary>
    public class OpenTodoApiException : Exception
    {
        #region Public Properties

        /// <summary>
        ///     The stable error code from the error envelope (for example <c>rate_limited</c>), or empty if the body had none.
        /// </summary>
        public string Code { get; }

        /// <summary>
        ///     The HTTP status of the response.
        /// </summary>
        public HttpStatusCode StatusCode { get; }

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the exception.
        /// </summary>
        /// <param name="statusCode">The HTTP status of the response.</param>
        /// <param name="code">The stable error code.</param>
        /// <param name="message">The message shown to the user.</param>
        public OpenTodoApiException(HttpStatusCode statusCode, string code, string message) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
        }

        #endregion

        #region Public Methods

        #region ToUserText

        /// <summary>
        ///     Returns a short explanation for the user, with a hint for the common error codes.
        /// </summary>
        /// <returns>The text to show in Flow Launcher.</returns>
        public string ToUserText() => StatusCode switch
        {
            HttpStatusCode.Unauthorized => "The API token was refused. Check it in the plugin settings.",
            HttpStatusCode.Forbidden when Code == "insufficient_scope" => "The API token may only read. Create a token with full access.",
            HttpStatusCode.TooManyRequests => "Too many requests to OpenTodo (the quick-add parser allows 60 per minute). Wait a moment.",
            HttpStatusCode.NotFound => "Not found on the server. The task may have been deleted.",
            _ => string.IsNullOrWhiteSpace(Code) ? $"OpenTodo answered {(int)StatusCode}: {Message}" : $"OpenTodo answered {Code}: {Message}"
        };

        #endregion

        #endregion
    }
}
