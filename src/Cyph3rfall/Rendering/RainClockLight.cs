using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;
using FlowDirection = System.Windows.FlowDirection;

namespace Cyph3rfall.Rendering;

/// <summary>
/// 1.3 雨幕亮度时钟：不绘制独立的时钟层、字符或雨痕。
/// 时间/日期只栅格化为柔和亮度场；主雨幕绘制每颗下落字符时，按字符格中心
/// 查询该场——落在笔画内的整颗字符被提亮，笔画外字符保持原样。轮廓完全由
/// 背景下落的字填充而成，与雨幕共用同一批列与轨迹，没有突兀的时钟块边界。
/// </summary>
internal sealed class RainClockLight
{
    private float[] _light = [];
    private byte[] _rowKind = [];
    private int _bw, _bh, _ox, _oy;
    private bool _enabled;
    private string _key = "";

    public void Prepare(string timeText, string dateText, string font, double size,
        double scaleX, double scaleY, double time, int w, int h)
    {
        // The full-screen window can transiently report a tiny size during its
        // first Arrange pass; skip the clock field until the canvas is large
        // enough to hold a meaningful mask.
        _enabled = w >= 16 && h >= 16 && scaleX > 0 && scaleY > 0;
        if (!_enabled)
        {
            _bw = _bh = _ox = _oy = _bx = _by = 0;
            return;
        }
        string key = $"{timeText}|{dateText}|{font}|{size}|{w}|{h}|{scaleX}|{scaleY}";
        if (key != _key)
        {
            Build(timeText, dateText, font, Math.Max(1, size * scaleY), w, h, scaleX, scaleY);
            _key = key;
        }
        double viewW = w / scaleX, viewH = h / scaleY;
        var origin = RainCanvas.ClockCenter(viewW, viewH, 0);
        var current = RainCanvas.ClockCenter(viewW, viewH, time);
        _ox = _bx + (int)Math.Round((current.X - origin.X) * scaleX);
        _oy = _by + (int)Math.Round((current.Y - origin.Y) * scaleY);
    }

    public bool Enabled => _enabled;
    private int _bx, _by;

    public unsafe void Apply(byte* ptr, int stride, int w, int h, bool translucent, bool tieColor)
    {
        if (!_enabled || _bw <= 0 || _bh <= 0) return;
        // 1.6：白色比 1.5 再减弱 30%（0.25/0.36 × 0.7）。
        float boostGain = translucent ? 2.00f : 2.70f;
        float whiteGain = (translucent ? 0.175f : 0.252f) * (tieColor ? 0.90f : 1.0f);
        int x0 = Math.Max(0, _ox), x1 = Math.Min(w, _ox + _bw);
        int y0 = Math.Max(0, _oy), y1 = Math.Min(h, _oy + _bh);
        for (int y = y0; y < y1; y++)
        {
            int row = (y - _oy) * _bw - _ox;
            byte* dst = ptr + y * stride;
            for (int x = x0; x < x1; x++)
            {
                int li = row + x;
                float light = _light[li];
                byte kind = _rowKind[li];
                if (light <= 0.02f || kind == 0) continue;
                byte* p = dst + x * 4;
                int r = p[2], g = p[1], b = p[0];
                if ((r | g | b) == 0) continue;
                float lum = (r + g + b) / 765f;
                float boost = 1f + light * boostGain * (1.35f - 0.55f * lum);
                float whiten = light * whiteGain;
                if (kind == 2)
                {
                    boost *= 0.90f;
                    whiten *= 0.70f;
                }
                float nr = r * boost, ng = g * boost, nb = b * boost;
                nr += (255f - nr) * whiten;
                ng += (255f - ng) * whiten;
                nb += (255f - nb) * whiten;
                p[2] = (byte)Math.Min(255, nr);
                p[1] = (byte)Math.Min(255, ng);
                p[0] = (byte)Math.Min(255, nb);
            }
        }
    }

    public (float Light, byte Kind) Sample(int x, int y, int cell)
    {
        if (!_enabled || _bw <= 0 || _bh <= 0 || cell <= 0) return (0, 0);
        // 格内 3×3 采样取最强笔画重叠，避免细笔画被字符格中心漏掉。
        float best = 0;
        byte kind = 0;
        for (int j = 1; j <= 3; j++)
        {
            int ly = y + (j * cell) / 4 - _oy;
            if ((uint)ly >= (uint)_bh) continue;
            for (int i = 1; i <= 3; i++)
            {
                int lx = x + (i * cell) / 4 - _ox;
                if ((uint)lx >= (uint)_bw) continue;
                int idx = ly * _bw + lx;
                if (_light[idx] > best)
                {
                    best = _light[idx];
                    kind = _rowKind[idx];
                }
            }
        }
        return (best, kind);
    }

