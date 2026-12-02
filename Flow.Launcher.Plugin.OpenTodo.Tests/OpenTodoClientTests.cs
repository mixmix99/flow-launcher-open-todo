using System.Net;
using System.Text.Json.Nodes;
using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Tests.Fakes;

namespace Flow.Launcher.Plugin.OpenTodo.Tests
{
    /// <summary>
    ///     Tests of the HTTP client: addresses, headers, (de)serialization and errors.
    /// </summary>
    public class OpenTodoClientTests
    {
        #region Private Fields

        /// <summary>
        ///     The client under test.
        /// </summary>
        private readonly OpenTodoClient _client;

        /// <summary>
        ///     The fake HTTP handler.
        /// </summary>
        private readonly FakeHttpHandler _handler = new();

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the client with a server URL that has a trailing slash.
        /// </summary>
        public OpenTodoClientTests()
        {
            var settings = new Settings { ServerUrl = "https://todo.example.com/ ", ApiToken = "ot_secret" };
            _client = new OpenTodoClient(new HttpClient(_handler), settings);
        }

        #endregion

        #region Public Methods

        #region CreateTask_SendsIdempotencyKey

        /// <summary>
        ///     The idempotency key goes into the header.
        /// </summary>
        [Fact]
        public async Task CreateTask_SendsIdempotencyKey()
        {
            _handler.Status = HttpStatusCode.Created;
            _handler.ResponseBody = """{"id":"t1","title":"Buy milk"}""";

            var task = await _client.CreateTaskAsync(new JsonObject { ["title"] = "Buy milk" }, "key-1", CancellationToken.None);

            Assert.Equal("t1", task.Id);
            Assert.Equal("key-1", _handler.LastRequest!.Headers.GetValues("Idempotency-Key").Single());
            Assert.Equal(HttpMethod.Post, _handler.LastRequest.Method);
        }

        #endregion

        #region Error_IsMappedToException

        /// <summary>
        ///     The error envelope becomes an exception with the stable code.
        /// </summary>
        [Fact]
        public async Task Error_IsMappedToException()
        {
            _handler.Status = HttpStatusCode.TooManyRequests;
            _handler.ResponseBody = """{"error":{"code":"rate_limited","message":"slow down"}}""";

            var exception = await Assert.ThrowsAsync<OpenTodoApiException>(() => _client.ParseQuickAddAsync("x", DateTime.Now, CancellationToken.None));

            Assert.Equal("rate_limited", exception.Code);
            Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
            Assert.Contains("60 per minute", exception.ToUserText());
        }

        #endregion

        #region GetTasks_DeserializesSnakeCase

        /// <summary>
        ///     Tasks are read from the envelope with snake_case names; unknown fields are ignored.
        /// </summary>
        [Fact]
        public async Task GetTasks_DeserializesSnakeCase()
        {
            _handler.ResponseBody = """
                {"tasks":[{"id":"t1","title":"Buy paint","project_id":"p1","priority":1,"due":{"date":"2026-11-20","time":"10:00"},
                "labels":["l1"],"completed_at":null,"estimate_minutes":30,"rotation":[],"sector":null}]}
                """;

            var tasks = await _client.GetTasksAsync(CancellationToken.None);

            var task = Assert.Single(tasks);
            Assert.Equal("p1", task.ProjectId);
            Assert.Equal(1, task.Priority);
            Assert.Equal(new DateOnly(2026, 11, 20), task.GetDueDate());
            Assert.Equal(new TimeOnly(10, 0), task.Due!.GetTime());
            Assert.Equal(["l1"], task.Labels);
            Assert.False(task.IsCompleted());
        }

        #endregion

        #region Parse_SendsDeviceDateAndTime

        /// <summary>
        ///     The parser gets the device's date and time and the bearer token; the URL has no double slash.
        /// </summary>
        [Fact]
        public async Task Parse_SendsDeviceDateAndTime()
        {
            _handler.ResponseBody = """
                {"title":"Auto abholen","fields":{"due":{"date":"2026-12-03"}},"chips":[{"kind":"due","text":"morgen","start":13,"end":19}],"unmatched":[],"origin":null}
                """;

            var parsed = await _client.ParseQuickAddAsync("Auto abholen morgen", new DateTime(2026, 12, 2, 18, 5, 0), CancellationToken.None);

            Assert.Equal("https://todo.example.com/api/v1/quick-add/parse", _handler.LastRequest!.RequestUri!.ToString());
            Assert.Equal("Bearer ot_secret", _handler.LastRequest.Headers.Authorization!.ToString());
            var body = JsonNode.Parse(_handler.LastBody!)!;
            Assert.Equal("2026-12-02", body["today"]!.GetValue<string>());
            Assert.Equal("18:05", body["now"]!.GetValue<string>());
            Assert.Equal("Auto abholen", parsed.Title);
            Assert.Equal("2026-12-03", parsed.Fields["due"]!["date"]!.GetValue<string>());
            Assert.Equal("due", Assert.Single(parsed.Chips).Kind);
        }

        #endregion

        #region Parse_SendsQuickAddLanguages

        /// <summary>
        ///     The configured languages plus English go out as Accept-Language, so the server reads "morgen" as a date.
        /// </summary>
        [Fact]
        public async Task Parse_SendsQuickAddLanguages()
        {
            var settings = new Settings { ServerUrl = "https://todo.example.com", ApiToken = "ot_secret", QuickAddLanguages = "de; fr" };
            var client = new OpenTodoClient(new HttpClient(_handler), settings);
            _handler.ResponseBody = """{"title":"x","fields":{},"chips":[],"unmatched":[]}""";

            await client.ParseQuickAddAsync("Auto abholen morgen", DateTime.Now, CancellationToken.None);

            var languages = _handler.LastRequest!.Headers.AcceptLanguage.Select(value => $"{value.Value}:{value.Quality?.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            Assert.Equal(["de:", "fr:0.9", "en:0.8"], languages);
            Assert.Contains("en", new Settings().GetQuickAddLanguages());
        }

        #endregion

        #region Patch_SendsExplicitNull

        /// <summary>
        ///     A null in a patch (reopen, clear due) is sent, not dropped.
        /// </summary>
        [Fact]
        public async Task Patch_SendsExplicitNull()
        {
            _handler.ResponseBody = """{"id":"t1","title":"x"}""";

            await _client.UpdateTaskAsync("t1", new JsonObject { ["completed_at"] = null }, CancellationToken.None);

            Assert.Equal(HttpMethod.Patch, _handler.LastRequest!.Method);
            Assert.Equal("""{"completed_at":null}""", _handler.LastBody);
        }

        #endregion

        #endregion
    }
}
