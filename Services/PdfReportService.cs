using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using FactoryMind.Models;
using FactoryMind.UI;  // ★ FIX: ScottPlotFontHelper 참조
using Microsoft.Extensions.Logging;
using ScottPlot;
// ★ QuestPDF.Helpers.Colors 와 ScottPlot.Colors 충돌 → 명시적 별칭으로 해소
using Colors = QuestPDF.Helpers.Colors;

namespace FactoryMind.Services;

public sealed class PdfReportService
{
    private readonly IDataLogRepository _repo;
    private readonly ILogger<PdfReportService> _logger;

    public PdfReportService(IDataLogRepository repo, ILogger<PdfReportService> logger)
    {
        _repo = repo;
        _logger = logger;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>오늘 날짜 기준 일일 보고서를 PDF로 생성합니다.</summary>
    public async Task<string> GenerateDailyReportAsync()
    {
        var filter = new LogQueryFilter
        {
            From      = DateTime.Today,
            To        = DateTime.Today.AddDays(1).AddSeconds(-1),
            PageSize  = 2000,
            OrderBy   = "Timestamp ASC",
        };
        var (rows, _) = await _repo.QueryAsync(filter);
        if (rows.Count == 0)
            throw new InvalidOperationException("오늘 데이터가 없습니다. DB에 데이터가 쌓일 때까지 기다려 주세요.");

        string filePath = Path.Combine(AppContext.BaseDirectory,
            $"FactoryMind_일일보고서_{DateTime.Now:yyyyMMdd_HHmm}.pdf");

        // 장비별 온도 추이 차트 이미지 (전 장비)
        byte[] chartBytes = GenerateAllMachinesChartImage(rows);

        // 장비별 요약 통계
        var summary = BuildSummary(rows);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Malgun Gothic"));

                page.Header().Element(c => ComposeHeader(c));
                page.Content().Element(c => ComposeContent(c, rows, chartBytes, summary));
                page.Footer().Element(ComposeFooter);
            });
        })
        .GeneratePdf(filePath);

        _logger.LogInformation("PDF 보고서 생성 완료: {Path}", filePath);
        return filePath;
    }

    // ─── 전 장비 온도 추이 차트 ───────────────────────────────
    private static byte[] GenerateAllMachinesChartImage(IReadOnlyList<MachineLogEntry> logs)
    {
        // ★ FIX: PDF 생성 시에도 한글 폰트 등록 보장 (FormMain 없이 호출될 수 있음)
        ScottPlotFontHelper.Register();

        var plot = new Plot();
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#FFFFFF");
        plot.DataBackground.Color   = ScottPlot.Color.FromHex("#F8F8F8");

        string[] machineIds = ["M-001", "M-002", "M-003", "M-004", "M-005"];
        string[] colors     = ["#00C896", "#FF3B5A", "#64B5F6", "#FFC107", "#CE93D8"];

        foreach (var (id, hex) in machineIds.Zip(colors))
        {
            var group = logs.Where(x => x.MachineId == id)
                            .OrderBy(x => x.Timestamp)
                            .ToList();
            if (group.Count < 2) continue;

            double[] xs = group.Select(x => x.Timestamp.ToOADate()).ToArray();
            double[] ys = group.Select(x => x.Temperature).ToArray();
            var line = plot.Add.ScatterLine(xs, ys);
            line.Color = ScottPlot.Color.FromHex(hex);
            line.LineWidth = 1.5f;
            line.LegendText = id;
        }

        plot.Axes.DateTimeTicksBottom();
        plot.ShowLegend();

        // ★ FIX: ScottPlot은 기본 폰트가 영문 전용이라 한글이 □□□로 깨짐.
        //        등록된 한글 폰트(Malgun Gothic)를 모든 텍스트 요소에 명시적으로 지정.
        string korFont = ScottPlotFontHelper.KoreanFont;
        plot.Title("전체 장비 온도 추이");
        plot.XLabel("시각");
        plot.YLabel("온도 (°C)");
        plot.Axes.Title.Label.FontName           = korFont;
        plot.Axes.Bottom.Label.FontName          = korFont;
        plot.Axes.Bottom.TickLabelStyle.FontName = korFont;
        plot.Axes.Left.Label.FontName            = korFont;
        plot.Axes.Left.TickLabelStyle.FontName   = korFont;

        string tempPath = Path.Combine(Path.GetTempPath(), $"chart_{Guid.NewGuid()}.png");
        plot.SavePng(tempPath, 700, 320);
        var bytes = File.ReadAllBytes(tempPath);
        File.Delete(tempPath);
        return bytes;
    }

    // ─── 장비별 요약 통계 ────────────────────────────────────
    private static List<MachineStatRow> BuildSummary(IReadOnlyList<MachineLogEntry> logs)
    {
        return logs
            .GroupBy(r => r.MachineId)
            .Select(g =>
            {
                var temps  = g.Select(r => r.Temperature).ToList();
                int alerts = g.Count(r => r.IsAlert);
                return new MachineStatRow
                {
                    MachineId   = g.Key,
                    MachineName = g.First().MachineName,
                    Count       = g.Count(),
                    AvgTemp     = temps.Average(),
                    MaxTemp     = temps.Max(),
                    MinTemp     = temps.Min(),
                    AlertCount  = alerts,
                    AlertPct    = g.Count() > 0 ? alerts * 100.0 / g.Count() : 0,
                };
            })
            .OrderBy(r => r.MachineId)
            .ToList();
    }

    // ─── PDF 구성 ─────────────────────────────────────────────
    private static void ComposeHeader(IContainer container)
    {
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingBottom(8).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("FactoryMind 일일 운영 보고서")
                    .FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                col.Item().Text($"보고서 생성일시: {DateTime.Now:yyyy년 MM월 dd일 HH:mm}")
                    .FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        });
    }

    private static void ComposeContent(IContainer container,
        IReadOnlyList<MachineLogEntry> logs, byte[] chartBytes,
        List<MachineStatRow> summary)
    {
        container.PaddingVertical(10).Column(col =>
        {
            col.Spacing(16);

            // 1. 요약 통계 카드 행
            col.Item().Text("1. 오늘의 운영 요약").FontSize(14).Bold();
            col.Item().Row(row =>
            {
                row.Spacing(8);
                StatCard(row.RelativeItem(), "총 데이터 수",  $"{logs.Count:N0}건",    Colors.Blue.Lighten4);
                StatCard(row.RelativeItem(), "위험 발생",
                    $"{logs.Count(r => r.IsAlert):N0}건",    Colors.Red.Lighten4);
                StatCard(row.RelativeItem(), "전체 평균 온도",
                    $"{logs.Average(r => r.Temperature):F1} °C", Colors.Green.Lighten4);
                StatCard(row.RelativeItem(), "최고 온도",
                    $"{logs.Max(r => r.Temperature):F1} °C",  Colors.Orange.Lighten4);
            });

            // 2. 온도 추이 차트
            col.Item().Text("2. 전체 장비 온도 추이").FontSize(14).Bold();
            col.Item().Image(chartBytes).FitWidth();

            // 3. 장비별 통계표
            col.Item().Text("3. 장비별 상세 통계").FontSize(14).Bold();
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(60);  // 장비 ID
                    c.RelativeColumn(2);   // 장비명
                    c.RelativeColumn();    // 데이터 수
                    c.RelativeColumn();    // 평균 온도
                    c.RelativeColumn();    // 최대 온도
                    c.RelativeColumn();    // 위험 횟수
                    c.RelativeColumn();    // 위험 비율
                });

                // 헤더
                TableHeader(table, ["장비 ID","장비명","데이터 수","평균 온도","최대 온도","위험 횟수","위험 비율"]);

                // 데이터 행
                bool alt = false;
                foreach (var r in summary)
                {
                    var bg = alt ? Colors.Grey.Lighten4 : Colors.White;
                    alt = !alt;
                    bool danger = r.AlertPct >= 10;
                    var fg = danger ? Colors.Red.Darken2 : Colors.Black;

                    TableCell(table, r.MachineId,                    bg, fg, bold: danger);
                    TableCell(table, r.MachineName,                  bg, fg);
                    TableCell(table, $"{r.Count:N0}",                bg, fg);
                    TableCell(table, $"{r.AvgTemp:F1} °C",           bg, fg);
                    TableCell(table, $"{r.MaxTemp:F1} °C",           bg, fg, bold: r.MaxTemp >= SettingsManager.Current.AlertTemperature);
                    TableCell(table, $"{r.AlertCount:N0}",           bg, danger ? Colors.Red.Darken2 : fg, bold: danger);
                    TableCell(table, $"{r.AlertPct:F1}%",            bg, danger ? Colors.Red.Darken2 : fg, bold: danger);
                }
            });

            // 4. 최근 로그 20건
            col.Item().Text("4. 최근 로그 20건").FontSize(14).Bold();
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(2); // 시각
                    c.ConstantColumn(55); // 장비 ID
                    c.RelativeColumn(2); // 장비명
                    c.RelativeColumn();  // 온도
                    c.RelativeColumn();  // 습도
                    c.RelativeColumn();  // 진동
                    c.ConstantColumn(42);// 상태
                });

                TableHeader(table, ["기록 시각","장비 ID","장비명","온도 (°C)","습도 (%)","진동 (G)","상태"]);

                bool alt2 = false;
                foreach (var log in logs.OrderByDescending(r => r.Timestamp).Take(20))
                {
                    var bg = alt2 ? Colors.Grey.Lighten4 : Colors.White;
                    alt2 = !alt2;
                    bool isAlert = log.IsAlert;
                    var fg = isAlert ? Colors.Red.Darken2 : Colors.Black;

                    TableCell(table, log.Timestamp.ToString("MM-dd HH:mm:ss"), bg, fg);
                    TableCell(table, log.MachineId,                           bg, fg);
                    TableCell(table, log.MachineName,                         bg, fg);
                    TableCell(table, log.Temperature.ToString("F1"),           bg, fg, bold: isAlert);
                    TableCell(table, log.Humidity.ToString("F1"),              bg, fg);
                    TableCell(table, log.Vibration.ToString("F2"),             bg, fg);
                    TableCell(table, log.Status,                              bg, isAlert ? Colors.Red.Darken2 : Colors.Green.Darken2, bold: isAlert);
                }
            });
        });
    }

    private static void StatCard(IContainer container, string title, string value, string bgColor)
    {
        container.Background(bgColor).Padding(10).Column(col =>
        {
            col.Item().Text(title).FontSize(8).FontColor(Colors.Grey.Darken2);
            col.Item().Text(value).FontSize(16).Bold().FontColor(Colors.Black);
        });
    }

    private static void TableHeader(TableDescriptor table, string[] headers)
    {
        table.Header(h =>
        {
            foreach (var hdr in headers)
                h.Cell().Background(Colors.Blue.Darken2).Padding(5)
                         .Text(hdr).FontSize(9).Bold().FontColor(Colors.White).AlignCenter();
        });
    }

    private static void TableCell(TableDescriptor table, string text,
        string bg, string fg, bool bold = false)
    {
        var cell = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
                               .Padding(4).AlignCenter();
        var t = cell.Text(text).FontSize(9).FontColor(fg);
        if (bold) t.Bold();
    }

    private static void ComposeFooter(IContainer container)
    {
        container.AlignCenter().Text(x =>
        {
            x.Span("- ").FontColor(Colors.Grey.Medium);
            x.CurrentPageNumber();
            x.Span(" / ").FontColor(Colors.Grey.Medium);
            x.TotalPages();
            x.Span(" -").FontColor(Colors.Grey.Medium);
        });
    }

    private sealed class MachineStatRow
    {
        public string MachineId   { get; init; } = "";
        public string MachineName { get; init; } = "";
        public int    Count       { get; init; }
        public double AvgTemp     { get; init; }
        public double MaxTemp     { get; init; }
        public double MinTemp     { get; init; }
        public int    AlertCount  { get; init; }
        public double AlertPct    { get; init; }
    }
}
