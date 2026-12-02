using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Provides the account's tasks, projects and labels. The current implementation keeps them in memory for a short time;
    ///     a persistent local cache can replace it behind this interface if the API turns out to be too slow.
    /// </summary>
    public interface ITaskRepository
    {
        /// <summary>
        ///     Puts a task the server returned after a change into the current state, so lists show it at once.
        /// </summary>
        void ApplyTask(TaskItem task);

        /// <summary>
        ///     Puts a newly created label into the current state.
        /// </summary>
        void ApplyLabel(LabelItem label);

        /// <summary>
        ///     Returns the current state, loading it if there is none and refreshing it in the background if it is older than the
        ///     configured cache time.
        /// </summary>
        Task<TaskSnapshot> GetSnapshotAsync(CancellationToken token);

        /// <summary>
        ///     Marks the current state as outdated; the next read refreshes it.
        /// </summary>
        void Invalidate();

        /// <summary>
        ///     Removes a trashed task from the current state.
        /// </summary>
        void RemoveTask(string taskId);

        /// <summary>
        ///     Starts loading in the background, so the first query is fast.
        /// </summary>
        void Warmup();
    }
}
