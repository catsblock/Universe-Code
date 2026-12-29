using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Application.UseCases;

public sealed class AppPreferencesUseCase
{
    private readonly IConfigurationStore _store;

    public AppPreferencesUseCase(IConfigurationStore store)
    {
        _store = store;
    }

    public Task<AppSettings> LoadAppAsync(CancellationToken ct = default) =>
        _store.LoadAsync("app.json", new AppSettings(), ct);

    public Task SaveAppAsync(AppSettings value, CancellationToken ct = default) =>
        _store.SaveAsync("app.json", value, ct);

    public Task<AppearanceSettings> LoadAppearanceAsync(CancellationToken ct = default) =>
        _store.LoadAsync("appearance.json", new AppearanceSettings(), ct);

    public Task SaveAppearanceAsync(AppearanceSettings value, CancellationToken ct = default) =>
        _store.SaveAsync("appearance.json", value, ct);

    public Task<WidgetsSettings> LoadWidgetsAsync(CancellationToken ct = default) =>
        _store.LoadAsync("widgets.json", new WidgetsSettings(), ct);

    public Task SaveWidgetsAsync(WidgetsSettings value, CancellationToken ct = default) =>
        _store.SaveAsync("widgets.json", value, ct);

    public Task<MonitoringSettings> LoadMonitoringAsync(CancellationToken ct = default) =>
        _store.LoadAsync("monitoring.json", new MonitoringSettings(), ct);

    public Task SaveMonitoringAsync(MonitoringSettings value, CancellationToken ct = default) =>
        _store.SaveAsync("monitoring.json", value, ct);

    public Task<LocalizationSettings> LoadLocalizationAsync(CancellationToken ct = default) =>
        _store.LoadAsync("localization.json", new LocalizationSettings(), ct);

    public Task SaveLocalizationAsync(LocalizationSettings value, CancellationToken ct = default) =>
        _store.SaveAsync("localization.json", value, ct);

    public Task<CompatibilitySettings> LoadCompatibilityAsync(CancellationToken ct = default) =>
        _store.LoadAsync("compatibility.json", new CompatibilitySettings(), ct);

    public Task SaveCompatibilityAsync(CompatibilitySettings value, CancellationToken ct = default) =>
        _store.SaveAsync("compatibility.json", value, ct);
}
