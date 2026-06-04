using FactoryMind.Services;
using FactoryMind.UI;
using ScottPlot.WinForms;

namespace FactoryMind;

/// <summary>
/// 통계 분석 폼.
/// - 장비별 / 기간별 온도·습도·진동 평균 / 최대 / 최소 / 표준편차 조회
/// - 막대 차트 (ScottPlot) 시각화
/// - 위험 발생 횟수 및 비율 통계
/// </summary>
public sealed partial class FormStatistics : Form
{
    // ─── 색상 팔레트 (ThemeColors 위임) ────────────────────────
    private static Color ClrBg       => ThemeColors.Bg;
    private static Color ClrPanel    => ThemeColors.Panel;
    private static Color ClrCard     => ThemeColors.Card;
    private static Color ClrAccent   => ThemeColors.Accent;
    private static Color ClrDanger   => ThemeColors.Danger;
    private static Color ClrWarning  => ThemeColors.Warning;
    private static Color ClrText     => ThemeColors.Text;
    private static Color ClrMuted    => ThemeColors.Muted;
    private static Color ClrGridHead => ThemeColors.GridHead;
    private static Color ClrGridRow  => ThemeColors.GridRow;
    private static Color ClrGridAlt  => ThemeColors.GridAlt;

    private static readonly string[] MachineIds   = AppConstants.FilterMachineIds;
    private static readonly string[] MachineNames = AppConstants.FilterMachineNames;

    private readonly IDataLogRepository _repo;

    // ─── 컨트롤 ─────────────────────────────────────────────────
    private ComboBox       _cboMachine  = null!;
    private ComboBox       _cboMetric   = null!;
    private DateTimePicker _dtpFrom     = null!;
    private DateTimePicker _dtpTo       = null!;
    private Button         _btnAnalyze  = null!;
    private DataGridView   _dgv         = null!;
    private FormsPlot      _chart       = null!;
    private Panel          _pnlSummary  = null!;
    private Label          _lblAvg      = null!;
    private Label          _lblMax      = null!;
    private Label          _lblMin      = null!;
    private Label          _lblStdDev   = null!;
    private Label          _lblAlertCnt = null!;
    private Label          _lblAlertPct = null!;

    public FormStatistics(IDataLogRepository repo)
    {
        _repo = repo;
        InitializeComponent();
        BuildUi();
        Load += async (_, _) => await AnalyzeAsync();
    }

    // ════════════════════════════════════════════════════════════
    //  UI 빌드
    // ════════════════════════════════════════════════════════════
    private void BuildUi()
    {
        Text          = "FactoryMind  –  통계 분석";
        Size          = new Size(1280, 820);
        MinimumSize   = new Size(1000, 640);
        BackColor     = ClrBg;
        ForeColor     = ClrText;
        Font          = new Font("Malgun Gothic", 9.5f);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        // ★ FIX: WinForms Dock 규칙 — Fill을 가장 먼저 추가해야 남은 공간을 올바르게 차지함
        //        Top들은 나중에 추가할수록 더 위에 배치됨 (역순)
        BuildContentArea();     // Fill — 먼저 추가 (남은 공간)
        BuildSummaryCards();    // Top (필터 바로 아래)
        BuildFilterPanel();     // Top (가장 위, 마지막 추가)
    }

    // ─── 필터 패널 ────────────────────────────────────────────
    private void BuildFilterPanel()
    {
        var pnl = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 130,
            BackColor = ClrPanel,
            Padding   = new Padding(14, 10, 14, 10),
        };

