namespace FactoryMind.UI;

/// <summary>
/// ScottPlot 5의 SkiaSharp 렌더러는 시스템 폰트를 이름으로 찾지 못함.
/// Windows Fonts 폴더의 TTF를 직접 Fonts.AddFontFile()로 등록해야 한글이 정상 렌더링됨.
/// Program 시작 시 또는 FormsPlot 생성 전 한 번만 호출하면 됨 (중복 등록 무시).
/// </summary>
internal static class ScottPlotFontHelper
{
    private static bool _registered = false;
    private static readonly object _lock = new();

    // ScottPlot에서 사용할 폰트 이름 (FontName 지정 시 이 이름 사용)
    public const string KoreanFont = "Malgun Gothic";

    public static void Register()
    {
        lock (_lock)
        {
            if (_registered) return;

            // Windows Fonts 폴더 경로
            string winFonts = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts));

            // Malgun Gothic (맑은 고딕) — Windows Vista 이상 기본 포함
            TryAdd(KoreanFont, Path.Combine(winFonts, "malgun.ttf"),   bold: false, italic: false);
            TryAdd(KoreanFont, Path.Combine(winFonts, "malgunbd.ttf"), bold: true,  italic: false);

            // 없을 경우 fallback: Gulim (굴림) — Windows XP 이상 기본 포함
            TryAdd("Gulim",   Path.Combine(winFonts, "gulim.ttc"),   bold: false, italic: false);
            TryAdd("Batang",  Path.Combine(winFonts, "batang.ttc"),  bold: false, italic: false);

            _registered = true;
        }
    }

    private static void TryAdd(string name, string path, bool bold, bool italic)
    {
        if (!File.Exists(path)) return;
        try
        {
            ScottPlot.Fonts.AddFontFile(name, path, bold, italic);
        }
        catch
        {
            // 등록 실패 시 무시 (다른 폰트 fallback 사용)
        }
    }
}
