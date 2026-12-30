using System.Windows.Media.Imaging;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Cyph3rfall.Models;
using Color = System.Windows.Media.Color;

namespace Cyph3rfall.Rendering;

public sealed partial class RainCanvas
{
    public bool IsPrimary { get; set; } = true;
    public bool QuickPreview { get; set; }
    private double _time;
    private static readonly ColorPreset[] Cycle = [ColorPreset.Red, ColorPreset.Orange,
        ColorPreset.Amber, ColorPreset.MatrixGreen, ColorPreset.Cyan, ColorPreset.Blue,
        ColorPreset.Purple, ColorPreset.Pink];

    private (Color Trail, Color Head) Palette()
    {
        var preset = Settings.ColorPreset;
        if (!Settings.Spectrafall)
            return (ColorPresetPalette.Foreground(preset), ColorPresetPalette.Head(preset));

        int start = Array.IndexOf(Cycle, preset);
        double phase = _time * (QuickPreview ? 8 : 1) / (Settings.SpectrafallSpeed switch
            { 0 => 90, 2 => 20, _ => 45 });
        int i = (int)phase;
        var from = i == 0 ? preset : Cycle[(start + i) % Cycle.Length];
        var to = Cycle[(start + i + 1) % Cycle.Length];
        byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * (phase - i));
        Color Blend(Color a, Color b) => Color.FromRgb(Mix(a.R,b.R),Mix(a.G,b.G),Mix(a.B,b.B));
        return (Blend(ColorPresetPalette.Foreground(from),ColorPresetPalette.Foreground(to)),
            Blend(ColorPresetPalette.Head(from),ColorPresetPalette.Head(to)));
    }

    // The whole block moves together. Different periods keep the path from
    // repeating every few minutes. Limit travel on ultrawide displays.
    internal static Point ClockCenter(double width, double height, double seconds) => new(
        width * .5 + Math.Min(18, width * .0045) * Math.Sin(Math.Tau * seconds / 660),
        height * .22 + Math.Min(12, height * .0055) * Math.Sin(Math.Tau * seconds / 780));

    // Match the Mac clock's two shades, including interpolated Spectrafall colors.
    internal static (Color Time, Color Date) ClockColors(
        (Color Trail, Color Head) palette, bool match, bool translucent)
    {
        Color time = match ? palette.Head : Colors.White;
        Color date = match ? palette.Trail : Colors.White;
        if (translucent)
        {
            time.A = match ? (byte)209 : (byte)166;
            date.A = 166;
        }
        return (time,date);
    }

    private void DrawOverlay(DrawingContext dc)
    {
        var s = Settings;
        if (s.PrimaryDisplayOnly && !IsPrimary) return;
        if (!s.HazeMode && (s.ShowClock || s.ShowDate))
            DrawClearClock(dc, s);
        if (!s.MessageEnabled || (s.HazeMode && s.MessageHaze)) return;
        if (MessageRow is { Lit: > 0 } row)
            DrawMessage(dc, row, Palette());
    }

    // 关闭朦胧模式时恢复原清晰字体时钟：直接由 FormattedText 绘制时间与日期，
    // 保留字体、字号、半透明与颜色联动，并沿用轻微漂移位置。
    private void DrawClearClock(DrawingContext dc, Cyph3rfallSettings s)
    {
        var now = DateTime.Now;
        string timeText = s.ShowClock ? now.ToString("t") : "";
        string dateText = s.ShowDate ? now.ToString("D") : "";
        var colors = ClockColors(Palette(), s.ClockColorTiedToPreset, s.TranslucentClock);
        string font = ClockFonts.Installed.Resolve(s.ClockFont);
        FormattedText Shape(string value, double em, Color color) => new(value, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(font), Math.Max(1, em),
            new SolidColorBrush(color), 1.0);

        var time = timeText.Length > 0 ? Shape(timeText, s.ClockSize, colors.Time) : null;
        var date = dateText.Length > 0 ? Shape(dateText, s.ClockSize * 0.38, colors.Date) : null;
        double gap = time != null && date != null ? s.ClockSize * 0.055 : 0;
        double totalH = (time?.Height ?? 0) + gap + (date?.Height ?? 0);
        double totalW = Math.Max(time?.Width ?? 0, date?.Width ?? 0);
        double scale = Math.Min(1, Math.Min(
            (ActualHeight * 0.80) / Math.Max(1, totalH),
            (ActualWidth * 0.94) / Math.Max(1, totalW)));
        var center = ClockCenter(ActualWidth, ActualHeight, _time);

        dc.PushTransform(new TranslateTransform(center.X - totalW * scale / 2, center.Y - totalH * scale / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        if (time != null)
            dc.DrawText(time, new Point((totalW - time.Width) / 2, 0));
        if (date != null)
            dc.DrawText(date, new Point((totalW - date.Width) / 2, (time?.Height ?? 0) + gap));
        dc.Pop();
        dc.Pop();
    }

    private Geometry[] _letters = [];
    private (GlyphRaster Mask, Int32Rect Bounds)[] _letterHalos = [];
    private (GlyphRaster Mask, Int32Rect Bounds)[] _letterHazeMasks = [];

    private (GlyphRaster, Int32Rect) LetterHalo(Geometry shape) =>
        BlurredLetter(shape, (int)Math.Ceiling(12 * _dpi.DpiScaleY));

    private (GlyphRaster, Int32Rect) BlurredLetter(Geometry shape, int radius)
    {
        var bounds = shape.Bounds;
        if (bounds.IsEmpty) return (GlyphRaster.FromPbgra32(new byte[4], 1), Int32Rect.Empty);
        int x = (int)Math.Floor(bounds.Left), y = (int)Math.Floor(bounds.Top);
        int side = (int)Math.Ceiling(Math.Max(bounds.Right - x, bounds.Bottom - y));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-x, -y));
            dc.DrawGeometry(Brushes.White, null, shape);
            dc.Pop();
        }
        var image = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels = new byte[side * side * 4];
        image.CopyPixels(pixels, side * 4, 0);
        int width = side + 2 * radius;
        return (GlyphAtlas.Blur(GlyphRaster.FromPbgra32(pixels, side), side, radius),
            new Int32Rect(x - radius, y - radius, width, width));
    }

    // 按实际字宽与半倍字距连续排布消息字：字间空白较上一版减半，
    // 同时保证 36 号等大字号不重叠，并与点亮该字的雨滴列组保持对齐。
    private double MessageStride(string phrase, double baseStep, double pxSize)
    {
        if (string.IsNullOrEmpty(phrase)) return 1;
        var typeface = new Typeface(ClockFonts.Installed.Resolve(Settings.MessageFont));
        double widest = 0;
        foreach (int offset in StringInfo.ParseCombiningCharacters(phrase))
        {
            var text = new FormattedText(StringInfo.GetNextTextElement(phrase, offset),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface,
                Math.Max(1, pxSize), Brushes.White, 1);
            widest = Math.Max(widest, text.Width);
        }
        double desired = widest + Math.Max(2, pxSize * 0.09);
        return Math.Max(1, desired / Math.Max(1, baseStep));
    }

    // 消息与时间/日期共用同一套配色，跟随配色联动与半透明时钟开关。
    private Color MessageInk((Color Trail, Color Head) palette, bool bright)
    {
        var (time, date) = ClockColors(palette, Settings.ClockColorTiedToPreset, Settings.TranslucentClock);
        return bright ? time : date;
    }

    private double PrepareMessage(RainMessage row, double offset, double step, double cell)
    {
        string font = ClockFonts.Installed.Resolve(Settings.MessageFont);
        double pxSize = Settings.MessageSize * _dpi.DpiScaleY;
        FormattedText Shape(string value) => new(value, CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(font), Math.Max(1, pxSize), Brushes.White, 1);
        // 单列时保留原有的字模原点微调；跨列时字中心直接对齐列组中点。
        double shift = row.Stride > 1.01 ? 0 : (step - Shape("M").Width) / 2;
        _letters = new Geometry[row.Letters.Length];
        for (int i = 0; i < row.Letters.Length; i++)
        {
            var text = Shape(row.Letters[i]);
            double center = offset + (row.First + (i + 0.5) * row.Stride) * step;
            var glyph = text.BuildGeometry(new Point(Math.Round(center - text.Width / 2), row.Y - text.Height / 2));
            glyph.Freeze();
            _letters[i] = glyph;
        }
        int hazeRadius = (int)Math.Clamp(Math.Round(pxSize * 0.09), 2d, 6d);
        _letterHalos = _letters.Select(LetterHalo).ToArray();
        _letterHazeMasks = _letters.Select(g => BlurredLetter(g, hazeRadius)).ToArray();
        return shift;
    }

    private void DrawMessage(DrawingContext dc, RainMessage row, (Color Trail, Color Head) palette)
    {
        double a = row.Alpha;
        var ink = new SolidColorBrush(MessageInk(palette, a > .5))
            { Opacity = a > .5 ? a : Math.Min(1, a * 1.4) };
        dc.PushTransform(new ScaleTransform(1 / _dpi.DpiScaleX, 1 / _dpi.DpiScaleY));
        for (int i = 0; i < _letters.Length; i++)
        {
            if ((row.Lit & (1u << i)) == 0) continue;
            dc.DrawGeometry(ink, null, _letters[i]);
        }
        dc.Pop();
    }
}
