using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;

namespace Flow.Launcher.Plugin.OpenTodo.Api
{
    /// <summary>
    ///     Calls the OpenTodo REST API (<c>{server}/api/v1</c>) with the bearer token from the settings.
    /// </summary>
    public class OpenTodoClient : IOpenTodoClient
    {
        #region Constants + Static Fields

        /// <summary>
        ///     JSON options matching the API's snake_case field names; null values are not sent.
        /// </summary>
        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        #endregion

        #region Private Fields

        /// <summary>
        ///     The HTTP client used for all requests.
        /// </summary>
        private readonly HttpClient _http;

        /// <summary>
        ///     Receives one log line per request with method, path, status and duration.
        /// </summary>
        private readonly Action<string>? _log;

        /// <summary>
        ///     The settings holding server URL and token; read on every request so changes apply at once.
        /// </summary>
        private readonly Settings _settings;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the client.
        /// </summary>
        /// <param name="http">The HTTP client.</param>
        /// <param name="settings">The settings with server URL and token.</param>
        /// <param name="log">Optional logger for request timings.</param>
        public OpenTodoClient(HttpClient http, Settings settings, Action<string>? log = null)
        {
            _http = http;
            _settings = settings;
            _log = log;
        }

        #endregion

        #region Public Methods

        #region AddLinkAsync

        /// <inheritdoc />
        public async Task AddLinkAsync(string taskId, string url, CancellationToken token)
        {
            using var _ = await SendAsync(HttpMethod.Post, $"tasks/{Uri.EscapeDataString(taskId)}/attachments", new JsonObject { ["url"] = url }, null, token);
        }

        #endregion

        #region CreateLabelAsync

        /// <inheritdoc />
        public async Task<LabelItem> CreateLabelAsync(string name, CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Post, "labels", new JsonObject { ["name"] = name }, null, token);
            return await ReadAsync<LabelItem>(response, token);
        }

        #endregion

        #region CreateReminderAsync

        /// <inheritdoc />
        public async Task CreateReminderAsync(JsonObject body, CancellationToken token)
        {
            using var _ = await SendAsync(HttpMethod.Post, "reminders", body, null, token);
        }

        #endregion

        #region CreateTaskAsync

