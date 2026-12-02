using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;
using Flow.Launcher.Plugin.OpenTodo.Services;
using Flow.Launcher.Plugin.OpenTodo.Tests.Fakes;

namespace Flow.Launcher.Plugin.OpenTodo.Tests
{
    /// <summary>
    ///     Tests of the in-memory cache: shared loads, stale-while-refresh and local updates.
    /// </summary>
    public class InMemoryTaskRepositoryTests
    {
        #region Private Fields

        /// <summary>
        ///     The fake API.
        /// </summary>
        private readonly FakeOpenTodoClient _client = new() { Tasks = [new TaskItem { Id = "t1", Title = "first" }] };

        /// <summary>
        ///     The current fake time.
        /// </summary>
        private DateTimeOffset _now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

        #endregion

        #region Public Methods

        #region ApplyAndRemove_ChangeSnapshot

        /// <summary>
        ///     Saved and trashed tasks show at once, without a reload.
        /// </summary>
        [Fact]
        public async Task ApplyAndRemove_ChangeSnapshot()
        {
            var repository = Create();
            await repository.GetSnapshotAsync(CancellationToken.None);

            repository.ApplyTask(new TaskItem { Id = "t2", Title = "second" });
            repository.ApplyTask(new TaskItem { Id = "t1", Title = "renamed" });
            repository.RemoveTask("t2");

            var snapshot = await repository.GetSnapshotAsync(CancellationToken.None);
            Assert.Equal("renamed", Assert.Single(snapshot.Tasks).Title);
            Assert.Equal(1, _client.GetTasksCalls);
        }

        #endregion

        #region ConcurrentReads_ShareOneLoad

        /// <summary>
        ///     Reads while a load is running wait for that load instead of starting new ones.
        /// </summary>
        [Fact]
        public async Task ConcurrentReads_ShareOneLoad()
        {
            _client.LoadGate = new TaskCompletionSource();
            var repository = Create();

            var first = repository.GetSnapshotAsync(CancellationToken.None);
            var second = repository.GetSnapshotAsync(CancellationToken.None);
            _client.LoadGate.SetResult();

            Assert.Same(await first, await second);
            Assert.Equal(1, _client.GetTasksCalls);
        }

        #endregion

        #region Stale_ReturnsOldAndRefreshes

        /// <summary>
        ///     An outdated state is returned at once and refreshed in the background.
        /// </summary>
        [Fact]
        public async Task Stale_ReturnsOldAndRefreshes()
        {
            var repository = Create();
            await repository.GetSnapshotAsync(CancellationToken.None);

            _client.Tasks = [new TaskItem { Id = "t9", Title = "fresh" }];
            _client.LoadGate = new TaskCompletionSource();
            _now = _now.AddSeconds(31);

            var stale = await repository.GetSnapshotAsync(CancellationToken.None);
            Assert.Equal("first", Assert.Single(stale.Tasks).Title);
            Assert.Equal(2, _client.GetTasksCalls);

            _client.LoadGate.SetResult();
            await WaitUntilAsync(async () => (await repository.GetSnapshotAsync(CancellationToken.None)).Tasks[0].Title == "fresh");
        }

        #endregion

        #endregion

        #region Private Methods

        #region Create

        /// <summary>
        ///     Creates the repository with the fake API and clock.
        /// </summary>
        /// <returns>The repository.</returns>
        private InMemoryTaskRepository Create() => new(_client, new Settings { CacheSeconds = 30 }, clock: () => _now);

        #endregion

        #region WaitUntilAsync

        /// <summary>
        ///     Polls a condition for up to two seconds.
        /// </summary>
        /// <param name="condition">The condition.</param>
        private static async Task WaitUntilAsync(Func<Task<bool>> condition)
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (await condition()) return;
                await Task.Delay(20);
            }

            Assert.Fail("The condition was not met in time.");
        }

        #endregion

        #endregion
    }
}
