using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using UniverseWidgets.Core.Interfaces;

namespace UniverseWidgets.App.Resources;

public sealed class LocalizationProxy : INotifyPropertyChanged
{
    private ILocalizationService? _service;
    public static LocalizationProxy Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Bind(ILocalizationService service)
    {
        if (_service is not null)
        {
            _service.LanguageChanged -= OnLanguageChanged;
        }

        _service = service;
        _service.LanguageChanged += OnLanguageChanged;
        OnLanguageChanged(this, EventArgs.Empty);
    }

    public string this[string key] => _service?.GetString(key) ?? key;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}

public sealed class StrExtension : MarkupExtension
{
    public string Key { get; set; }

    public StrExtension(string key)
    {
        Key = key;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationProxy.Instance,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