        /// <inheritdoc />
        public async Task<TaskItem> CreateTaskAsync(JsonObject body, string? idempotencyKey, CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Post, "tasks", body, idempotencyKey, token);
            return await ReadAsync<TaskItem>(response, token);
        }

        #endregion

        #region DeleteTaskAsync

        /// <inheritdoc />
        public async Task DeleteTaskAsync(string id, CancellationToken token)
        {
            using var _ = await SendAsync(HttpMethod.Delete, $"tasks/{Uri.EscapeDataString(id)}", null, null, token);
        }

        #endregion

        #region GetLabelsAsync

        /// <inheritdoc />
        public async Task<List<LabelItem>> GetLabelsAsync(CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Get, "labels", null, null, token);
            return (await ReadAsync<LabelsEnvelope>(response, token)).Labels;
        }

        #endregion

        #region GetMeAsync

        /// <inheritdoc />
        public async Task<JsonObject> GetMeAsync(CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Get, "me", null, null, token);
            return await ReadAsync<JsonObject>(response, token);
        }

        #endregion

        #region GetProjectsAsync

        /// <inheritdoc />
        public async Task<List<ProjectItem>> GetProjectsAsync(CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Get, "projects", null, null, token);
            return (await ReadAsync<ProjectsEnvelope>(response, token)).Projects;
        }

        #endregion

        #region GetTasksAsync

        /// <inheritdoc />
        public async Task<List<TaskItem>> GetTasksAsync(CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Get, "tasks", null, null, token);
            return (await ReadAsync<TasksEnvelope>(response, token)).Tasks;
        }

        #endregion

        #region ParseQuickAddAsync

        /// <inheritdoc />
        public async Task<QuickAddParseResult> ParseQuickAddAsync(string line, DateTime now, CancellationToken token)
        {
            // The device's date and time win over the server clock, so "morgen" means tomorrow here.
            var body = new JsonObject
            {
                ["line"] = line,
                ["today"] = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["now"] = now.ToString("HH:mm", CultureInfo.InvariantCulture)
            };

            // The server reads the line in the account's language (unless it is "system") plus these, so "morgen" works with "de".
            var languages = _settings.GetQuickAddLanguages();
            var acceptLanguage = string.Join(", ", languages.Select((code, index) =>
                index == 0 ? code : $"{code};q={Math.Max(0.1, 1 - index * 0.1).ToString("0.0", CultureInfo.InvariantCulture)}"));

            using var response = await SendAsync(HttpMethod.Post, "quick-add/parse", body, null, token, acceptLanguage);
            var parsed = await ReadAsync<QuickAddParseResult>(response, token);
            _log?.Invoke($"quick-add [{acceptLanguage}] \"{line}\" -> title \"{parsed.Title}\", chips: {string.Join(", ", parsed.Chips.Select(chip => $"{chip.Kind}={chip.Text}"))}");
            return parsed;
        }

        #endregion

        #region UpdateTaskAsync

        /// <inheritdoc />
        public async Task<TaskItem> UpdateTaskAsync(string id, JsonObject patch, CancellationToken token)
        {
            using var response = await SendAsync(HttpMethod.Patch, $"tasks/{Uri.EscapeDataString(id)}", patch, null, token);
            return await ReadAsync<TaskItem>(response, token);
        }

        #endregion

        #endregion

        #region Private Methods

        #region BuildUri

        /// <summary>
        ///     Builds the absolute API address for a relative path.
        /// </summary>
        /// <param name="path">The path below <c>/api/v1/</c>.</param>
        /// <returns>The absolute address.</returns>
        private Uri BuildUri(string path)
        {
            if (string.IsNullOrWhiteSpace(_settings.ServerUrl))
                throw new InvalidOperationException("The OpenTodo server URL is not set.");

            return new Uri($"{_settings.ServerUrl.Trim().TrimEnd('/')}/api/v1/{path}");
        }

        #endregion

        #region ReadAsync

        /// <summary>
        ///     Deserializes a successful response body.
        /// </summary>
        /// <typeparam name="T">The expected type.</typeparam>
        /// <param name="response">The response.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The deserialized body.</returns>
        private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken token)
        {
            var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, token);
            return result ?? throw new OpenTodoApiException(response.StatusCode, string.Empty, "The server sent an empty answer.");
        }

        #endregion

        #region SendAsync

        /// <summary>
        ///     Sends one request and throws <see cref="OpenTodoApiException" /> for an error status.
        /// </summary>
        /// <param name="method">The HTTP method.</param>
        /// <param name="path">The path below <c>/api/v1/</c>.</param>
        /// <param name="body">The JSON body, or null.</param>
        /// <param name="idempotencyKey">An optional <c>Idempotency-Key</c> header value.</param>
        /// <param name="token">The cancellation token.</param>
        /// <param name="acceptLanguage">An optional <c>Accept-Language</c> header value.</param>
        /// <returns>The successful response; the caller disposes it.</returns>
        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, JsonNode? body, string? idempotencyKey, CancellationToken token,
            string? acceptLanguage = null)
        {
            using var request = new HttpRequestMessage(method, BuildUri(path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiToken?.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrEmpty(idempotencyKey)) request.Headers.Add("Idempotency-Key", idempotencyKey);
            if (!string.IsNullOrEmpty(acceptLanguage)) request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
            if (body is not null) request.Content = new StringContent(body.ToJsonString(JsonOptions), Encoding.UTF8, "application/json");

            var stopwatch = Stopwatch.StartNew();
            var response = await _http.SendAsync(request, token);
            stopwatch.Stop();

            _log?.Invoke($"{method} /api/v1/{path} -> {(int)response.StatusCode} in {stopwatch.ElapsedMilliseconds} ms");

            if (response.IsSuccessStatusCode) return response;

            using (response)
            {
                var text = await response.Content.ReadAsStringAsync(token);
                ErrorEnvelope? envelope = null;
                try
                {
                    envelope = JsonSerializer.Deserialize<ErrorEnvelope>(text, JsonOptions);
                }
                catch (JsonException)
                {
                    // Not the API's error envelope (for example a proxy page); the status alone is reported.
                }

                throw new OpenTodoApiException(response.StatusCode, envelope?.Error?.Code ?? string.Empty,
                    envelope?.Error?.Message ?? response.ReasonPhrase ?? "Request failed");
            }
        }

        #endregion

        #endregion
    }
}
