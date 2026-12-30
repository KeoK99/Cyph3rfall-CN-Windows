using System.Globalization;

namespace Cyph3rfall.Rendering;

internal sealed class RainMessage
{
    public const int Limit = 30;
    public static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        string text = value.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').ToUpperInvariant();
        if (text.Length <= Limit) return text;
        int[] offsets = StringInfo.ParseCombiningCharacters(text);
        return offsets.Length <= Limit ? text : text[..offsets[Limit]];
    }

    public string[] Letters { get; }
    public int First { get; }
    /// <summary>雨滴列数/消息字：按字宽与半倍字距连续排布，避免大字号重叠。</summary>
    public double Stride { get; }
    private int Span => (int)Math.Ceiling((Letters.Length - 1) * Stride + 1);
    public double Y { get; }
    /// <summary>消息完整显示后的停留秒数，可实时调整。</summary>
    public double HoldSeconds { get; set; } = 5;
    private double FadeRate => 1 / Math.Max(0.5, HoldSeconds);
    public uint Lit { get; private set; }
    public double Alpha { get; private set; } = 1;
    private readonly double _radius;
    private readonly uint _full;
    private double _cooldown;

    public RainMessage(string text, int columns, double height, double cell,
        double stride = 1, double holdSeconds = 5)
    {
        string phrase = Normalize(text).Trim();
        int[] offsets = StringInfo.ParseCombiningCharacters(phrase);
        Letters = new string[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
            Letters[i] = StringInfo.GetNextTextElement(phrase, offsets[i]);
        Stride = Math.Max(1, stride);
        HoldSeconds = Math.Clamp(holdSeconds, 0.5, 60);
        First = (columns - Span + 1) / 2;
        Y = height * 2 / 3;
        _radius = cell * 1.2;
        _full = (1u << Letters.Length) - 1;
    }

    public bool Contains(int column) =>
        (uint)(column - First) < (uint)(int)Math.Ceiling(Letters.Length * Stride);

    public void Cross(int column, double before, double after)
    {
        // Test the whole downward step before a stream wraps off screen.
        int index = (int)Math.Floor((column - First) / Stride);
        if (_cooldown == 0 && index >= 0 && index < Letters.Length &&
            before < Y + _radius && after > Y - _radius)
            Lit |= 1u << index;
    }

    public void Advance(double seconds)
    {
        if (_cooldown > 0)
        {
            _cooldown = Math.Max(0, _cooldown - seconds);
            if (_cooldown == 0) Alpha = 1;
        }
        else if (Lit != 0 && Lit == _full)
        {
            // 按用户设置的停留秒数线性淡出（默认 5 秒）。
            Alpha = Math.Max(0, Alpha - seconds * FadeRate);
            if (Alpha == 0)
            {
                Lit = 0;
                _cooldown = 8;
            }
        }
    }
}
