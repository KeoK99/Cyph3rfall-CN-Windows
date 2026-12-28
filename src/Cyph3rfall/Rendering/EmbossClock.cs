using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using FlowDirection = System.Windows.FlowDirection;

namespace Cyph3rfall.Rendering;

/// <summary>
/// 1.1 动态浮雕字符时钟：时间/日期不再是普通文字叠加层，而是由持续下落的
/// 雨滴字符构成。文字轮廓先栅格化为高度掩模，再按左上光源计算浮雕明暗；
/// 每个字符格随时间向下滚动并随机更换字符，叠加流动光泽与投影，形成会
/// 呼吸、会下落的立体字。掩模与高度场按内容缓存，每帧只重绘可见字符。
/// </summary>
public sealed partial class RainCanvas
{
    private readonly EmbossClock _embossClock = new();

    private void DrawEmbossClock(DrawingContext dc, string timeText, string dateText,
        Color timeColor, Color dateColor, string font, double size, bool translucent)
    {
        var bitmap = _embossClock.Render(timeText, dateText, font, size,
            timeColor, dateColor, translucent, _pixelWidth, _pixelHeight,
            _dpi.DpiScaleX, _dpi.DpiScaleY, _time, Settings.SpeedMultiplier);
        if (bitmap is null) return;
        var center = ClockCenter(ActualWidth, ActualHeight, _time);
        double dipW = bitmap.PixelWidth / _dpi.DpiScaleX;
        double dipH = bitmap.PixelHeight / _dpi.DpiScaleY;
        dc.DrawImage(bitmap, new Rect(center.X - dipW / 2, center.Y - dipH / 2, dipW, dipH));
    }
}

internal sealed class EmbossClock
{
    private static readonly Typeface MonoTypeface = new("Consolas");
    private readonly GlyphAtlas _atlas = new();
    private WriteableBitmap? _bitmap;
    private byte[] _mask = [];
    private float[] _relief = [];
    private byte[] _rowKind = [];
    private float[] _columnSeed = [];
    private int _w, _h, _cell;
    private string _key = "";

