using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Cyph3rfall.Localization;
using Cyph3rfall.Models;
using Cyph3rfall.Rendering;
using Cyph3rfall.Services;
using Microsoft.Win32;

namespace Cyph3rfall.Windows;

public partial class SettingsWindow : Window
{
    public Cyph3rfallSettings? Result { get; private set; }
    private int _hotkeyVirtualKey;
    private uint _hotkeyModifiers;
    private bool _isCapturingHotkey;
    private double _customDensity;
    private UiStrings _strings = UiStrings.SimplifiedChinese;
    private bool _localizationApplied;

    private sealed record RainSpeed(string Name, double Multiplier);
    private static RainSpeed[] Speeds(UiStrings s) =>
        [new(s.SpeedSlow, .5), new(s.SpeedNormal, 1), new(s.SpeedFast, 2)];

    // Round away slider noise so 1.5000000000000002 ties at 1.5 and selects Normal.
    internal static double NearestSpeed(double value)
    {
        double[] multipliers = [.5, 1, 2];
        return multipliers.MinBy(m => Math.Abs(m - Math.Round(value, 10)));
    }

    public SettingsWindow(Cyph3rfallSettings settings) : this(settings, new SettingsPlacement()) { }

    internal SettingsWindow(Cyph3rfallSettings settings, SettingsPlacement placement)
    {
        InitializeComponent();
        UiLang.ItemsSource = UiStrings.AvailableLanguages.Select(UiStrings.For).ToArray();
        UiLang.SelectionChanged += (_, _) =>
        {
            if (UiLang.SelectedValue is UiLanguage selected) ApplyLanguage(selected);
        };
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        Face.DisplayMemberPath = nameof(FontOption.Label);
        Face.SelectedValuePath = nameof(FontOption.Preference);
        Phrase.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new System.Windows.Controls.TextChangedEventHandler(PhraseChanged), true);
        Classic.Checked += (_, _) =>
        {
            _customDensity = Density.Value;
            Density.Value = 1;
        };
        Classic.Unchecked += (_, _) => Density.Value = _customDensity;
        Density.ValueChanged += (_, e) =>
        {
            if (Classic.IsChecked != true || e.NewValue == 1) return;
            _customDensity = e.NewValue;
            Classic.IsChecked = false;
        };
        Mode.SelectionChanged += (_, _) =>
            CycleRow.Visibility = Mode.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        Apply(settings);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        timer.Tick += (_, _) =>
        {
            var next = Read();
            if (Rain.Settings != next) Rain.Settings = next;
            Rain.Tick(1d/30);
            Rain.InvalidateVisual();
        };
        SourceInitialized += (_, _) => placement.Restore(this);
        Loaded += (_, _) =>
        {
            // The final size can change when moving to a screen with different DPI.
            placement.Restore(this);
            timer.Start();
        };
        Closing += (_, _) => placement.Remember(this);
        Closed += (_, _) => timer.Stop();
    }

    private void PhraseChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (e.OriginalSource is not System.Windows.Controls.TextBox box) return;
        string text = RainMessage.Normalize(box.Text);
        if (text != box.Text)
        {
            int caret = box.CaretIndex;
            box.Text = text;
            box.CaretIndex = Math.Min(caret, text.Length);
        }
        UpdateCount(text);
    }

    private void UpdateCount(string text) =>
        MessageCount.Text = $"{new System.Globalization.StringInfo(text).LengthInTextElements} / {RainMessage.Limit}";

    private sealed record FontOption(string Preference, string Label);

    private void ApplyLanguage(UiLanguage language)
    {
        if (_localizationApplied && _strings.Language == language) return;
        _localizationApplied = true;
        _strings = UiStrings.For(language);
        DataContext = _strings;

        int presetIndex = Preset.SelectedIndex;
        double? speed = Speed.SelectedValue is double sv ? sv : null;
        string phrase = Phrase.Text;

        SidebarVersion.Text = string.Format(_strings.SidebarVersionFormat, ReleaseCheck.Current);
        AboutVersion.Text = string.Format(_strings.AboutVersionFormat, ReleaseCheck.Current);
        Preset.ItemsSource = Enum.GetValues<ColorPreset>().Select(color => new
        {
            Name = ColorPresetPalette.DisplayName(color, _strings),
            Swatch = new SolidColorBrush(ColorPresetPalette.Foreground(color))
        }).ToArray();
        Preset.SelectedIndex = presetIndex;
        Speed.ItemsSource = Speeds(_strings);
        Speed.SelectedValue = speed ?? 1d;
        Phrase.ItemsSource = _strings.MessagePresets;
        Phrase.Text = phrase;
        SelectFont(Face, Face.SelectedValue as string ?? ClockFonts.Default);
        SelectFont(MessageFace, MessageFace.SelectedValue as string ?? "Consolas");
        if (UpdateStatus.Visibility == Visibility.Visible)
            UpdateStatus.Text = _strings.CheckingUpdates;
        UpdateHotkeyDisplay();
    }

    private void SelectClockFont(string preference) => SelectFont(Face, preference);

    private void SelectMessageFont(string preference) => SelectFont(MessageFace, preference);

    private void SelectFont(System.Windows.Controls.ComboBox box, string preference)
    {
        var fonts = ClockFonts.Installed;
        var options = fonts.Names.Select(name => new FontOption(name,name)).ToList();
        var installed = fonts.Find(preference);
        if (installed == null)
        {
            // Keep the original name across saves and exports. Selecting a
            // regular entry explicitly pins that font instead.
            string fallback = fonts.Resolve(preference);
            string label = preference == ClockFonts.Default
                ? string.Format(_strings.FontAutomaticFormat, fallback)
                : string.Format(_strings.FontUnavailableFormat, fallback, preference);
            options.Insert(0, new FontOption(preference,label));
        }
        box.ItemsSource = options;
        box.SelectedValue = installed ?? preference;
    }

    private void Apply(Cyph3rfallSettings s)
    {
        UiLang.SelectedValue = s.Language;
        ApplyLanguage(s.Language);
        Mode.SelectedIndex = s.Spectrafall ? 2 : s.Chromafall ? 1 : 0;
        Preset.SelectedIndex = (int)s.ColorPreset;
        Cycle.SelectedIndex = s.SpectrafallSpeed;
        Speed.SelectedValue = NearestSpeed(s.SpeedMultiplier);
        Classic.IsChecked = false;
        Density.Value = s.Density;
        Glyph.Value = s.GlyphSize;
        Trail.Value = s.TrailLength;
        Spacing.SelectedIndex = s.ColumnSpacingIndex;
        Glow.IsChecked = s.ShowGlow;
        Classic.IsChecked = s.ClassicDenseMode;
        MessageOn.IsChecked = s.MessageEnabled;
        Phrase.Text = RainMessage.Normalize(s.Message);
        UpdateCount(Phrase.Text);
        SelectMessageFont(s.MessageFont);
        MessageFontSize.Value = s.MessageSize;
        MessageHoldSeconds.Value = s.MessageHoldSeconds;
        MessageHaze.IsChecked = s.MessageHaze;
        Primary.IsChecked = s.PrimaryDisplayOnly;
        HazeMode.IsChecked = s.HazeMode;
        Clock.IsChecked = s.ShowClock;
        DateOn.IsChecked = s.ShowDate;
        Translucent.IsChecked = s.TranslucentClock;
        Tint.IsChecked = s.ClockColorTiedToPreset;
        SelectClockFont(s.ClockFont);
        ClockSize.Value = s.ClockSize;
        Idle.Value = s.IdleTimeoutSeconds / 60d;
        _hotkeyVirtualKey = s.HotkeyVirtualKey;
        _hotkeyModifiers = s.HotkeyModifiers;
        UpdateHotkeyDisplay();
        Rain.Settings = Read();
    }

    private Cyph3rfallSettings Read() => new Cyph3rfallSettings
    {
        Language = UiLang.SelectedValue is UiLanguage lang ? lang : UiLanguage.SimplifiedChinese,
        Spectrafall = Mode.SelectedIndex == 2, Chromafall = Mode.SelectedIndex == 1,
        ColorPreset = (ColorPreset)Preset.SelectedIndex, SpectrafallSpeed = Cycle.SelectedIndex,
        SpeedMultiplier = Speed.SelectedValue is double speed ? speed : 1,
        Density = Classic.IsChecked == true ? _customDensity : Density.Value, GlyphSize = Glyph.Value,
        TrailLength = (int)Trail.Value, ColumnSpacingIndex = Spacing.SelectedIndex,
        ShowGlow = Glow.IsChecked == true, ClassicDenseMode = Classic.IsChecked == true,
        MessageEnabled = MessageOn.IsChecked == true, Message = Phrase.Text,
        MessageFont = MessageFace.SelectedValue as string ?? "Consolas", MessageSize = MessageFontSize.Value,
        MessageHoldSeconds = MessageHoldSeconds.Value, MessageHaze = MessageHaze.IsChecked == true,
        PrimaryDisplayOnly = Primary.IsChecked == true, HazeMode = HazeMode.IsChecked == true,
        ShowClock = Clock.IsChecked == true,
        TranslucentClock = Translucent.IsChecked == true,
        ShowDate = DateOn.IsChecked == true, ClockColorTiedToPreset = Tint.IsChecked == true,
        ClockFont = Face.SelectedValue as string ?? ClockFonts.Default, ClockSize = ClockSize.Value,
        IdleTimeoutSeconds = (int)(Idle.Value*60), HotkeyVirtualKey = _hotkeyVirtualKey,
        HotkeyModifiers = _hotkeyModifiers
    }.Normalize();

    private void Reset(object sender, RoutedEventArgs e) =>
        Apply(VisualProfile.Import(VisualProfile.Export(new()),Read()));

    private void Attempt(Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Cyph3rfall",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }

    private void Save(object sender, RoutedEventArgs e) => Attempt(() =>
    {
        var settings = Read();
        new SettingsService().Save(settings);
        Result = settings;
        DialogResult = true;
    });

    private void Import(object sender, RoutedEventArgs e) => Attempt(() =>
    {
        var picker = new OpenFileDialog { Filter = _strings.ProfileFilter };
        if (picker.ShowDialog(this) != true) return;
        if (new FileInfo(picker.FileName).Length > 1048576) throw new InvalidDataException(_strings.ProfileTooLarge);
        Apply(VisualProfile.Import(File.ReadAllText(picker.FileName), Read(), _strings));
    });

    private void Export(object sender, RoutedEventArgs e) => Attempt(() =>
    {
        var picker = new SaveFileDialog { FileName = "Cyph3rfall.json", Filter = _strings.ProfileFilter };
        if (picker.ShowDialog(this) == true) File.WriteAllText(picker.FileName, VisualProfile.Export(Read()));
    });

    private void OpenLink(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        e.Handled = true;
        Attempt(() => System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }));
    }

    private async void CheckUpdates(object sender, RoutedEventArgs e)
    {
        CheckButton.IsEnabled = false;
        UpdateStatus.Visibility = Visibility.Visible;
        UpdateStatus.Text = _strings.CheckingUpdates;
        try { UpdateStatus.Text = await ReleaseCheck.CheckAsync(_strings); }
        finally { CheckButton.IsEnabled = true; }
    }

    private void RecordHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        _isCapturingHotkey = true;
        HotkeyDisplay.Text = _strings.HotkeyPress;
    }

    private void ClearHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        _hotkeyVirtualKey = -1;
        _hotkeyModifiers = 0;
        UpdateHotkeyDisplay();
    }

    private void SettingsWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isCapturingHotkey) return;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Modifier-only presses don't complete a capture — wait for a real key.
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                 or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        uint modifiers = 0;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) modifiers |= NativeMethods.MOD_ALT;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) modifiers |= NativeMethods.MOD_CONTROL;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) modifiers |= NativeMethods.MOD_SHIFT;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) modifiers |= NativeMethods.MOD_WIN;

        _hotkeyVirtualKey = KeyInterop.VirtualKeyFromKey(key);
        _hotkeyModifiers = modifiers;
        _isCapturingHotkey = false;
        UpdateHotkeyDisplay();

        e.Handled = true;
    }

    private void UpdateHotkeyDisplay()
    {
        if (_hotkeyVirtualKey < 0)
        {
            HotkeyDisplay.Text = _strings.HotkeyNotSet;
            return;
        }

        var parts = new List<string>();
        if ((_hotkeyModifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((_hotkeyModifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
        if ((_hotkeyModifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
        if ((_hotkeyModifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");

        var key = KeyInterop.KeyFromVirtualKey(_hotkeyVirtualKey);
        parts.Add(key.ToString());

        HotkeyDisplay.Text = string.Join("+", parts);
    }
}
