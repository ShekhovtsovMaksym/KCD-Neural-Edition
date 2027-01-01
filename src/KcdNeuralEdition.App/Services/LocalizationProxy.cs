using System.ComponentModel;
using KcdNeuralEdition.Core.Localization;

namespace KcdNeuralEdition.App.Services;

/// <summary>INotifyPropertyChanged bridge so that XAML bindings refresh live when the language changes.</summary>
public sealed class LocalizationProxy : INotifyPropertyChanged
{
    private readonly LocalizationService _service;

    public LocalizationProxy(LocalizationService service)
    {
        _service = service;
        _service.CultureChanged += (_, _) =>
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Culture => _service.CurrentCulture;
    public LocalizationService Service => _service;

    public string this[string key] => _service.Get(key);

    public void SetCulture(string culture)
    {
        _service.SetCulture(culture);
    }
}

public sealed class LocExtension : System.Windows.Markup.MarkupExtension
{
    public LocExtension() { }
    public LocExtension(string key) { Key = key; }
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new System.Windows.Data.Binding($"[{Key}]")
        {
            Source = App.Loc,
            Mode = System.Windows.Data.BindingMode.OneWay,
        };
        return binding.ProvideValue(serviceProvider);
    }
}
