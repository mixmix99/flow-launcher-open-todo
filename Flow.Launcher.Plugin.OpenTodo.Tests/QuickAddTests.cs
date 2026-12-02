using System.Text.Json.Nodes;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Services;
using Flow.Launcher.Plugin.OpenTodo.Tests.Fakes;

namespace Flow.Launcher.Plugin.OpenTodo.Tests
{
    /// <summary>
    ///     Tests of the quick-add mapping and the create/update pipeline.
    /// </summary>
    public class QuickAddTests
    {
        #region Private Fields

        /// <summary>
        ///     The fake API.
        /// </summary>
        private readonly FakeOpenTodoClient _client = new();

        /// <summary>
        ///     The repository fed by the fake API.
        /// </summary>
        private readonly InMemoryTaskRepository _repository;

        /// <summary>
        ///     The service under test, with debouncing off.
        /// </summary>
        private readonly QuickAddService _service;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Wires the service with a fixed clock.
        /// </summary>
        public QuickAddTests()
        {
            var settings = new Settings { DebounceMs = 0 };
            _repository = new InMemoryTaskRepository(_client, settings);
            _service = new QuickAddService(_client, _repository, settings, () => new DateTime(2026, 12, 2, 18, 0, 0));
        }

        #endregion

        #region Public Methods

        #region BuildReminderBodies_HandlesRelativeAndAbsolute

        /// <summary>
        ///     Relative reminders keep their offset; absolute ones get a fire_at in the given zone.
        /// </summary>
        [Fact]
        public void BuildReminderBodies_HandlesRelativeAndAbsolute()
        {
            var fields = JsonNode.Parse("""
                {"reminders":[{"kind":"relative","offset_minutes":-30},{"kind":"absolute","date":"2026-12-03","time":"09:00"},{"kind":"absolute","date":"bad"}]}
                """)!.AsObject();

            var bodies = QuickAddMapper.BuildReminderBodies(fields, "t1", TimeZoneInfo.Utc);

            Assert.Equal(2, bodies.Count);
            Assert.Equal("""{"task_id":"t1","kind":"relative","offset_minutes":-30}""", bodies[0].ToJsonString());
            Assert.Equal(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(), bodies[1]["fire_at"]!.GetValue<long>());
        }

        #endregion

        #region BuildTaskBody_PassesTaskFieldsOnly

        /// <summary>
        ///     Task fields pass through (also unknown future ones); labels, reminders, links and spent time are removed.
        /// </summary>
        [Fact]
        public void BuildTaskBody_PassesTaskFieldsOnly()
        {
            var fields = JsonNode.Parse("""
                {"due":{"date":"2026-12-03"},"priority":1,"project_id":"p1","future_field":true,
                 "labels":[{"id":"l1","name":"auto"}],"reminders":[],"links":["https://x"],"spent_minutes":5}
                """)!.AsObject();

            var body = QuickAddMapper.BuildTaskBody(fields, "Auto abholen", ["l1"]);

            Assert.Equal("Auto abholen", body["title"]!.GetValue<string>());
            Assert.Equal("2026-12-03", body["due"]!["date"]!.GetValue<string>());
            Assert.True(body["future_field"]!.GetValue<bool>());
            Assert.Equal("""["l1"]""", body["labels"]!.ToJsonString());
            Assert.Null(body["reminders"]);
            Assert.Null(body["links"]);
            Assert.Null(body["spent_minutes"]);
            Assert.NotNull(fields["links"]);
        }

        #endregion

        #region Create_CreatesLabelsTaskRemindersAndLinks

