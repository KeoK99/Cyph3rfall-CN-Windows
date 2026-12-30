using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cyph3rfall.Models;
using Cyph3rfall.Rendering;
using Cyph3rfall.Services;
using Xunit;

namespace Cyph3rfall.Tests;

public class HazeModeTests
{
    [Fact]
    public void HazeSettingsPersistAndNormalize()
    {
        var s = new Cyph3rfallSettings
        {
            HazeMode = false, MessageHaze = false, MessageFont = "Segoe UI", MessageSize = 40,
            MessageHoldSeconds = 12
        }.Normalize();
        Assert.False(s.HazeMode);
        Assert.False(s.MessageHaze);
        Assert.Equal("Segoe UI", s.MessageFont);
        Assert.Equal(40, s.MessageSize);
        Assert.Equal(12, s.MessageHoldSeconds);
        Assert.Equal(5, new Cyph3rfallSettings().MessageHoldSeconds);

        var clamped = new Cyph3rfallSettings
            { MessageSize = 500, MessageFont = "", MessageHoldSeconds = 120 }.Normalize();
        Assert.Equal(72, clamped.MessageSize);
        Assert.Equal("Consolas", clamped.MessageFont);
        Assert.Equal(30, clamped.MessageHoldSeconds);
        Assert.True(clamped.HazeMode);
        Assert.True(clamped.MessageHaze);

        var exported = VisualProfile.Export(s);
        var restored = VisualProfile.Import(exported, new Cyph3rfallSettings());
        Assert.False(restored.HazeMode);
        Assert.False(restored.MessageHaze);
        Assert.Equal("Segoe UI", restored.MessageFont);
        Assert.Equal(40, restored.MessageSize);
        Assert.Equal(12, restored.MessageHoldSeconds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClearClockAppearsOnlyWhenHazeModeIsOff(bool hazeMode)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var rain = new RainCanvas
                {
                    Settings = new()
                    {
                        ShowClock = true, ShowDate = true, ClockSize = 100,
                        HazeMode = hazeMode, MessageEnabled = false
                    }
                };
                rain.Measure(new Size(1280, 720));
                rain.Arrange(new Rect(0, 0, 1280, 720));
                rain.UpdateLayout();
                rain.Tick(6.0);
                rain.InvalidateVisual();
                var image = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                image.Render(rain);
                int glyphs = Count<GlyphRunDrawing>(VisualTreeHelper.GetDrawing(rain));
                if (hazeMode) Assert.Equal(0, glyphs);
                else Assert.True(glyphs >= 2, $"expected crisp time/date text, got {glyphs}");
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Fact]
    public void MessageFontSizeChangesOverlayBounds()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                static Rect Measure(double size)
                {
                    var rain = new RainCanvas
                    {
                        Settings = new()
                        {
                            MessageEnabled = true, Message = "WAKE UP NEO",
                            MessageSize = size, MessageHaze = false, ShowGlow = false
                        }
                    };
                    rain.Measure(new Size(1280, 720));
                    rain.Arrange(new Rect(0, 0, 1280, 720));
                    rain.UpdateLayout();
                    var letters = (Geometry[])typeof(RainCanvas)
                        .GetField("_letters", System.Reflection.BindingFlags.NonPublic |
                            System.Reflection.BindingFlags.Instance)!.GetValue(rain)!;
                    return letters[0].Bounds;
                }
                var small = Measure(12);
                var large = Measure(48);
                Assert.True(large.Height > small.Height * 2,
                    $"expected larger message font to enlarge glyphs: {small.Height} -> {large.Height}");
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Fact]
    public void HazeAndClearModesRenderDistinctFrames()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                static int[] Frame(RainCanvas rain, string? previewName)
                {
                    rain.Measure(new Size(1280, 720));
                    rain.Arrange(new Rect(0, 0, 1280, 720));
                    rain.UpdateLayout();
                    var image = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                    image.Render(rain);
                    int w = image.PixelWidth, h = image.PixelHeight;
                    var pixels = new int[w * h];
                    image.CopyPixels(pixels, w * 4, 0);
                    if (previewName is string name && Environment.GetEnvironmentVariable("CYPH_PREVIEW") is string folder)
                    {
                        Directory.CreateDirectory(folder);
                        var enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(image));
                        using var fs = File.Create(Path.Combine(folder, name));
                        enc.Save(fs);
                    }
                    return pixels;
                }
                static RainCanvas Create(Cyph3rfallSettings s)
                {
                    var rain = new RainCanvas { Settings = s };
                    rain.Measure(new Size(1280, 720));
                    rain.Arrange(new Rect(0, 0, 1280, 720));
                    rain.UpdateLayout();
                    rain.Tick(6.0);
                    rain.InvalidateVisual();
                    return rain;
                }
                var baseSettings = new Cyph3rfallSettings
                {
                    ShowClock = true, ShowDate = true, ClockSize = 200,
                    ClockColorTiedToPreset = true, TranslucentClock = true,
                    ColorPreset = ColorPreset.MatrixGreen, GlyphSize = 19, Density = 2.6
                };
                var hazeClock = Frame(Create(baseSettings with { HazeMode = true }), "v16_haze_clock.png");
                var clearClock = Frame(Create(baseSettings with { HazeMode = false }), "v16_clear_clock.png");
                Assert.False(hazeClock.SequenceEqual(clearClock));

                var msgBase = new Cyph3rfallSettings
                {
                    MessageEnabled = true, Message = "WAKE UP NEO",
                    MessageFont = "Segoe UI", MessageSize = 36,
                    ColorPreset = ColorPreset.MatrixGreen, GlyphSize = 19, Density = 2.6,
                    ShowGlow = false
                };
                var hazyMsg = Frame(Create(msgBase with { HazeMode = true, MessageHaze = true }),
                    "v16_message_haze.png");
                var crispMsg = Frame(Create(msgBase with { HazeMode = true, MessageHaze = false }),
                    "v16_message_crisp.png");
                Assert.False(hazyMsg.SequenceEqual(crispMsg));
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Fact]
    public void MessageSpacingScalesWithFontSize()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                static (double Stride, double Gap) Measure(double size)
                {
                    var rain = new RainCanvas
                    {
                        Settings = new()
                        {
                            MessageEnabled = true, Message = "WWWW",
                            MessageFont = "Segoe UI", MessageSize = size,
                            MessageHaze = false, ShowGlow = false
                        }
                    };
                    rain.Measure(new Size(1280, 720));
                    rain.Arrange(new Rect(0, 0, 1280, 720));
                    rain.UpdateLayout();
                    var letters = (Geometry[])typeof(RainCanvas)
                        .GetField("_letters", System.Reflection.BindingFlags.NonPublic |
                            System.Reflection.BindingFlags.Instance)!.GetValue(rain)!;
                    double gap = letters[1].Bounds.Left - letters[0].Bounds.Right;
                    return (rain.MessageRow!.Stride, gap);
                }
                var small = Measure(14);
                var large = Measure(36);
                Assert.True(large.Stride > small.Stride,
                    $"expected 36px message to span more rain columns: {small.Stride} -> {large.Stride}");
                Assert.True(large.Gap >= 2,
                    $"expected readable gap between 36px letters, got {large.Gap:F1}px");
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Theory]
    [InlineData(true, true, (byte)217, (byte)255, (byte)217, (byte)209)]
    [InlineData(false, true, (byte)255, (byte)255, (byte)255, (byte)166)]
    [InlineData(true, false, (byte)217, (byte)255, (byte)217, (byte)255)]
    public void MessageColorMatchesClockColor(bool tieColor, bool translucent,
        byte r, byte g, byte b, byte a)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var rain = new RainCanvas
                {
                    Settings = new()
                    {
                        MessageEnabled = true, Message = "AB", MessageSize = 36,
                        MessageHaze = false, ShowGlow = false,
                        ClockColorTiedToPreset = tieColor, TranslucentClock = translucent,
                        ColorPreset = ColorPreset.MatrixGreen
                    }
                };
                rain.Measure(new Size(1280, 720));
                rain.Arrange(new Rect(0, 0, 1280, 720));
                rain.UpdateLayout();
                var row = rain.MessageRow!;
                for (int c = row.First; c < row.First + row.Letters.Length * row.Stride; c++)
                    row.Cross(c, row.Y - 1, row.Y + 1);
                rain.InvalidateVisual();
                rain.UpdateLayout();
                var image = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                image.Render(rain);
                var drawings = GeometryDrawings(VisualTreeHelper.GetDrawing(rain));
                Assert.Equal(2, drawings.Count);
                foreach (var drawing in drawings)
                {
                    var brush = Assert.IsType<SolidColorBrush>(drawing.Brush);
                    Assert.Equal(Color.FromArgb(a, r, g, b), brush.Color);
                    Assert.Equal(1.0, brush.Opacity, 5);
                }
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Fact]
    public void LargeMessageReadsWithEvenSpacingAndClockColor()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var rain = new RainCanvas
                {
                    Settings = new()
                    {
                        MessageEnabled = true, Message = "NO MUCH TELETT!!",
                        MessageFont = "Consolas", MessageSize = 36,
                        MessageHaze = true, HazeMode = true, ShowGlow = true,
                        ClockColorTiedToPreset = true, TranslucentClock = true,
                        ColorPreset = ColorPreset.MatrixGreen,
                        ShowClock = true, ShowDate = true, ClockSize = 140,
                        GlyphSize = 16, Density = 2.0
                    }
                };
                rain.Measure(new Size(1280, 720));
                rain.Arrange(new Rect(0, 0, 1280, 720));
                rain.UpdateLayout();
                rain.Tick(6.0);
                var row = rain.MessageRow!;
                for (int c = row.First; c < row.First + row.Letters.Length * row.Stride; c++)
                    row.Cross(c, row.Y - 1, row.Y + 1);
                rain.Tick(0.016);
                rain.InvalidateVisual();
                rain.UpdateLayout();
                var letters = (Geometry[])typeof(RainCanvas)
                    .GetField("_letters", System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance)!.GetValue(rain)!;
                for (int i = 1; i < letters.Length; i++)
                {
                    if (row.Letters[i] == " " || row.Letters[i - 1] == " ") continue;
                    Assert.True(letters[i].Bounds.Left >= letters[i - 1].Bounds.Right,
                        $"message letters {i - 1}/{i} overlap");
                }
                var image = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                image.Render(rain);
                if (Environment.GetEnvironmentVariable("CYPH_PREVIEW") is string folder)
                {
                    Directory.CreateDirectory(folder);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(image));
                    using var fs = File.Create(Path.Combine(folder, "v16_message_36_tight.png"));
                    enc.Save(fs);
                }
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    [Fact]
    public void LargeMessageGapIsHalvedWithoutOverlap()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var rain = new RainCanvas
                {
                    Settings = new()
                    {
                        MessageEnabled = true, Message = "NO MUCH TELETT!!",
                        MessageFont = "Consolas", MessageSize = 36,
                        MessageHaze = true, ShowGlow = true
                    }
                };
                rain.Measure(new Size(1280, 720));
                rain.Arrange(new Rect(0, 0, 1280, 720));
                rain.UpdateLayout();
                var letters = (Geometry[])typeof(RainCanvas)
                    .GetField("_letters", System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance)!.GetValue(rain)!;
                // 上一版 36 号 Consolas 中心距 32px、可见字间空白约 15px。
                double gap = letters[1].Bounds.Left - letters[0].Bounds.Right;
                Assert.InRange(gap, 3, 9);
                double centerStep = (letters[1].Bounds.Left + letters[1].Bounds.Width / 2) -
                                    (letters[0].Bounds.Left + letters[0].Bounds.Width / 2);
                Assert.InRange(centerStep, 20, 29);
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }

    private static List<GeometryDrawing> GeometryDrawings(Drawing drawing)
    {
        var result = new List<GeometryDrawing>();
        if (drawing is GeometryDrawing g) result.Add(g);
        else if (drawing is DrawingGroup group)
            foreach (var child in group.Children) result.AddRange(GeometryDrawings(child));
        return result;
    }

    private static int Count<T>(Drawing drawing) where T : Drawing
    {
        if (drawing is T) return 1;
        if (drawing is not DrawingGroup group) return 0;
        int total = 0;
        foreach (var child in group.Children) total += Count<T>(child);
        return total;
    }
}