    private void Build(string timeText, string dateText, string font, double pxSize,
        int w, int h, double scaleX, double scaleY)
    {
        FormattedText Shape(string text, double em) => new(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(font), Math.Max(1, em), Brushes.White, 1.0);

        var time = timeText.Length > 0 ? Shape(timeText, pxSize) : null;
        var date = dateText.Length > 0 ? Shape(dateText, pxSize * 0.38) : null;
        double gap = time != null && date != null ? pxSize * 0.055 : 0;
        double totalH = (time?.Height ?? 0) + gap + (date?.Height ?? 0);
        double totalW = Math.Max(time?.Width ?? 0, date?.Width ?? 0);
        // 1.6：模糊半径与柔化权重均比 1.5 提高约 30%，边缘更柔和。
        int blur = (int)Math.Clamp(Math.Round(pxSize * 0.0182), 2d, 4d);
        double pad = 4 + blur * 2;
        double scale = Math.Max(0.01, Math.Min(1, Math.Min(
            (h * 0.80 - 2 * pad) / Math.Max(1, totalH),
            (w * 0.94 - 2 * pad) / Math.Max(1, totalW))));
        double yTimeTop = -totalH / 2;
        double yDateTop = yTimeTop + (time?.Height ?? 0) + gap;
        double yDateBottom = yDateTop + (date?.Height ?? 0);

        int bw = (int)Math.Clamp(Math.Ceiling(totalW * scale + 2 * pad), 1, Math.Max(1, w));
        int bh = (int)Math.Clamp(Math.Ceiling(totalH * scale + 2 * pad), 1, Math.Max(1, h));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(bw / 2d, bh / 2d));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (time != null) dc.DrawText(time, new Point(-time.Width / 2, yTimeTop));
            if (date != null) dc.DrawText(date, new Point(-date.Width / 2, yDateTop));
            dc.Pop();
            dc.Pop();
        }
        var raster = new RenderTargetBitmap(bw, bh, 96, 96, PixelFormats.Pbgra32);
        raster.Render(visual);
        var mask = new byte[bw * bh * 4];
        raster.CopyPixels(mask, bw * 4, 0);
        _bw = bw;
        _bh = bh;

        int timeTop = (int)Math.Floor(bh / 2d + yTimeTop * scale);
        int timeBottom = (int)Math.Ceiling(bh / 2d + (yTimeTop + (time?.Height ?? 0)) * scale);
        int dateTop = (int)Math.Floor(bh / 2d + yDateTop * scale);
        int dateBottom = (int)Math.Ceiling(bh / 2d + yDateBottom * scale);
        _rowKind = new byte[bw * bh];
        for (int y = 0; y < bh; y++)
        {
            byte kind = time != null && y >= timeTop && y <= timeBottom ? (byte)1
                : date != null && y >= dateTop && y <= dateBottom ? (byte)2 : (byte)0;
            for (int x = 0; x < bw; x++) _rowKind[y * bw + x] = kind;
        }

        var hard = new float[bw * bh];
        var temp = new float[bw * bh];
        for (int i = 0; i < hard.Length; i++) hard[i] = mask[i * 4 + 3] / 255f;
        Blur(hard, temp, bw, bh, blur, horizontal: true);
        Blur(temp, hard, bw, bh, blur, horizontal: false);
        _light = new float[bw * bh];
        for (int i = 0; i < hard.Length; i++)
            _light[i] = Math.Clamp(0.70f * hard[i] + 0.30f * mask[i * 4 + 3] / 255f, 0f, 1f);

        double viewW = w / scaleX, viewH = h / scaleY;
        var center = RainCanvas.ClockCenter(viewW, viewH, 0);
        double naturalY = center.Y * scaleY;
        _bx = (int)Math.Round(center.X * scaleX - bw / 2d);
        _by = (int)Math.Clamp(Math.Max(bh / 2d + 6, naturalY) - bh / 2d, 0, Math.Max(0, h - bh));
    }

    private static void Blur(float[] src, float[] dst, int w, int h, int radius, bool horizontal)
    {
        int span = horizontal ? w : h;
        int other = horizontal ? h : w;
        for (int j = 0; j < other; j++)
        {
            int row = horizontal ? j * w : j;
            int step = horizontal ? 1 : w;
            float sum = 0;
            for (int k = -radius; k <= radius; k++)
                sum += src[row + Math.Clamp(k, 0, span - 1) * step];
            float inv = 1f / (2 * radius + 1);
            for (int i = 0; i < span; i++)
            {
                dst[row + i * step] = sum * inv;
                int remove = Math.Clamp(i - radius - 1, 0, span - 1);
                int add = Math.Clamp(i + radius, 0, span - 1);
                sum += src[row + add * step] - src[row + remove * step];
            }
        }
    }
}
