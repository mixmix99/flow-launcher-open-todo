using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Results;
using Flow.Launcher.Plugin.OpenTodo.Routing;
using Flow.Launcher.Plugin.OpenTodo.Services;

namespace Flow.Launcher.Plugin.OpenTodo.Tests
{
    /// <summary>
    ///     Tests of search, query routing, formatting and date helpers.
    /// </summary>
    public class SearchAndRoutingTests
    {
        #region Public Methods

        #region FormatDate_IsRelative

        /// <summary>
        ///     Dates near today are shown as words.
        /// </summary>
        [Fact]
        public void FormatDate_IsRelative()
        {
            var today = new DateOnly(2026, 12, 2);

            Assert.Equal("Today", TaskFormatter.FormatDate(today, today));
            Assert.Equal("Tomorrow", TaskFormatter.FormatDate(today.AddDays(1), today));
            Assert.Equal("Yesterday", TaskFormatter.FormatDate(today.AddDays(-1), today));
        }

        #endregion

        #region FormatPreview_UsesChips

        /// <summary>
        ///     The preview lists the parser's chips with symbols, without doubling "#".
        /// </summary>
        [Fact]
        public void FormatPreview_UsesChips()
        {
            var parsed = new QuickAddParseResult
            {
                Title = "Auto abholen",
                Chips =
                [
                    new QuickAddParseResult.Chip { Kind = "due", Text = "morgen" },
                    new QuickAddParseResult.Chip { Kind = "project", Text = "#Privat" },
                    new QuickAddParseResult.Chip { Kind = "label", Text = "auto" }
                ]
            };

            Assert.Equal("📅 morgen · #Privat · @auto", TaskFormatter.FormatPreview(parsed));
            Assert.Contains("Inbox", TaskFormatter.FormatPreview(new QuickAddParseResult { Title = "x" }));
        }

        #endregion

        #region NextWeekStart_IsNextMonday

        /// <summary>
        ///     "Next week" is the Monday after today, also when today is a Monday.
        /// </summary>
        [Theory]
        [InlineData("2026-12-02", "2026-12-07")]
        [InlineData("2026-12-07", "2026-12-14")]
        [InlineData("2026-12-06", "2026-12-07")]
        public void NextWeekStart_IsNextMonday(string today, string expected) =>
            Assert.Equal(DateOnly.Parse(expected), ContextMenuFactory.NextWeekStart(DateOnly.Parse(today)));

        #endregion

        #region Parse_RecognisesRoutes

        /// <summary>
        ///     Empty, free text, edit and move queries are told apart.
        /// </summary>
        [Fact]
        public void Parse_RecognisesRoutes()
        {
            Assert.IsType<QueryRoute.Empty>(QueryRoute.Parse("   "));
            Assert.Equal(new QueryRoute.FreeText("Auto abholen morgen"), QueryRoute.Parse("Auto abholen morgen "));
            Assert.Equal(new QueryRoute.Edit("0a1b2c3d", "Auto abholen freitag"), QueryRoute.Parse("edit:0a1b2c3d Auto abholen freitag"));
            Assert.Equal(new QueryRoute.Edit("0a1b2c3d", string.Empty), QueryRoute.Parse("edit:0a1b2c3d"));
            Assert.Equal(new QueryRoute.Move("0a1b2c3d", "priv"), QueryRoute.Parse("move:0a1b2c3d priv"));
            Assert.Equal(new QueryRoute.Edit(string.Empty, string.Empty), QueryRoute.Parse("edit:"));
            Assert.Equal(new QueryRoute.Edit(string.Empty, "auto"), QueryRoute.Parse("edit: auto"));
            Assert.Equal(new QueryRoute.Move(string.Empty, string.Empty), QueryRoute.Parse("Move: "));
            Assert.Equal("edit:0a1b2c3d Auto abholen", QueryRoute.ForEdit("0a1b2c3d-1111-4000-8000-000000000001", "Auto abholen"));
            Assert.Equal("move:0a1b2c3d ", QueryRoute.ForMove("0a1b2c3d-1111-4000-8000-000000000001"));
            Assert.Equal("0a1b2c3d", QueryRoute.ShortId("0a1b2c3d-1111-4000-8000-000000000001"));
        }

        #endregion

        #region RescheduleDue_KeepsTime

        /// <summary>
        ///     Rescheduling keeps time and zone; removing the date returns null.
        /// </summary>
        [Fact]
        public void RescheduleDue_KeepsTime()
        {
            var due = TaskActions.BuildDue(new DueInfo { Date = "2026-12-01", Time = "09:30", Tz = "Europe/Berlin" }, new DateOnly(2026, 12, 3));

            Assert.Equal("""{"date":"2026-12-03","time":"09:30","tz":"Europe/Berlin"}""", due!.ToJsonString());
            Assert.Null(TaskActions.BuildDue(null, null));
        }

        #endregion

        #region Search_MatchesTitleThenMeta

        /// <summary>
        ///     Titles match first; project and label names match at half the score; finished tasks only when asked for.
        /// </summary>
        [Fact]
        public void Search_MatchesTitleThenMeta()
        {
            var car = new TaskItem { Id = "1", Title = "Auto abholen" };
            var tyres = new TaskItem { Id = "2", Title = "Reifen wechseln", ProjectId = "p-auto" };
            var done = new TaskItem { Id = "3", Title = "Auto waschen", CompletedAt = 1 };
            var snapshot = TaskSnapshot.Create([car, tyres, done], [new ProjectItem { Id = "p-auto", Name = "Auto" }], [], DateTimeOffset.Now);

            var hits = TaskSearch.Search(snapshot, "auto", includeCompleted: false, ContainsMatcher);

            Assert.Equal(["1", "2"], hits.Select(hit => hit.Task.Id));
            Assert.NotNull(hits[0].Highlight);
            Assert.Null(hits[1].Highlight);

            var withDone = TaskSearch.Search(snapshot, "auto", includeCompleted: true, ContainsMatcher);
            Assert.Equal("3", withDone[^1].Task.Id);
        }

        #endregion

        #region Snapshot_FindsUniqueIdPrefix

        /// <summary>
        ///     Short ids resolve only when unique.
        /// </summary>
        [Fact]
        public void Snapshot_FindsUniqueIdPrefix()
        {
            var snapshot = TaskSnapshot.Create(
                [new TaskItem { Id = "abc11111" }, new TaskItem { Id = "abc22222" }, new TaskItem { Id = "def33333" }], [], [], DateTimeOffset.Now);

            Assert.Equal("def33333", snapshot.FindByIdPrefix("def")!.Id);
            Assert.Null(snapshot.FindByIdPrefix("abc"));
            Assert.Null(snapshot.FindByIdPrefix("zzz"));
        }

        #endregion

        #endregion

        #region Private Methods

        #region ContainsMatcher

        /// <summary>
        ///     A simple case-insensitive substring matcher standing in for Flow's fuzzy search.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="text">The text.</param>
        /// <returns>The match.</returns>
        private static TaskSearch.Match ContainsMatcher(string query, string text)
        {
            var index = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            return index < 0
                ? new TaskSearch.Match(false, 0, null)
                : new TaskSearch.Match(true, 100 - index, Enumerable.Range(index, query.Length).ToList());
        }

        #endregion

        #endregion
    }
}
