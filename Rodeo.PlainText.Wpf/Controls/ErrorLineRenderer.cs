using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Rendering;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Paints a red band behind the line the parser reported as wrong. AvalonEdit calls Draw whenever it repaints the background layer.
/// </summary>
internal sealed class ErrorLineRenderer : IBackgroundRenderer
{
    // Semi-transparent, so the current-line highlight and any text selection still show through
    private static readonly Brush Fill = CreateFill();

    public long? LineNumber { get; set; }

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        var document = textView.Document;
        if (LineNumber is not long lineNumber || document == null || document.LineCount == 0 || lineNumber < 1)
        {
            return;
        }

        // Some parsers report errors at the end of the text as one line past the end, so mark the last line instead
        var line = (int)Math.Min(lineNumber, document.LineCount);

        // Only lines on screen have a visual line. If the error is scrolled out of view, there's nothing to draw
        var visualLine = textView.GetVisualLine(line);
        if (visualLine == null)
        {
            return;
        }

        var top = visualLine.VisualTop - textView.ScrollOffset.Y;
        drawingContext.DrawRectangle(Fill, null, new Rect(0, top, textView.ActualWidth, visualLine.Height));
    }

    private static Brush CreateFill()
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0x40, 0x40));
        // A frozen brush can't change, which lets WPF share it safely and draw it faster
        brush.Freeze();
        return brush;
    }
}
