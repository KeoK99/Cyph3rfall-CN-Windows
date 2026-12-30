using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cyph3rfall.Localization;
using Cyph3rfall.Models;
using Cyph3rfall.Rendering;
using Cyph3rfall.Services;
using Cyph3rfall.Windows;
using Xunit;

namespace Cyph3rfall.Tests;

public class LocalizationTests
{
    [Fact]
    public void AllLanguagesHaveCompleteStrings()
    {
        var stringProps = typeof(UiStrings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string)).ToArray();
        Assert.True(stringProps.Length > 60);

        var names = new HashSet<string>();
        foreach (var language in UiStrings.AvailableLanguages)
        {
            var s = UiStrings.For(language);
            Assert.Equal(language, s.Language);
            Assert.True(names.Add(s.DisplayName), $"Duplicate language name: {s.DisplayName}");
            foreach (var prop in stringProps)
                Assert.False(string.IsNullOrWhiteSpace(prop.GetValue(s) as string),
                    $"{language}.{prop.Name} is empty");
            Assert.Equal(7, s.MessagePresets.Length);
            Assert.All(s.MessagePresets, p => Assert.False(string.IsNullOrWhiteSpace(p)));
            var colors = Enum.GetValues<ColorPreset>().Select(c => ColorPresetPalette.DisplayName(c, s)).ToArray();
            Assert.Equal(colors.Length, colors.Distinct().Count());
            Assert.Contains("Cyph3rfall", s.WindowTitle);
        }
    }

    [Fact]
    public void LanguagePersistsAndNormalizes()
    {
        string file = Path.Combine(Path.GetTempPath(), "Cyph3rfall.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(file);
        try
        {
            service.Save(new Cyph3rfallSettings { Language = UiLanguage.Russian });
            Assert.Equal(UiLanguage.Russian, service.Load().Language);
            Assert.Equal(UiLanguage.SimplifiedChinese,
                (new Cyph3rfallSettings { Language = (UiLanguage)99 }).Normalize().Language);
        }
        finally
        {
            var dir = Path.GetDirectoryName(file);
            if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SettingsWindowSwitchesLanguageLive()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            try
            {
#pragma warning disable WPF0001
                var dialog = new SettingsWindow(new() { Language = UiLanguage.SimplifiedChinese },
                    new SettingsPlacement(file))
                { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                dialog.Show();
                dialog.UpdateLayout();

                var picker = (ComboBox)dialog.FindName("UiLang");
                var tabs = (TabControl)dialog.FindName("Tabs");
                Assert.Equal(UiLanguage.SimplifiedChinese, picker.SelectedValue);
                Assert.Equal(UiStrings.SimplifiedChinese.TabRain, ((TabItem)tabs.Items[0]).Header);
                Assert.Equal(UiStrings.SimplifiedChinese.TabClock, ((TabItem)tabs.Items[2]).Header);
                Assert.Equal(UiStrings.SimplifiedChinese.ResetVisuals,
                    ((Button)dialog.FindName("ResetButton")).Content);
                Assert.Equal(string.Format(UiStrings.SimplifiedChinese.SidebarVersionFormat, ReleaseCheck.Current),
                    ((TextBlock)dialog.FindName("SidebarVersion")).Text);

                if (Environment.GetEnvironmentVariable("CYPH_PREVIEW") is string folder)
                {
                    Directory.CreateDirectory(folder);
                    SaveWindow(dialog, Path.Combine(folder, "settings-zh-CN.png"));
                }

                foreach (var language in new[] { UiLanguage.TraditionalChinese, UiLanguage.English,
                             UiLanguage.Spanish, UiLanguage.French, UiLanguage.Russian })
                {
                    picker.SelectedValue = language;
                    dialog.UpdateLayout();
                    var s = UiStrings.For(language);
                    Assert.Equal(s.TabRain, ((TabItem)tabs.Items[0]).Header);
                    Assert.Equal(s.TabClock, ((TabItem)tabs.Items[2]).Header);
                    Assert.Equal(string.Format(s.SidebarVersionFormat, ReleaseCheck.Current),
                        ((TextBlock)dialog.FindName("SidebarVersion")).Text);
                    var phrase = (ComboBox)dialog.FindName("Phrase");
                    Assert.Equal(s.MessagePresets, phrase.Items.Cast<string>().ToArray());
                    if (language == UiLanguage.English &&
                        Environment.GetEnvironmentVariable("CYPH_PREVIEW") is string folder2)
                        SaveWindow(dialog, Path.Combine(folder2, "settings-en.png"));
                }

                picker.SelectedValue = UiLanguage.SimplifiedChinese;
                dialog.UpdateLayout();
                dialog.Close();
#pragma warning restore WPF0001
            }
            catch (Exception ex) { error = ex; }
            finally { File.Delete(file); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }

    [Fact]
    public void SettingsWindowAppliesAndReadsMessageHoldSeconds()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            try
            {
#pragma warning disable WPF0001
                var dialog = new SettingsWindow(new() { MessageHoldSeconds = 12 },
                    new SettingsPlacement(file))
                { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                dialog.Show();
                dialog.UpdateLayout();
                var slider = (Slider)dialog.FindName("MessageHoldSeconds");
                Assert.Equal(12, slider.Value);
                slider.Value = 8;
                var read = typeof(SettingsWindow).GetMethod("Read", BindingFlags.NonPublic | BindingFlags.Instance)!;
                var settings = (Cyph3rfallSettings)read.Invoke(dialog, null)!;
                Assert.Equal(8, settings.MessageHoldSeconds);
                Assert.Equal(UiStrings.SimplifiedChinese.MessageHold,
                    ((TextBlock)((DockPanel)slider.Parent).Children[0]).Text);
                dialog.Close();
#pragma warning restore WPF0001
            }
            catch (Exception ex) { error = ex; }
            finally { File.Delete(file); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }

    private static void SaveWindow(Window window, string path)
    {
        var view = (FrameworkElement)window.Content;
        var image = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(path);
        encoder.Save(output);
    }

}
