using Content.Client.Stylesheets;
using Content.Shared._CE.LockKey;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._CE.LockKey.UI;

/// <summary>
/// A pin code display with a keypad. Raises <see cref="OnCodeEntered"/> once all digits are typed.
/// </summary>
public sealed class CECodeLockControl : BoxContainer
{
    public event Action<List<int>>? OnCodeEntered;

    private readonly Label _display;
    private readonly List<int> _typed = new();

    private List<int>? _current;
    private int _length = 4;

    public CECodeLockControl()
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 4;

        _display = new Label { HorizontalAlignment = HAlignment.Center };
        _display.AddStyleClass(StyleClass.LabelHeading);
        AddChild(_display);

        var keys = new BoxContainer { Orientation = LayoutOrientation.Horizontal, HorizontalAlignment = HAlignment.Center };
        for (var digit = CESharedLockKeySystem.MinHeight; digit <= CESharedLockKeySystem.MaxHeight; digit++)
        {
            var value = digit;
            var key = new Button { Text = value.ToString(), MinWidth = 34 };
            key.AddStyleClass(value == CESharedLockKeySystem.MinHeight ? "OpenRight" : "OpenBoth");
            key.OnPressed += _ => Type(value);
            keys.AddChild(key);
        }

        var erase = new Button { Text = "←", MinWidth = 34 };
        erase.AddStyleClass("OpenLeft");
        erase.OnPressed += _ =>
        {
            if (_typed.Count > 0)
                _typed.RemoveAt(_typed.Count - 1);

            UpdateDisplay();
        };
        keys.AddChild(erase);
        AddChild(keys);
    }

    /// <param name="current">Code shown while nothing is typed, null to hide it.</param>
    public void SetCode(int length, List<int>? current)
    {
        _length = length;
        _current = current;
        UpdateDisplay();
    }

    private void Type(int digit)
    {
        _typed.Add(digit);
        if (_typed.Count >= _length)
        {
            var code = new List<int>(_typed);
            _typed.Clear();
            OnCodeEntered?.Invoke(code);
        }

        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        var shown = _typed.Count > 0 ? _typed : _current;
        var cells = new string[_length];
        for (var i = 0; i < _length; i++)
        {
            cells[i] = shown != null && i < shown.Count ? shown[i].ToString() : "–";
        }

        var text = string.Join("  ", cells);
        if (_display.Text != text)
            _display.Text = text;
    }
}
