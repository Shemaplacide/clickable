using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Clickable.App.UI;

/// <summary>Minimal INotifyPropertyChanged base for the view models (no MVVM framework needed).</summary>
internal abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Raises PropertyChanged; pass null or "" to refresh every binding.</summary>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
