using Clickable.Core.Keyboard;

namespace Clickable.App.UI;

/// <summary>A tile in the keyboard test area that lights up when a key of its category is pressed.</summary>
internal sealed class KeyTileViewModel : ObservableObject
{
    private bool _isLit;

    public KeyTileViewModel(KeyCategory category, string label)
    {
        Category = category;
        Label = label;
        AccessibleName = CategoryViewModel.Describe(category).Name;
    }

    /// <summary>Spoken name for screen readers (the visible label may be an arrow symbol).</summary>
    public string AccessibleName { get; }

    public KeyCategory Category { get; }

    public string Label { get; }

    public long LitAtMs { get; set; }

    public bool IsLit
    {
        get => _isLit;
        set => SetField(ref _isLit, value);
    }
}
