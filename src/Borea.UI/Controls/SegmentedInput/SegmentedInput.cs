using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// A row of choices that sets a value, in the box of a field: its parts are buttons with the <c>segment</c> look, of
/// equal width, and the screen marks the chosen one with the class <c>active</c>. It only draws the box and places
/// the parts; the screen keeps which one is chosen.
/// </summary>
public sealed class SegmentedInput : ItemsControl;
