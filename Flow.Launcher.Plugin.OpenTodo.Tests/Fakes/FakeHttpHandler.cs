using System.Net;
using System.Text;

namespace Flow.Launcher.Plugin.OpenTodo.Tests.Fakes
{
    /// <summary>
    ///     Answers HTTP requests with a canned response and records what was sent.
    /// </summary>
    internal sealed class FakeHttpHandler : HttpMessageHandler
    {
        #region Public Properties

        /// <summary>
        ///     The body of the last request, or null.
        /// </summary>
        public string? LastBody { get; private set; }

        /// <summary>
        ///     The last request.
        /// </summary>
        public HttpRequestMessage? LastRequest { get; private set; }

        /// <summary>
        ///     The body to answer with.
        /// </summary>
        public string ResponseBody { get; set; } = "{}";

        /// <summary>
        ///     The status to answer with.
        /// </summary>
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        #endregion

        #region Override Members

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(Status) { Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json") };
        }

        #endregion
    }
}
