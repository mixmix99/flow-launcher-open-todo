using System.Globalization;
using System.Text.Json.Nodes;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Turns the <c>fields</c> of a quick-add parse result into the requests OpenTodo expects: the task body, the labels to
    ///     create, the reminders and the links.
    /// </summary>
    public static class QuickAddMapper
    {
        #region Nested Records

        /// <summary>
        ///     A label named in the line, with its id if it already exists.
        /// </summary>
        /// <param name="Id">The label id, or null if the label has to be created first.</param>
        /// <param name="Name">The label name.</param>
        public sealed record ParsedLabel(string? Id, string Name);

        #endregion

        #region Constants + Static Fields

        /// <summary>
        ///     Field names of the parse result that are not task fields and need their own requests.
        /// </summary>
        private static readonly string[] NonTaskFields = ["labels", "reminders", "links", "spent_minutes"];

        #endregion

        #region Public Methods

        #region BuildReminderBodies

        /// <summary>
        ///     Builds the <c>POST /api/v1/reminders</c> bodies for the reminders the line named. Relative reminders keep their offset;
        ///     absolute ones are a floating date and time that is turned into <c>fire_at</c> in the local time zone.
        /// </summary>
        /// <param name="fields">The parse result's fields.</param>
        /// <param name="taskId">The id of the created task.</param>
        /// <param name="timeZone">The local time zone.</param>
        /// <returns>The reminder bodies.</returns>
        public static List<JsonObject> BuildReminderBodies(JsonObject fields, string taskId, TimeZoneInfo timeZone)
        {
            var bodies = new List<JsonObject>();
            if (fields["reminders"] is not JsonArray reminders) return bodies;

            foreach (var reminder in reminders.OfType<JsonObject>())
            {
                var kind = reminder["kind"]?.GetValue<string>();
                if (kind == "relative" && reminder["offset_minutes"] is JsonValue offset)
                {
                    bodies.Add(new JsonObject { ["task_id"] = taskId, ["kind"] = "relative", ["offset_minutes"] = offset.GetValue<int>() });
                    continue;
                }

                if (kind != "absolute" || ToFireAt(reminder["date"]?.GetValue<string>(), reminder["time"]?.GetValue<string>(), timeZone) is not { } fireAt)
                    continue;

                bodies.Add(new JsonObject { ["task_id"] = taskId, ["kind"] = "absolute", ["fire_at"] = fireAt });
            }

            return bodies;
        }

        #endregion

        #region BuildTaskBody

        /// <summary>
        ///     Builds the task body for <c>POST</c> or <c>PATCH /api/v1/tasks</c>: every task field the line set, passed through as is,
        ///     and the label ids.
        /// </summary>
        /// <param name="fields">The parse result's fields.</param>
        /// <param name="title">The title to set, or null to leave the title unchanged.</param>
        /// <param name="labelIds">The ids of all labels the task should have, or null to leave the labels unchanged.</param>
        /// <returns>The body.</returns>
        public static JsonObject BuildTaskBody(JsonObject fields, string? title, IReadOnlyCollection<string>? labelIds)
        {
            var body = (JsonObject)fields.DeepClone();
            foreach (var name in NonTaskFields)
                body.Remove(name);

            if (!string.IsNullOrWhiteSpace(title)) body["title"] = title;
            if (labelIds is not null) body["labels"] = new JsonArray(labelIds.Select(id => (JsonNode)JsonValue.Create(id)).ToArray());

            return body;
        }

        #endregion

        #region GetLabels

        /// <summary>
        ///     Reads the labels the line named.
        /// </summary>
        /// <param name="fields">The parse result's fields.</param>
        /// <returns>The labels, empty if none.</returns>
        public static List<ParsedLabel> GetLabels(JsonObject fields)
        {
            if (fields["labels"] is not JsonArray labels) return [];

            return labels.OfType<JsonObject>()
                .Select(label => new ParsedLabel(label["id"]?.GetValue<string>(), label["name"]?.GetValue<string>() ?? string.Empty))
                .Where(label => label.Id is not null || label.Name.Length > 0)
                .ToList();
        }

        #endregion

        #region GetLinks

        /// <summary>
        ///     Reads the links the line named (at most five).
        /// </summary>
        /// <param name="fields">The parse result's fields.</param>
        /// <returns>The URLs, empty if none.</returns>
        public static List<string> GetLinks(JsonObject fields) =>
            fields["links"] is JsonArray links ? links.Select(link => link?.GetValue<string>()).OfType<string>().ToList() : [];

        #endregion

        #endregion

        #region Private Methods

        #region ToFireAt

        /// <summary>
        ///     Converts a floating date and time into Unix milliseconds in the given time zone.
        /// </summary>
        /// <param name="date">The date as YYYY-MM-DD.</param>
        /// <param name="time">The time as HH:MM.</param>
        /// <param name="timeZone">The time zone.</param>
        /// <returns>The moment, or null if date or time cannot be read.</returns>
        private static long? ToFireAt(string? date, string? time, TimeZoneInfo timeZone)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return null;
            if (!TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)) return null;

            var local = day.ToDateTime(clock, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, timeZone.GetUtcOffset(local)).ToUnixTimeMilliseconds();
        }

        #endregion

        #endregion
    }
}
