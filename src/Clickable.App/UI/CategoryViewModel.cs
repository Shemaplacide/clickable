using System;
using System.Windows.Input;
using Clickable.Core.Keyboard;

namespace Clickable.App.UI;

/// <summary>One row of the "Sound mapping" list: a key category with preview, volume and mute.</summary>
internal sealed class CategoryViewModel : ObservableObject
{
    private readonly Action<CategoryViewModel> _changed;
    private double _volumePercent;
    private bool _muted;

    public CategoryViewModel(KeyCategory category, Action<CategoryViewModel> changed, Action<CategoryViewModel> preview)
    {
        Category = category;
        _changed = changed;
        (DisplayName, Description) = Describe(category);
        PreviewCommand = new RelayCommand(() => preview(this));
    }

    public KeyCategory Category { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public ICommand PreviewCommand { get; }

    public string PreviewLabel => $"Preview {DisplayName} sound";

    public double VolumePercent
    {
        get => _volumePercent;
        set
        {
            if (SetField(ref _volumePercent, Math.Round(Math.Clamp(value, 0, 100))))
            {
                _changed(this);
            }
        }
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            if (SetField(ref _muted, value))
            {
                _changed(this);
            }
        }
    }

    /// <summary>Updates values from settings without reporting them back as user changes.</summary>
    public void Load(double volume, bool muted)
    {
        _volumePercent = Math.Round(volume * 100);
        _muted = muted;
        OnPropertyChanged(string.Empty);
    }

    public static (string Name, string Description) Describe(KeyCategory category) => category switch
    {
        KeyCategory.Typing => ("Typing keys", "Letters, numbers and punctuation"),
        KeyCategory.Enter => ("Enter", "Deeper return sound"),
        KeyCategory.Space => ("Space", "Soft spacebar sound"),
        KeyCategory.Backspace => ("Backspace", "Soft deletion sound"),
        KeyCategory.Delete => ("Delete", "Restrained double-tap deletion sound"),
        KeyCategory.Tab => ("Tab", "Light navigation sound"),
        KeyCategory.Escape => ("Esc", "Gentle two-step cancel sound"),
        KeyCategory.CapsLock => ("Caps Lock", "Rising cue when turned on, falling when turned off"),
        KeyCategory.Shift => ("Shift", "Subtle modifier sound, once per press"),
        KeyCategory.Ctrl => ("Ctrl", "Quiet modifier sound, once per press"),
        KeyCategory.Alt => ("Alt", "Quiet modifier sound, once per press"),
        KeyCategory.Windows => ("Windows key", "Quiet modifier sound, once per press"),
        KeyCategory.ArrowUp => ("Up arrow", "Cue that rises in pitch"),
        KeyCategory.ArrowDown => ("Down arrow", "Cue that falls in pitch"),
        KeyCategory.ArrowLeft => ("Left arrow", "Lower cue, from the left side"),
        KeyCategory.ArrowRight => ("Right arrow", "Higher cue, from the right side"),
        KeyCategory.OtherKeys => ("Other keys", "F1–F24, Home, End, Page Up/Down, Insert"),
        _ => (category.ToString(), ""),
    };
}