        // 상단 타이틀 행
        var pnlTitleRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = Color.Transparent,
        };

        var lblTitle = new Label
        {
            Text      = "📊  통계 분석",
            Font      = new Font("Malgun Gothic", 13f, FontStyle.Bold),
            ForeColor = ClrAccent,
            AutoSize  = true,
            Location = new Point(0, 4),
        };
        pnlTitleRow.Controls.Add(lblTitle);

        // 하단 필터 컨트롤 행
        var pnlFilterRow = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
        };

        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
        };

        var lblMachine = MakeLabel("장비", 8.5f, ClrMuted);
        lblMachine.AutoSize = true;

        _cboMachine = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard, ForeColor = ClrText, FlatStyle = FlatStyle.Flat,
            Width = 120, Height = 26,
        };
        for (int i = 0; i < MachineIds.Length; i++)
            _cboMachine.Items.Add(MachineNames[i]);
        _cboMachine.SelectedIndex = 0;

        var lblMetric = MakeLabel("지표", 8.5f, ClrMuted);
        lblMetric.AutoSize = true;

        _cboMetric = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard, ForeColor = ClrText, FlatStyle = FlatStyle.Flat,
            Width = 100, Height = 26,
        };
        _cboMetric.Items.AddRange(["온도 (℃)", "습도 (%)", "진동 (G)"]);
        _cboMetric.SelectedIndex = 0;

        var lblFrom = MakeLabel("시작일", 8.5f, ClrMuted);
        lblFrom.AutoSize = true;

        _dtpFrom = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Value  = DateTime.Today.AddDays(-7),
            Width  = 110, Height = 26,
            CalendarForeColor = ClrText, CalendarMonthBackground = ClrCard,
        };

        var lblTo = MakeLabel("종료일", 8.5f, ClrMuted);
        lblTo.AutoSize = true;

        _dtpTo = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Value  = DateTime.Today,
            Width  = 110, Height = 26,
        };

        _btnAnalyze = new Button
        {
            Text      = "분석 실행",
            Width     = 90, Height = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrAccent, ForeColor = Color.Black,
            Font      = new Font("Malgun Gothic", 9f, FontStyle.Bold),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        _btnAnalyze.FlatAppearance.BorderSize = 0;
        _btnAnalyze.Click += async (_, _) => await AnalyzeAsync();

        // ★ 날짜 변경 시 자동 갱신
        _dtpFrom.ValueChanged += async (_, _) => await AnalyzeAsync();
        _dtpTo.ValueChanged   += async (_, _) => await AnalyzeAsync();
        _cboMachine.SelectedIndexChanged += async (_, _) => await AnalyzeAsync();
        _cboMetric.SelectedIndexChanged  += async (_, _) => await AnalyzeAsync();

        flow.Controls.Add(lblMachine);
        flow.Controls.Add(_cboMachine);
        flow.Controls.Add(lblMetric);
        flow.Controls.Add(_cboMetric);
        flow.Controls.Add(lblFrom);
        flow.Controls.Add(_dtpFrom);
        flow.Controls.Add(lblTo);
        flow.Controls.Add(_dtpTo);
        flow.Controls.Add(_btnAnalyze);

        lblMachine.Margin = new Padding(0, 0, 4, 0);
        _cboMachine.Margin = new Padding(0, 0, 12, 0);
        lblMetric.Margin = new Padding(0, 0, 4, 0);
        _cboMetric.Margin = new Padding(0, 0, 12, 0);
        lblFrom.Margin = new Padding(0, 0, 4, 0);
        _dtpFrom.Margin = new Padding(0, 0, 8, 0);
        lblTo.Margin = new Padding(0, 0, 4, 0);
        _dtpTo.Margin = new Padding(0, 0, 12, 0);
        _btnAnalyze.Margin = new Padding(0, 0, 0, 0);

        pnlFilterRow.Controls.Add(flow);

        // DockStyle.Top 역순 추가
        pnl.Controls.Add(pnlFilterRow);
        pnl.Controls.Add(pnlTitleRow);
        Controls.Add(pnl);
    }

    // ─── 요약 카드 ────────────────────────────────────────────
    private void BuildSummaryCards()
    {
        _pnlSummary = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 90,
            BackColor = Color.Transparent,
            Padding   = new Padding(8, 4, 8, 4),
        };

        var flow = new FlowLayoutPanel
        {
            Dock          = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = false,
            BackColor     = Color.Transparent,
        };

        (_lblAvg,      var c1) = MakeStatCard("평균",       "–",  ClrAccent);
        (_lblMax,      var c2) = MakeStatCard("최대",       "–",  ClrDanger);
        (_lblMin,      var c3) = MakeStatCard("최소",       "–",  Color.FromArgb(0x64, 0xB5, 0xF6));
        (_lblStdDev,   var c4) = MakeStatCard("표준편차",   "–",  ClrWarning);
        (_lblAlertCnt, var c5) = MakeStatCard("위험 발생",  "0건", ClrDanger);
        (_lblAlertPct, var c6) = MakeStatCard("위험 비율",  "0%", ClrWarning);

        foreach (var c in new[] { c1, c2, c3, c4, c5, c6 })
        {
            c.Margin = new Padding(0, 0, 8, 0);
            flow.Controls.Add(c);
        }

        _pnlSummary.Controls.Add(flow);
        Controls.Add(_pnlSummary);
    }

    // ─── 콘텐츠 (차트 + 그리드) ──────────────────────────────
    private void BuildContentArea()
    {
        var table = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            BackColor   = ClrBg,
            RowCount    = 2,
            ColumnCount = 1,
        };
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // 차트 영역
        var pnlChart = new Panel { Dock = DockStyle.Fill, BackColor = ClrCard, Padding = new Padding(4) };
        var chartTitle = new Label
        {
            Text = "📈  장비별 지표 비교 차트",
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrAccent, Dock = DockStyle.Top, Height = 30,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
        };
        _chart = new FormsPlot { Dock = DockStyle.Fill, BackColor = ClrCard };
        _chart.Plot.FigureBackground.Color = ScottPlot.Color.FromHex("#2A2A30");
        _chart.Plot.DataBackground.Color   = ScottPlot.Color.FromHex("#2A2A30");
        _chart.Plot.Axes.Color(ScottPlot.Color.FromHex("#888898"));
        ApplyKoreanFont(_chart.Plot);
        pnlChart.Controls.Add(_chart);
        pnlChart.Controls.Add(chartTitle);
        table.Controls.Add(pnlChart, 0, 0);

        // 그리드 영역
        var pnlGrid = new Panel { Dock = DockStyle.Fill, BackColor = ClrBg };
        var gridTitle = new Label
        {
            Text = "📋  장비별 상세 통계",
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrAccent, Dock = DockStyle.Top, Height = 30,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
        };
        BuildGrid();
        pnlGrid.Controls.Add(_dgv);
        pnlGrid.Controls.Add(gridTitle);
        table.Controls.Add(pnlGrid, 0, 1);

        Controls.Add(table);
    }

    // ─── 통계 그리드 ──────────────────────────────────────────
    private void BuildGrid()
    {
        _dgv = new DataGridView
        {
            Dock                    = DockStyle.Fill,
            BackgroundColor         = ClrBg,
            BorderStyle             = BorderStyle.None,
            GridColor               = Color.FromArgb(40, 40, 48),
            RowHeadersVisible       = false,
            AllowUserToAddRows      = false,
            AllowUserToResizeRows   = false,
            ReadOnly                = true,
            SelectionMode           = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode     = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight     = 36,
            RowTemplate             = { Height = 32 },
            Font                    = new Font("Malgun Gothic", 9f),
            ForeColor               = ClrText,
            DefaultCellStyle        = new DataGridViewCellStyle
            {
                BackColor = ClrGridRow, ForeColor = ClrText,
                SelectionBackColor = Color.FromArgb(60, 0, 200, 120), SelectionForeColor = ClrText,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridAlt, ForeColor = ClrText,
                SelectionBackColor = Color.FromArgb(60, 0, 200, 120), SelectionForeColor = ClrText,
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridHead, ForeColor = ClrAccent,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleCenter,
            },
            EnableHeadersVisualStyles = false,
        };
        typeof(DataGridView)
            .GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(_dgv, true);

        var cols = new DataGridViewTextBoxColumn[]
        {
            new() { Name = "MachineId",   HeaderText = "장비 ID",    FillWeight = 70  },
            new() { Name = "MachineName", HeaderText = "장비명",     FillWeight = 110 },
            new() { Name = "Count",       HeaderText = "데이터 수",  FillWeight = 80  },
            new() { Name = "Avg",         HeaderText = "평균",       FillWeight = 90  },
            new() { Name = "Max",         HeaderText = "최대",       FillWeight = 90  },
            new() { Name = "Min",         HeaderText = "최소",       FillWeight = 90  },
            new() { Name = "StdDev",      HeaderText = "표준편차",   FillWeight = 90  },
            new() { Name = "AlertCount",  HeaderText = "위험 횟수",  FillWeight = 80  },
            new() { Name = "AlertPct",    HeaderText = "위험 비율",  FillWeight = 80  },
        };
        foreach (var c in cols) { c.SortMode = DataGridViewColumnSortMode.NotSortable; }
        _dgv.Columns.AddRange(cols);
    }

    // ════════════════════════════════════════════════════════════
    //  통계 분석 실행
    // ════════════════════════════════════════════════════════════
    private async Task AnalyzeAsync()
    {
        _btnAnalyze.Enabled = false;
        _btnAnalyze.Text    = "분석 중…";

        try
        {
            string machineIdFilter = MachineIds[_cboMachine.SelectedIndex];
            var filter = new LogQueryFilter
            {
                MachineId = machineIdFilter == "ALL" ? null : machineIdFilter,
                From      = _dtpFrom.Value.Date,
                To        = _dtpTo.Value.Date.AddDays(1),
                PageSize  = 5000,
                OrderBy   = "Timestamp ASC",
            };

            var (rows, _) = await _repo.QueryAsync(filter);
            if (rows.Count == 0)
            {
                MessageBox.Show("해당 기간/장비의 데이터가 없습니다.", "알림",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string metric   = _cboMetric.SelectedIndex switch { 1 => "humidity", 2 => "vibration", _ => "temperature" };
            string unitLabel = _cboMetric.SelectedIndex switch { 1 => "습도 (%)", 2 => "진동 (G)", _ => "온도 (℃)" };

            Func<MachineLogEntry, double> getValue = metric switch
            {
                "humidity"    => r => r.Humidity,
                "vibration"   => r => r.Vibration,
                _             => r => r.Temperature,
            };

            var allVals = rows.Select(getValue).ToList();
            double globalAvg    = allVals.Average();
            double globalMax    = allVals.Max();
            double globalMin    = allVals.Min();
            double globalStdDev = StdDev(allVals);
            int    alertTotal   = rows.Count(r => r.IsAlert);
            double alertPct     = rows.Count > 0 ? alertTotal * 100.0 / rows.Count : 0;

            _lblAvg.Text      = $"{globalAvg:F2}";
            _lblMax.Text      = $"{globalMax:F2}";
            _lblMin.Text      = $"{globalMin:F2}";
            _lblStdDev.Text   = $"{globalStdDev:F3}";
            _lblAlertCnt.Text = $"{alertTotal}건";
            _lblAlertPct.Text = $"{alertPct:F1}%";

            var groups = rows
                .GroupBy(r => r.MachineId)
                .Select(g =>
                {
                    var vals = g.Select(getValue).ToList();
                    int alerts = g.Count(r => r.IsAlert);
                    return new
                    {
                        MachineId   = g.Key,
                        MachineName = g.First().MachineName,
                        Count       = g.Count(),
                        Avg         = vals.Average(),
                        Max         = vals.Max(),
                        Min         = vals.Min(),
                        StdDev      = StdDev(vals),
                        AlertCount  = alerts,
                        AlertPct    = g.Count() > 0 ? alerts * 100.0 / g.Count() : 0,
                    };
                })
                .OrderBy(g => g.MachineId)
                .ToList();

            _dgv.Rows.Clear();
            foreach (var g in groups)
            {
                int rowIdx = _dgv.Rows.Add(
                    g.MachineId, g.MachineName, g.Count,
                    g.Avg.ToString("F2"), g.Max.ToString("F2"), g.Min.ToString("F2"),
                    g.StdDev.ToString("F3"), g.AlertCount, $"{g.AlertPct:F1}%"
                );
                if (g.AlertPct >= 30)
                {
                    _dgv.Rows[rowIdx].DefaultCellStyle.BackColor = Color.FromArgb(60, 255, 59, 90);
                    _dgv.Rows[rowIdx].DefaultCellStyle.ForeColor = ClrText;
                }
            }

            _chart.Plot.Clear();
            var labels   = groups.Select(g => g.MachineId).ToArray();
            var avgVals  = groups.Select(g => g.Avg).ToArray();
            var maxVals  = groups.Select(g => g.Max).ToArray();
            var minVals  = groups.Select(g => g.Min).ToArray();
            double[] positions = Enumerable.Range(0, labels.Length).Select(i => (double)i * 3).ToArray();

            if (positions.Length > 0)
            {
                var barAvg = _chart.Plot.Add.Bars(positions.Select(p => p).ToArray(), avgVals);
                barAvg.Color = ScottPlot.Color.FromHex("#00C896");
                barAvg.LegendText = "평균";

                var barMax = _chart.Plot.Add.Bars(positions.Select(p => p + 0.8).ToArray(), maxVals);
                barMax.Color = ScottPlot.Color.FromHex("#FF3B5A");
                barMax.LegendText = "최대";

                var barMin = _chart.Plot.Add.Bars(positions.Select(p => p + 1.6).ToArray(), minVals);
                barMin.Color = ScottPlot.Color.FromHex("#64B5F6");
                barMin.LegendText = "최소";

                var legend = _chart.Plot.ShowLegend();
                legend.FontName = ScottPlotFontHelper.KoreanFont;
                legend.FontSize = 12f;

                // ℃ 등 특수문자는 ScottPlot Title/Label에 바로 쓰면 렌더러가 처리
                // 단, SkiaSharp 폰트가 등록되어야 정상 출력 (ScottPlotFontHelper.Register 필요)
                _chart.Plot.Title($"장비별 {unitLabel} 비교");
                _chart.Plot.XLabel("장비 ID");
                _chart.Plot.YLabel(unitLabel);
                ApplyKoreanFont(_chart.Plot);

                double[] tickPositions = positions.Select(p => p + 0.8).ToArray();
                _chart.Plot.Axes.Bottom.SetTicks(tickPositions, labels);
            }

            _chart.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"분석 중 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnAnalyze.Enabled = true;
            _btnAnalyze.Text    = "분석 실행";
        }
    }

    // ════════════════════════════════════════════════════════════
    //  헬퍼
    // ════════════════════════════════════════════════════════════
    private static double StdDev(List<double> vals)
    {
        if (vals.Count < 2) return 0;
        double avg  = vals.Average();
        double sumSq = vals.Sum(v => (v - avg) * (v - avg));
        return Math.Sqrt(sumSq / (vals.Count - 1));
    }

    private static Label MakeLabel(string text, float size, Color color) =>
        new() { Text = text, Font = new Font("Malgun Gothic", size), ForeColor = color, AutoSize = true };

    private static (Label valueLabel, Panel card) MakeStatCard(string title, string initVal, Color accentColor)
    {
        var card = new Panel { Size = new Size(145, 76), BackColor = ThemeColors.Card };

        var lblTitle = new Label
        {
            Text = title, Font = new Font("Malgun Gothic", 8f),
            ForeColor = ThemeColors.Muted, AutoSize = false,
            Location = new Point(10, 10), Size = new Size(125, 18),
        };

        var lblValue = new Label
        {
            Text = initVal, Font = new Font("Malgun Gothic", 18f, FontStyle.Bold),
            ForeColor = accentColor, AutoSize = false,
            Location = new Point(10, 32), Size = new Size(125, 30),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        card.Controls.AddRange([lblTitle, lblValue]);
        return (lblValue, card);
    }

    private static void ApplyKoreanFont(ScottPlot.Plot plot)
    {
        string f = ScottPlotFontHelper.KoreanFont;
        plot.Axes.Title.Label.FontName           = f;
        plot.Axes.Bottom.Label.FontName          = f;
        plot.Axes.Bottom.TickLabelStyle.FontName = f;
        plot.Axes.Left.Label.FontName            = f;
        plot.Axes.Left.TickLabelStyle.FontName   = f;
    }
}