        /// <summary>
        ///     Creating creates the missing label, posts the task with all label ids and adds reminders and links.
        /// </summary>
        [Fact]
        public async Task Create_CreatesLabelsTaskRemindersAndLinks()
        {
            _client.ParseResult = Parsed("""
                {"due":{"date":"2026-12-03"},"labels":[{"id":"l-auto","name":"auto"},{"name":"neu"}],
                 "reminders":[{"kind":"relative","offset_minutes":-60}],"links":["https://example.com/a"]}
                """, "Auto abholen");

            var outcome = await _service.CreateAsync("Auto abholen morgen @auto @neu", "key-1", CancellationToken.None);

            Assert.Empty(outcome.Warnings);
            Assert.Equal(["neu"], _client.CreatedLabels);
            var (body, key) = Assert.Single(_client.CreatedTasks);
            Assert.Equal("key-1", key);
            Assert.Equal("""["l-auto","label-neu"]""", body["labels"]!.ToJsonString());
            Assert.Equal("new-task", Assert.Single(_client.CreatedReminders)["task_id"]!.GetValue<string>());
            Assert.Equal(("new-task", "https://example.com/a"), Assert.Single(_client.AddedLinks));
        }

        #endregion

        #region Create_WithoutTitleFails

        /// <summary>
        ///     A line that is only a date has no title and is refused.
        /// </summary>
        [Fact]
        public async Task Create_WithoutTitleFails()
        {
            _client.ParseResult = Parsed("""{"due":{"date":"2026-12-03"}}""", "");

            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync("morgen", "k", CancellationToken.None));
            Assert.Empty(_client.CreatedTasks);
        }

        #endregion

        #region Preview_ParsesOncePerLineAndMinute

        /// <summary>
        ///     The same line in the same minute is parsed once (the parser allows 60 calls a minute).
        /// </summary>
        [Fact]
        public async Task Preview_ParsesOncePerLineAndMinute()
        {
            await _service.PreviewAsync("Auto abholen morgen", CancellationToken.None);
            await _service.PreviewAsync("Auto abholen morgen ", CancellationToken.None);
            await _service.CreateAsync("Auto abholen morgen", "k", CancellationToken.None);

            Assert.Equal(1, _client.ParseCalls);
            Assert.True(_service.TryGetCached("Auto abholen morgen", out _));
        }

        #endregion

        #region Preview_CancelledWhileWaiting

        /// <summary>
        ///     A new keystroke during the debounce wait cancels the call before it reaches the parser.
        /// </summary>
        [Fact]
        public async Task Preview_CancelledWhileWaiting()
        {
            var service = new QuickAddService(_client, _repository, new Settings { DebounceMs = 5_000 });
            using var cancellation = new CancellationTokenSource(50);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.PreviewAsync("Auto", cancellation.Token));
            Assert.Equal(0, _client.ParseCalls);
        }

        #endregion

        #region Update_MergesLabelsAndKeepsTitleWhenEmpty

        /// <summary>
        ///     Updating adds new labels to the existing ones and keeps the title when the line has none.
        /// </summary>
        [Fact]
        public async Task Update_MergesLabelsAndKeepsTitleWhenEmpty()
        {
            _client.ParseResult = Parsed("""{"due":{"date":"2026-12-04"},"labels":[{"id":"l2","name":"b"}]}""", "");
            var task = new TaskItem { Id = "t1", Title = "Auto abholen", Labels = ["l1"] };

            await _service.UpdateAsync(task, "freitag @b", CancellationToken.None);

            var (id, patch) = Assert.Single(_client.Updates);
            Assert.Equal("t1", id);
            Assert.Null(patch["title"]);
            Assert.Equal("""["l1","l2"]""", patch["labels"]!.ToJsonString());
            Assert.Equal("2026-12-04", patch["due"]!["date"]!.GetValue<string>());
        }

        #endregion

        #endregion

        #region Private Methods

        #region Parsed

        /// <summary>
        ///     Creates a parse result.
        /// </summary>
        /// <param name="fields">The fields as JSON.</param>
        /// <param name="title">The title.</param>
        /// <returns>The result.</returns>
        private static QuickAddParseResult Parsed(string fields, string title) => new() { Title = title, Fields = JsonNode.Parse(fields)!.AsObject() };

        #endregion

        #endregion
    }
}
