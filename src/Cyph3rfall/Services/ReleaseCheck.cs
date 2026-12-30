using System.Net.Http;
using System.Text.Json;

namespace Cyph3rfall.Services;

internal static class ReleaseCheck
{
    private static readonly Version AssemblyVersion = typeof(ReleaseCheck).Assembly.GetName().Version!;
    internal static readonly Version Current = new(AssemblyVersion.ToString(AssemblyVersion.Build == 0 ? 2 : 3));
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };

    internal static async Task<string> CheckAsync(Localization.UiStrings? strings = null)
    {
        var s = strings ?? Localization.UiStrings.SimplifiedChinese;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                "https://api.github.com/repos/ikaazu/Cyph3rfall-Windows/releases/latest");
            request.Headers.UserAgent.ParseAdd($"Cyph3rfall-Windows/{Current}");
            using var response = await Client.SendAsync(request);
            if (!response.IsSuccessStatusCode) return s.UpdateUnavailable;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("tag_name", out var tag) && tag.ValueKind == JsonValueKind.String
                ? Describe(tag.GetString(), s) : s.UpdateUnavailable;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return s.UpdateUnavailable;
        }
    }

    internal static string Describe(string? tag, Localization.UiStrings? strings = null)
    {
        var s = strings ?? Localization.UiStrings.SimplifiedChinese;
        if (!Version.TryParse(tag?.TrimStart('v','V'), out var latest)) return s.UpdateUnavailable;
        var comparable = new Version(latest.Major, latest.Minor, Math.Max(0, latest.Build), Math.Max(0, latest.Revision));
        return comparable > AssemblyVersion ? string.Format(s.UpdateAvailableFormat, latest) : s.UpdateLatest;
    }
}
