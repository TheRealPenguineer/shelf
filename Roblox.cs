using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace Shelf;

public class Game
{
    public long UniverseId { get; set; }
    public long PlaceId { get; set; }
    public string Name { get; set; }
    public string Creator { get; set; }
    public string Genre { get; set; }
    public string Icon { get; set; }
    public long Playing { get; set; }
    public bool Favorite { get; set; }
    public double Minutes { get; set; }
    public DateTime? LastPlayed { get; set; }
    public string Star => Favorite ? "★" : "☆";
    public string Info => Minutes >= 60 ? $"{Minutes / 60:0.#} h played"
        : Minutes >= 1 ? $"{Minutes:0} min played" : $"{Playing:N0} playing";
}

public class Settings
{
    public bool Music { get; set; } = true;
    public bool Clicks { get; set; } = true;
}

public static class Store
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shelf");
    static readonly string FilePath = Path.Combine(Dir, "library.json");

    public static List<Game> Load()
    {
        if (!File.Exists(FilePath)) return new();
        try { return JsonSerializer.Deserialize<List<Game>>(File.ReadAllText(FilePath)) ?? new(); }
        catch (JsonException) { File.Copy(FilePath, FilePath + ".bad", true); return new(); }
    }

    static readonly string SettingsPath = Path.Combine(Dir, "settings.json");

    public static Settings LoadSettings()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException) { return new(); }
    }

    public static void SaveSettings(Settings settings)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
    }

    public static void Save(List<Game> games)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(games));
        File.Move(FilePath + ".tmp", FilePath, true);
    }
}

public static class Roblox
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    static async Task<JsonElement> Get(string url)
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        return doc.RootElement.Clone();
    }

    static string Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static async Task<long> UniverseOf(long placeId) =>
        (await Get($"https://apis.roblox.com/universes/v1/places/{placeId}/universe")).GetProperty("universeId").GetInt64();

    public static async Task<List<Game>> Details(IEnumerable<long> universeIds)
    {
        var result = new List<Game>();
        foreach (var chunk in universeIds.Distinct().Chunk(50))
        {
            var ids = string.Join(",", chunk);
            var games = (await Get($"https://games.roblox.com/v1/games?universeIds={ids}")).GetProperty("data");
            var icons = (await Get($"https://thumbnails.roblox.com/v1/games/icons?universeIds={ids}&size=256x256&format=Png"))
                .GetProperty("data").EnumerateArray()
                .ToDictionary(i => i.GetProperty("targetId").GetInt64(), i => Str(i, "imageUrl"));
            foreach (var g in games.EnumerateArray())
            {
                var id = g.GetProperty("id").GetInt64();
                result.Add(new Game
                {
                    UniverseId = id,
                    PlaceId = g.GetProperty("rootPlaceId").GetInt64(),
                    Name = Str(g, "name"),
                    Creator = Str(g.GetProperty("creator"), "name"),
                    Genre = Str(g, "genre_l1") is { Length: > 0 } l1 ? l1 : Str(g, "genre"),
                    Playing = g.GetProperty("playing").GetInt64(),
                    Icon = icons.GetValueOrDefault(id)
                });
            }
        }
        return result;
    }

    public static async Task<List<long>> Search(string query)
    {
        var root = await Get($"https://apis.roblox.com/search-api/omni-search?searchQuery={Uri.EscapeDataString(query)}&sessionId={Guid.NewGuid()}&pageType=all");
        return root.GetProperty("searchResults").EnumerateArray()
            .SelectMany(r => r.GetProperty("contents").EnumerateArray())
            .Where(c => c.TryGetProperty("universeId", out _))
            .Select(c => c.GetProperty("universeId").GetInt64())
            .Distinct().Take(30).ToList();
    }

    public static async Task<List<string>> Thumbnails(long universeId)
    {
        var root = await Get($"https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds={universeId}&countPerUniverse=10&defaults=true&size=768x432&format=Png");
        return root.GetProperty("data").EnumerateArray()
            .SelectMany(g => g.GetProperty("thumbnails").EnumerateArray())
            .Select(t => Str(t, "imageUrl")).Where(url => !string.IsNullOrEmpty(url)).ToList();
    }

    public static Task<byte[]> Download(string url) => Http.GetByteArrayAsync(url);

    // The Start menu shortcut survives Studio updates; the versions folders are the fallback.
    public static void OpenStudio()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Roblox", "Roblox Studio.lnk");
        if (!File.Exists(path))
            path = new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFilesX86 }
                .Select(f => new DirectoryInfo(Path.Combine(Environment.GetFolderPath(f), "Roblox", "Versions")))
                .Where(d => d.Exists)
                .SelectMany(d => d.GetFiles("RobloxStudioBeta.exe", SearchOption.AllDirectories))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName
                ?? throw new FileNotFoundException("Roblox Studio doesn't seem to be installed.");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    // Lower score wins. Ping is the server's average, not yours.
    public static async Task<string> BestServer(long placeId)
    {
        var root = await Get($"https://games.roblox.com/v1/games/{placeId}/servers/Public?sortOrder=Desc&excludeFullGames=true&limit=100");
        double Num(JsonElement e, string k, double fallback) =>
            e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
        return root.GetProperty("data").EnumerateArray()
            .Where(s => Num(s, "maxPlayers", 0) - Num(s, "playing", 0) >= 1)
            .OrderBy(s => Num(s, "ping", 300)
                + Math.Max(0, 58 - Num(s, "fps", 30)) * 5
                + (Num(s, "playing", 0) < Num(s, "maxPlayers", 1) * 0.3 ? 40 : 0))
            .Select(s => Str(s, "id")).FirstOrDefault();
    }

    public static void Launch(long placeId, string serverId)
    {
        var uri = $"roblox://experiences/start?placeId={placeId}";
        if (serverId != null) uri += $"&gameInstanceId={serverId}";
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    public static bool Running
    {
        get
        {
            var found = Process.GetProcessesByName("RobloxPlayerBeta");
            foreach (var p in found) p.Dispose();
            return found.Length > 0;
        }
    }
}
