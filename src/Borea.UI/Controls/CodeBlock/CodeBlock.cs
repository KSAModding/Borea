using Avalonia.Controls;

namespace Borea.UI;

/// <summary>
/// A box with text that a program wrote or reads, in the mono font: a file, a log, the changed lines of a file. A text
/// as the content can be selected and copied. A screen that colors its lines, or lets them scroll, gives its own control
/// as the content instead.
/// </summary>
public sealed class CodeBlock : ContentControl;
