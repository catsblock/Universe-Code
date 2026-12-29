using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Infrastructure.Persistence;

public sealed class JsonCalendarEventSource : ICalendarEventSource
{
    private const string FileName = "calendar-events.json";
    private readonly IConfigurationStore _store;

    public JsonCalendarEventSource(IConfigurationStore store)
    {
        _store = store;
    }

    public async Task<IReadOnlyList<CalendarEventItem>> GetEventsAsync(DateOnly rangeStart, DateOnly rangeEnd, CancellationToken ct = default)
    {
        var all = await _store.LoadAsync(FileName, new List<CalendarEventItem>(), ct).ConfigureAwait(false);
        return all
            .Where(e =>
            {
                var date = DateOnly.FromDateTime(e.Start.LocalDateTime);
                return date >= rangeStart && date <= rangeEnd;
            })
            .OrderBy(e => e.Start)
            .ToList();
    }

    public async Task SaveEventAsync(CalendarEventItem item, CancellationToken ct = default)
    {
        var all = await _store.LoadAsync(FileName, new List<CalendarEventItem>(), ct).ConfigureAwait(false);
        all.RemoveAll(e => e.Id == item.Id);
        all.Add(item);
        await _store.SaveAsync(FileName, all, ct).ConfigureAwait(false);
    }

    public async Task DeleteEventAsync(string eventId, CancellationToken ct = default)
    {
        var all = await _store.LoadAsync(FileName, new List<CalendarEventItem>(), ct).ConfigureAwait(false);
        all.RemoveAll(e => e.Id == eventId);
        await _store.SaveAsync(FileName, all, ct).ConfigureAwait(false);
    }
}
