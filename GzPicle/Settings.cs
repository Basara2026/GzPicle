using System.Text.Json;

namespace GzPicle;

/// <summary>設定。実行ファイルと同じフォルダの GzPicle.settings.json に保存する。</summary>
public class Settings
{
    public Dictionary<string, WindowPlacement.Saved> Windows { get; set; } = [];
    public string LastFolder { get; set; } = "";
    public double SlideSeconds { get; set; } = 5;
    public bool SlideKenBurns { get; set; }
    public int GridDivision { get; set; } = 4;
    public bool Snap { get; set; } = true;
    public int BackgroundIndex { get; set; }
    public bool ShowColorPanel { get; set; }

    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "GzPicle.settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
