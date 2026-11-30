using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace dotwinuigui;

/// <summary>
/// A lightweight <see cref="Button"/> that displays the system pointing-hand cursor on hover.
/// </summary>
public sealed partial class HandCursorButton : Button
{
    public HandCursorButton()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
    }
}