    public WriteableBitmap? Render(string timeText, string dateText, string font, double size,
        Color timeColor, Color dateColor, bool translucent, int pixelWidth, int pixelHeight,
        double scaleX, double scaleY, double time, double speedMultiplier)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0 || scaleX <= 0 || scaleY <= 0) return null;
        int w = Math.Min(1600, Math.Max(64, (int)Math.Round(pixelWidth * 0.86)));
        int h = Math.Min(480, Math.Max(48, (int)Math.Round(pixelHeight * 0.20)));
        double pxSize = Math.Max(1, size * scaleY);
        int cell = (int)Math.Clamp(Math.Round(pxSize * 0.09), 7d, 13d);

        if (_bitmap is null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
        {
            _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
            _w = w;
            _h = h;
            _mask = new byte[w * h * 4];
            _relief = new float[w * h];
            _rowKind = new byte[w * h];
            _columnSeed = new float[(w + cell - 1) / cell + 1];
            for (int c = 0; c < _columnSeed.Length; c++)
                _columnSeed[c] = (Hash(c, 17, 31) & 0x00ffffff) / (float)0x01000000;
            _key = "";
        }

        string key = $"{timeText}|{dateText}|{font}|{size}|{timeColor}|{dateColor}|{w}|{h}|{scaleY}";
        if (key != _key)
        {
            BuildMask(timeText, dateText, font, pxSize, w, h);
            _key = key;
        }
        if (_cell != cell || _atlas.CellPixelSize != cell)
        {
            _atlas.Configure(cell, MonoTypeface, cell * 1.02);
            _cell = cell;
        }
        DrawFrame(timeColor, dateColor, translucent, time, speedMultiplier);
        return _bitmap;
    }

    private void BuildMask(string timeText, string dateText, string font, double pxSize, int w, int h)
    {
        Array.Clear(_mask);
        Array.Clear(_relief);
        Array.Clear(_rowKind);

        FormattedText Shape(string text, double em) => new(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(font), Math.Max(1, em), Brushes.White, 1.0);

        var time = timeText.Length > 0 ? Shape(timeText, pxSize) : null;
        var date = dateText.Length > 0 ? Shape(dateText, pxSize * 0.40) : null;
        double gap = time != null && date != null ? pxSize * 0.045 : 0;
        double totalH = (time?.Height ?? 0) + gap + (date?.Height ?? 0);
        double totalW = Math.Max(time?.Width ?? 0, date?.Width ?? 0);
        double scale = Math.Min(1, Math.Min(h * 0.92 / Math.Max(1, totalH), w * 0.94 / Math.Max(1, totalW)));
        double yTimeTop = -totalH / 2;
        double yDateTop = yTimeTop + (time?.Height ?? 0) + gap;
        double yDateBottom = yDateTop + (date?.Height ?? 0);

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.PushTransform(new TranslateTransform(w / (2 * scale), h / (2 * scale)));
            if (time != null) dc.DrawText(time, new Point(-time.Width / 2, yTimeTop));
            if (date != null) dc.DrawText(date, new Point(-date.Width / 2, yDateTop));
            dc.Pop();
            dc.Pop();
        }
        var raster = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        raster.Render(visual);
        raster.CopyPixels(_mask, w * 4, 0);

        int timeTop = (int)Math.Floor(h / 2 + yTimeTop * scale);
        int timeBottom = (int)Math.Ceiling(h / 2 + (yTimeTop + (time?.Height ?? 0)) * scale);
        int dateTop = (int)Math.Floor(h / 2 + yDateTop * scale);
        int dateBottom = (int)Math.Ceiling(h / 2 + yDateBottom * scale);
        for (int y = 0; y < h; y++)
        {
            byte kind = time != null && y >= timeTop && y <= timeBottom ? (byte)1
                : date != null && y >= dateTop && y <= dateBottom ? (byte)2 : (byte)0;
            for (int x = 0; x < w; x++) _rowKind[y * w + x] = kind;
        }

        // 3x3 平滑得到高度场，再用左上光源的梯度做凸起浮雕。
        var height = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                int n = 0;
                for (int ky = -1; ky <= 1; ky++)
                    for (int kx = -1; kx <= 1; kx++)
                    {
                        int xx = x + kx, yy = y + ky;
                        if ((uint)xx >= (uint)w || (uint)yy >= (uint)h) continue;
                        sum += _mask[(yy * w + xx) * 4 + 3];
                        n++;
                    }
                height[y * w + x] = sum / n;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float left = height[y * w + Math.Max(0, x - 1)];
                float right = height[y * w + Math.Min(w - 1, x + 1)];
                float up = height[Math.Max(0, y - 1) * w + x];
                float down = height[Math.Min(h - 1, y + 1) * w + x];
                float shade = 0.92f + (-(right - left) - (down - up)) / 255f * 2.4f;
                _relief[y * w + x] = Math.Clamp(shade, 0.45f, 1.50f);
            }
    }

    private unsafe void DrawFrame(Color timeColor, Color dateColor, bool translucent,
        double time, double speedMultiplier)
    {
        var bitmap = _bitmap!;
        int w = _w, h = _h, cell = _cell;
        var glyphs = MatrixGlyphPool.Glyphs;
        double fall = time * cell * 3.4 * Math.Clamp(speedMultiplier, 0.25, 3.0);
        int cols = (w + cell - 1) / cell;
        int rows = (h + cell - 1) / cell + 2;

        bitmap.Lock();
        try
        {
            byte* ptr = (byte*)bitmap.BackBuffer;
            int stride = bitmap.BackBufferStride;
            new Span<byte>(ptr, stride * h).Clear();

            for (int c = 0; c < cols; c++)
            {
                double shifted = fall + _columnSeed[Math.Min(c, _columnSeed.Length - 1)] * cell;
                int seq = (int)Math.Floor(shifted / cell);
                double offset = shifted - seq * cell;
                int cx = c * cell;
                for (int r = -1; r < rows; r++)
                {
                    int py = (int)Math.Round(r * cell + offset);
                    if (py + cell <= 0 || py >= h) continue;

                    int x0 = Math.Max(0, cx), x1 = Math.Min(w, cx + cell);
                    int y0 = Math.Max(0, py), y1 = Math.Min(h, py + cell);
                    float coverageSum = 0, reliefSum = 0;
                    int timeHits = 0, dateHits = 0, samples = 0;
                    for (int yy = y0; yy < y1; yy += 2)
                        for (int xx = x0; xx < x1; xx += 2)
                        {
                            int idx = yy * w + xx;
                            coverageSum += _mask[idx * 4 + 3];
                            reliefSum += _relief[idx];
                            if (_rowKind[idx] == 1) timeHits++;
                            else if (_rowKind[idx] == 2) dateHits++;
                            samples++;
                        }
                    if (samples == 0 || coverageSum < samples * 255f * 0.06f) continue;
                    byte kind = timeHits >= dateHits ? (byte)1 : (byte)2;
                    if (timeHits == 0 && dateHits == 0) continue;

                    float coverage = coverageSum / (samples * 255f);
                    float relief = reliefSum / samples;
                    char ch = glyphs[Hash(c, r, seq) % glyphs.Length];
                    var raster = _atlas.Mask(ch, 0);
                    if (raster.Runs.Length == 0) continue;

                    Color baseColor = kind == 1 ? timeColor : dateColor;
                    // 向白色提亮，避免跟随暗色雨滴预设时字符浮雕难以辨认。
                    float lift = kind == 1 ? 0.32f : 0.22f;
                    baseColor = Color.FromRgb(
                        (byte)(baseColor.R + (255 - baseColor.R) * lift),
                        (byte)(baseColor.G + (255 - baseColor.G) * lift),
                        (byte)(baseColor.B + (255 - baseColor.B) * lift));
                    float shimmer = 0.90f + 0.10f * (float)Math.Sin(time * 2.8 + c * 0.37 - py * 0.045);
                    float shade = relief * shimmer;
                    float alphaScale = (translucent ? (kind == 1 ? 1.0f : 0.94f) : 1f)
                        * Math.Clamp(0.85f + shade * 0.15f, 0.70f, 1.15f);

                    // 按字形掩模逐像素裁切，时间与日期轮廓清晰可读；
                    // 右下 1px 暗影 + 主字，强化凸起浮雕立体感。
                    DrawRaster(ptr, stride, w, h, raster, cx + 1, py + 1,
                        baseColor, shade * 0.28f, alphaScale * 0.40f, _mask);
                    DrawRaster(ptr, stride, w, h, raster, cx, py,
                        baseColor, shade, alphaScale, _mask);
                }
            }
            bitmap.AddDirtyRect(new Int32Rect(0, 0, w, h));
        }
        finally
        {
            bitmap.Unlock();
        }
    }

    private static unsafe void DrawRaster(byte* ptr, int stride, int w, int h, GlyphRaster raster,
        int destX, int destY, Color color, float shade, float alphaScale, byte[] mask)
    {
        float highlight = Math.Max(0f, shade - 1f);
        byte r = (byte)Math.Clamp(color.R * shade + highlight * 180f, 0, 255);
        byte g = (byte)Math.Clamp(color.G * shade + highlight * 180f, 0, 255);
        byte b = (byte)Math.Clamp(color.B * shade + highlight * 180f, 0, 255);

        fixed (byte* src = raster.Pixels)
        {
            foreach (var run in raster.Runs)
            {
                int ty = destY + run.Y;
                if ((uint)ty >= (uint)h) continue;
                int sx = destX + run.X;
                int tx = sx, len = run.Length;
                if (tx < 0) { len += tx; tx = 0; }
                if (tx + len > w) len = w - tx;
                if (len <= 0) continue;

                byte* s = src + run.PixelOffset + (tx - sx) * 4;
                byte* d = ptr + ty * stride + tx * 4;
                int maskRow = ty * w * 4;
                for (int i = 0; i < len; i++)
                {
                    int a = (int)(s[3] * alphaScale);
                    if (a > 0)
                    {
                        // 只保留落在时间/日期字形掩模内的像素，确保轮廓清晰。
                        a = a * mask[maskRow + tx * 4 + 3] / 255;
                        if (a > 0)
                        {
                            // Pbgra32 预乘 alpha 合成
                            int inv = 255 - a;
                            int da = d[3];
                            d[0] = (byte)(b * a / 255 + d[0] * inv / 255);
                            d[1] = (byte)(g * a / 255 + d[1] * inv / 255);
                            d[2] = (byte)(r * a / 255 + d[2] * inv / 255);
                            d[3] = (byte)Math.Min(255, a + da * inv / 255);
                        }
                    }
                    s += 4;
                    d += 4;
                    tx++;
                }
            }
        }
    }

    private static int Hash(int c, int r, int seq)
    {
        unchecked
        {
            uint h = (uint)(c * 73856093) ^ (uint)(r * 19349663) ^ (uint)(seq * 83492791);
            h ^= h >> 16;
            h *= 0x7feb352d;
            h ^= h >> 15;
            h *= 0x846ca68b;
            h ^= h >> 16;
            return (int)(h & 0x7fffffff);
        }
    }
}
