using System.Drawing.Drawing2D;
using FactoryMind.Services;
using FactoryMind.UI;

namespace FactoryMind;

/// <summary>
/// 📋 데이터 로그 조회 폼 (개선 버전).
/// - 장비 필터 / 날짜 범위 / 위험만 보기
/// - 페이징 200건/페이지
/// - 위험 행 빨간 하이라이트 / CSV 내보내기
/// - 요약 통계 카드 / 헤더 클릭 정렬 / 하단 선택행 상세 / 초기화 버튼
/// - 스파크라인: 선택 행 장비의 온도 추이 미니 차트
/// </summary>
public sealed partial class FormLog : Form
{
    // ─── 색상 팔레트 ──────────────────────────────────────────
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

    private readonly IDataLogRepository _repo;

    private ComboBox       _cboMachine   = null!;
    private DateTimePicker _dtpFrom      = null!;
    private DateTimePicker _dtpTo        = null!;
    private CheckBox       _chkAlertOnly = null!;
    private Button         _btnSearch    = null!;
    private Button         _btnExport    = null!;
    private Button         _btnReset     = null!;
    private Button         _btnPrev      = null!;
    private Button         _btnNext      = null!;
    private Label          _lblPaging    = null!;
    private Label          _lblTotal     = null!;
    private Label          _lblDbPath    = null!;
    private Label          _lblSelected  = null!;
    private DataGridView   _dgv          = null!;

    // 스파크라인 미니 차트
    private Panel        _pnlSparkline = null!;
    private PictureBox   _pbSpark      = null!;
    private Label        _lblSparkInfo = null!;
    private List<double> _sparkData    = new();
    private string       _sparkMachineId = "";
    private Panel        _pnlFilter    = null!;
    private Panel        _pnlStats     = null!;

    // 요약 카드 레이블
    private Label _lblStatTotal   = null!;
    private Label _lblStatDanger  = null!;
    private Label _lblStatRate    = null!;
    private Label _lblStatAvgTemp = null!;

    private int    _pageIndex;
    private int    _totalCount;
    private string _orderBy = "Timestamp DESC";
    private const int PageSize = 200;

    private static readonly string[] MachineIds =
        ["(전체)", .. AppConstants.MachineIds];

    public FormLog(IDataLogRepository repo)
    {
        _repo = repo;
        InitializeComponent();
        BuildUi();
        Load += async (_, _) => await SearchAsync();
    }

    private void BuildUi()
    {
        Text          = "FactoryMind  –  데이터 로그 조회";
        Size          = new Size(1300, 860);
        MinimumSize   = new Size(1000, 640);
        BackColor     = ClrBg;
        ForeColor     = ClrText;
        Font          = new Font("Malgun Gothic", 9.5f);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        // ★ FIX: WinForms Dock 규칙 — Fill을 가장 먼저 추가해야 남은 공간을 올바르게 차지함
        BuildGrid();            // Fill — 먼저 추가 (남은 공간)
        BuildPagingBar();       // Bottom (맨 아래)
        BuildSparklinePanel();  // Bottom (페이징바 바로 위)
        BuildStatsPanel();      // Top (필터 아래)
        BuildFilterPanel();     // Top (가장 위, 마지막 추가)
    }

    private void BuildFilterPanel()
    {
        _pnlFilter = new Panel
        {
            Dock = DockStyle.Top, Height = 86,
            BackColor = ClrPanel, Padding = new Padding(14, 0, 14, 0),
        };

        var lblTitle = MakeLabel("📋  로그 조회", 13f, FontStyle.Bold, ClrAccent);
        lblTitle.Location = new Point(14, 10); lblTitle.AutoSize = true;

        _lblDbPath = new Label
        {
            Text      = $"DB: {_repo.DatabasePath}",
            Font      = new Font("Consolas", 7.5f),
            ForeColor = Color.FromArgb(70, 70, 80),
            AutoSize  = false, Size = new Size(600, 18),
            Location  = new Point(14, 28), TextAlign = ContentAlignment.MiddleLeft,
        };

        var lblM = MakeLabel("장비", 8.5f, FontStyle.Regular, ClrMuted);
        lblM.Location = new Point(14, 56); lblM.AutoSize = true;

        _cboMachine = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard, ForeColor = ClrText, FlatStyle = FlatStyle.Flat,
            Font = new Font("Malgun Gothic", 9f),
            Location = new Point(50, 52), Size = new Size(110, 26),
        };
        _cboMachine.Items.AddRange(MachineIds);
        _cboMachine.SelectedIndex = 0;

        var lblFrom = MakeLabel("시작", 8.5f, FontStyle.Regular, ClrMuted);
        lblFrom.Location = new Point(176, 56); lblFrom.AutoSize = true;
        _dtpFrom = MakeDatePicker(new Point(210, 52));
        _dtpFrom.Value = DateTime.Today.AddDays(-1);

        var lblTo = MakeLabel("종료", 8.5f, FontStyle.Regular, ClrMuted);
        lblTo.Location = new Point(380, 56); lblTo.AutoSize = true;
        _dtpTo = MakeDatePicker(new Point(414, 52));
        _dtpTo.Value = DateTime.Today.AddDays(1);

        _chkAlertOnly = new CheckBox
        {
            Text = "⚠ 위험만", ForeColor = ClrDanger, BackColor = Color.Transparent,
            Font = new Font("Malgun Gothic", 9f),
            Location = new Point(584, 54), AutoSize = true,
        };

        _btnSearch = MakeButton("🔍  검색", ClrAccent, new Point(678, 48), new Size(100, 30));
        _btnSearch.Click += async (_, _) => { _pageIndex = 0; await SearchAsync(); };

        _btnReset = MakeButton("↺  초기화", Color.FromArgb(0x38, 0x38, 0x42), new Point(786, 48), new Size(90, 30));
        _btnReset.Click += async (_, _) =>
        {
            _cboMachine.SelectedIndex = 0;
            _dtpFrom.Value = DateTime.Today.AddDays(-1);
            _dtpTo.Value   = DateTime.Today.AddDays(1);
            _chkAlertOnly.Checked = false;
            _pageIndex = 0;
            await SearchAsync();
        };

        _btnExport = MakeButton("⬇ CSV 내보내기", Color.FromArgb(0x44, 0x44, 0x50), new Point(884, 48), new Size(130, 30));
        _btnExport.Click += async (_, _) => await ExportCsvAsync();

        _dtpFrom.ValueChanged        += async (_, _) => { _pageIndex = 0; await SearchAsync(); };
        _dtpTo.ValueChanged          += async (_, _) => { _pageIndex = 0; await SearchAsync(); };
        _chkAlertOnly.CheckedChanged += async (_, _) => { _pageIndex = 0; await SearchAsync(); };
        _cboMachine.SelectedIndexChanged += async (_, _) => { _pageIndex = 0; await SearchAsync(); };

        _pnlFilter.Controls.AddRange([
            lblTitle, _lblDbPath,
            lblM, _cboMachine,
            lblFrom, _dtpFrom,
            lblTo, _dtpTo,
            _chkAlertOnly,
            _btnSearch, _btnReset, _btnExport,
        ]);
        Controls.Add(_pnlFilter);
    }

    private void BuildStatsPanel()
    {
        _pnlStats = new Panel
        {
            Dock = DockStyle.Top, Height = 76,
            BackColor = ClrBg, Padding = new Padding(14, 8, 14, 6),
        };

        var flow = new FlowLayoutPanel
        {
            Dock          = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = false,
            BackColor     = Color.Transparent,
        };

        string[] icons   = ["📦", "🚨", "📊", "🌡"];
        string[] labels  = ["조회 건수", "위험 건수", "위험 비율", "평균 온도"];
        Color[]  accents = [ClrText, ClrDanger, ClrWarning, ClrAccent];

        Label[] valueLabels = new Label[4];
        for (int i = 0; i < 4; i++)
        {
            var card = new Panel
            {
                Size = new Size(190, 60), BackColor = ClrCard,
                Margin = new Padding(0, 0, 10, 0),
            };
            var lblIcon = new Label
            {
                Text = icons[i], Font = new Font("Segoe UI Emoji", 16f),
                ForeColor = accents[i], AutoSize = false,
                Size = new Size(36, 44), Location = new Point(8, 8),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            var lblName = new Label
            {
                Text = labels[i], Font = new Font("Malgun Gothic", 7.5f),
                ForeColor = ClrMuted, AutoSize = true, Location = new Point(48, 8),
            };
            var lblVal = new Label
            {
                Text = "–", Font = new Font("Malgun Gothic", 18f, FontStyle.Bold),
                ForeColor = accents[i], AutoSize = true, Location = new Point(46, 24),
            };
            valueLabels[i] = lblVal;
            card.Controls.AddRange([lblIcon, lblName, lblVal]);
            flow.Controls.Add(card);
        }

        _lblStatTotal   = valueLabels[0];
        _lblStatDanger  = valueLabels[1];
        _lblStatRate    = valueLabels[2];
        _lblStatAvgTemp = valueLabels[3];
        _pnlStats.Controls.Add(flow);
        Controls.Add(_pnlStats);
    }

    private void BuildGrid()
    {
        _dgv = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = ClrBg,
            BorderStyle = BorderStyle.None, GridColor = Color.FromArgb(40, 40, 48),
            RowHeadersVisible = false, AllowUserToAddRows = false,
            AllowUserToResizeRows = false, ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 38, RowTemplate = { Height = 34 },
            Font = new Font("Malgun Gothic", 9f), ForeColor = ClrText,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridRow, ForeColor = ClrText,
                // ★ FIX: SelectionBackColor alpha=0 → 불투명 강조색
                SelectionBackColor = Color.FromArgb(200, 150, 60),
                SelectionForeColor = ClrText, Padding = new Padding(6, 0, 6, 0),
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridAlt, ForeColor = ClrText,
                SelectionBackColor = Color.FromArgb(200, 150, 60),
                SelectionForeColor = ClrText,
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridHead, ForeColor = ClrAccent,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleCenter,
            },
            EnableHeadersVisualStyles = false,
        };
        try
        {
            typeof(DataGridView)
                .GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(_dgv, true);
        }
        catch { /* 무시 */ }

        (string name, string header, int weight)[] colDefs =
        [
            ("Id",          "ID",        50),
            ("MachineId",   "장비 ID",   70),
            ("MachineName", "장비명",    100),
            ("Temperature", "온도 (℃)", 80),
            ("Humidity",    "습도 (%)",  80),
            ("Vibration",   "진동 (G)",  80),
            ("Status",      "상태",      65),
            ("Timestamp",   "기록 시각", 140),
        ];
        foreach (var (name, header, weight) in colDefs)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name, HeaderText = header, FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.Programmatic,
            };
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _dgv.Columns.Add(col);
        }
        _dgv.ColumnHeaderMouseClick += OnHeaderClick;
        // ★ FIX: SelectionChanged 에서 스파크라인 로드 연결
        _dgv.SelectionChanged += OnSelectionChanged;
        Controls.Add(_dgv);
    }

    private void BuildPagingBar()
    {
        var pnlPaging = new Panel
        {
            Dock = DockStyle.Bottom, Height = 44, BackColor = ClrPanel,
        };

        _btnPrev = MakeButton("◀  이전", Color.FromArgb(0x38, 0x38, 0x42), new Point(12, 7), new Size(80, 30));
        _btnPrev.Click += async (_, _) =>
        {
            if (_pageIndex > 0) { _pageIndex--; await SearchAsync(); }
        };

        _btnNext = MakeButton("다음  ▶", Color.FromArgb(0x38, 0x38, 0x42), new Point(100, 7), new Size(80, 30));
        _btnNext.Click += async (_, _) =>
        {
            if ((_pageIndex + 1) * PageSize < _totalCount) { _pageIndex++; await SearchAsync(); }
        };

        _lblPaging = new Label
        {
            Text = "페이지 -/-", Font = new Font("Consolas", 9f),
            ForeColor = ClrMuted, Location = new Point(192, 12), AutoSize = true,
        };
        _lblTotal = new Label
        {
            Text = "총 0건", Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = ClrAccent, Location = new Point(320, 12), AutoSize = true,
        };
        _lblSelected = new Label
        {
            Text = "", Font = new Font("Consolas", 8.5f),
            ForeColor = ClrMuted, Location = new Point(460, 12), AutoSize = true,
        };
        pnlPaging.Controls.AddRange([_btnPrev, _btnNext, _lblPaging, _lblTotal, _lblSelected]);
        Controls.Add(pnlPaging);
    }

    private async Task SearchAsync()
    {
        SetBusy(true);
        try
        {
            var filter = new LogQueryFilter
            {
                MachineId = _cboMachine.SelectedIndex == 0
                    ? null : _cboMachine.SelectedItem?.ToString(),
                From      = _dtpFrom.Value.Date,
                To        = _dtpTo.Value.Date.AddDays(1).AddSeconds(-1),
                AlertOnly = _chkAlertOnly.Checked ? true : null,
                PageIndex = _pageIndex,
                PageSize  = PageSize,
                OrderBy   = _orderBy,
            };
            var (rows, total) = await _repo.QueryAsync(filter);
            _totalCount = total;
            PopulateGrid(rows);
            UpdatePaging();
            UpdateStatsCards(rows);

            // ★ FIX: 검색 후 스파크라인 초기화
            ClearSparkline();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"조회 오류:\n{ex.Message}", "오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { SetBusy(false); }
    }

    private void PopulateGrid(IReadOnlyList<MachineLogEntry> rows)
    {
        _dgv.SuspendLayout();
        _dgv.Rows.Clear();
        foreach (var r in rows)
        {
            int idx = _dgv.Rows.Add(
                r.Id, r.MachineId, r.MachineName,
                $"{r.Temperature:F1}", $"{r.Humidity:F1}", $"{r.Vibration:F2}",
                r.Status, r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));

            if (r.IsAlert)
            {
                _dgv.Rows[idx].DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor          = Color.FromArgb(70, 255, 59, 90),
                    ForeColor          = Color.White,
                    Font               = new Font(_dgv.Font, FontStyle.Bold),
                    SelectionBackColor = Color.FromArgb(120, 255, 59, 90),
                    SelectionForeColor = Color.White,
                    Alignment          = DataGridViewContentAlignment.MiddleCenter,
                };
            }
        }
        _dgv.ResumeLayout();
    }

    private void UpdateStatsCards(IReadOnlyList<MachineLogEntry> rows)
    {
        if (rows.Count == 0)
        {
            _lblStatTotal.Text = "0"; _lblStatDanger.Text = "0";
            _lblStatRate.Text = "0%"; _lblStatAvgTemp.Text = "–";
            return;
        }
        int    dangerCnt  = rows.Count(r => r.IsAlert);
        double dangerRate = (double)dangerCnt / rows.Count * 100.0;
        double avgTemp    = rows.Average(r => r.Temperature);
        _lblStatTotal.Text   = _totalCount.ToString("N0");
        _lblStatDanger.Text  = dangerCnt.ToString("N0");
        _lblStatRate.Text    = $"{dangerRate:F1}%";
        _lblStatAvgTemp.Text = $"{avgTemp:F1}℃";
    }

    private void UpdatePaging()
    {
        int totalPages = Math.Max((int)Math.Ceiling(_totalCount / (double)PageSize), 1);
        _lblPaging.Text  = $"페이지  {_pageIndex + 1} / {totalPages}";
        _lblTotal.Text   = $"총  {_totalCount:N0}건";
        _btnPrev.Enabled = _pageIndex > 0;
        _btnNext.Enabled = (_pageIndex + 1) * PageSize < _totalCount;
    }

    private async void OnHeaderClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex < 0) return;
        string colName = _dgv.Columns[e.ColumnIndex].Name;
        if (colName is not ("Temperature" or "Humidity" or "Vibration" or "Timestamp" or "MachineId"))
            return;
        bool asc = _orderBy == $"{colName} ASC";
        _orderBy = asc ? $"{colName} DESC" : $"{colName} ASC";
        foreach (DataGridViewColumn col in _dgv.Columns)
            col.HeaderText = col.HeaderText.Replace(" ▲", "").Replace(" ▼", "");
        _dgv.Columns[e.ColumnIndex].HeaderText += _orderBy.EndsWith("ASC") ? " ▲" : " ▼";
        _pageIndex = 0;
        try { await SearchAsync(); }
        catch (Exception ex)
        {
            MessageBox.Show($"정렬 중 오류가 발생했습니다:\n{ex.Message}", "오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ★ FIX: SelectionChanged에서 스파크라인 로드 + 선택행 상세 표시를 모두 처리
    private async void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (_dgv.SelectedRows.Count == 0)
        {
            _lblSelected.Text = "";
            ClearSparkline();
            return;
        }

        var row = _dgv.SelectedRows[0];
        string machineId = row.Cells["MachineId"].Value?.ToString() ?? "";

        _lblSelected.Text =
            $"선택: [{machineId}] {row.Cells["MachineName"].Value}  " +
            $"온도 {row.Cells["Temperature"].Value}℃  습도 {row.Cells["Humidity"].Value}%  " +
            $"진동 {row.Cells["Vibration"].Value}G  @ {row.Cells["Timestamp"].Value}";

        if (!string.IsNullOrEmpty(machineId))
        {
            try { await LoadSparklineAsync(machineId); }
            catch { ClearSparkline(); }
        }
    }

    private async Task ExportCsvAsync()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "CSV 파일 저장", Filter = "CSV 파일 (*.csv)|*.csv",
            FileName = $"factory_log_{DateTime.Now:yyyyMMdd_HHmmss}.csv", DefaultExt = "csv",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        try
        {
            var filter = new LogQueryFilter
            {
                MachineId = _cboMachine.SelectedIndex == 0 ? null : _cboMachine.SelectedItem?.ToString(),
                From = _dtpFrom.Value.Date, To = _dtpTo.Value.Date.AddDays(1).AddSeconds(-1),
                AlertOnly = _chkAlertOnly.Checked ? true : null,
                PageIndex = 0, PageSize = 100_000, OrderBy = _orderBy,
            };
            var (rows, _) = await _repo.QueryAsync(filter);
            await Task.Run(async () =>
            {
                await using var sw = new StreamWriter(dlg.FileName, false, System.Text.Encoding.UTF8);
                await sw.WriteLineAsync("ID,장비ID,장비명,온도(℃),습도(%),진동(G),상태,위험여부,기록시각");
                foreach (var r in rows)
                    await sw.WriteLineAsync(
                        $"{r.Id},{r.MachineId},{r.MachineName}," +
                        $"{r.Temperature:F1},{r.Humidity:F1},{r.Vibration:F2}," +
                        $"{r.Status},{(r.IsAlert ? "위험" : "정상")}," +
                        $"{r.Timestamp:yyyy-MM-dd HH:mm:ss}");
            });
            MessageBox.Show($"내보내기 완료!\n{rows.Count:N0}건 저장됨\n\n{dlg.FileName}",
                "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"내보내기 오류:\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { SetBusy(false); }
    }

    // ════════════════════════════════════════════════════════════
    //  스파크라인 미니 차트
    // ════════════════════════════════════════════════════════════
    private void BuildSparklinePanel()
    {
        _pnlSparkline = new Panel
        {
            Dock      = DockStyle.Bottom,
            Height    = 88,
            BackColor = ClrCard,
            Padding   = new Padding(10, 6, 10, 4),
        };

        _lblSparkInfo = new Label
        {
            Dock      = DockStyle.Top,
            Height    = 18,
            Font      = new Font("Malgun Gothic", 8f),
            ForeColor = ClrMuted,
            Text      = "로그를 선택하면 온도 추이가 표시됩니다.",
            BackColor = Color.Transparent,
        };

        _pbSpark = new PictureBox
        {
            Dock      = DockStyle.Fill,
            BackColor = ClrCard,
        };
        _pbSpark.Paint += OnSparklinePaint;

        _pnlSparkline.Controls.Add(_pbSpark);
        _pnlSparkline.Controls.Add(_lblSparkInfo);
        Controls.Add(_pnlSparkline);
    }

    private async Task LoadSparklineAsync(string machineId)
    {
        _sparkMachineId = machineId;
        try
        {
            var filter = new LogQueryFilter
            {
                MachineId = machineId,
                From      = DateTime.Today.AddDays(-1),
                To        = DateTime.Now,
                PageSize  = 80,
                OrderBy   = "Timestamp ASC",
            };
            var (rows, _) = await _repo.QueryAsync(filter);
            _sparkData = rows.Select(r => r.Temperature).ToList();

            int idx = Array.IndexOf(AppConstants.MachineIds, machineId);
            string name = idx >= 0 ? AppConstants.MachineNames[idx] : machineId;

            double avg = _sparkData.Count > 0 ? _sparkData.Average() : 0;
            double max = _sparkData.Count > 0 ? _sparkData.Max()     : 0;
            double min = _sparkData.Count > 0 ? _sparkData.Min()     : 0;
            _lblSparkInfo.Text =
                $"📊 {machineId}  {name}  |  " +
                $"평균 {avg:F1}℃  최대 {max:F1}℃  최소 {min:F1}℃  " +
                $"({_sparkData.Count}건, 최근 24h)";

            _pbSpark.Invalidate();
        }
        catch
        {
            _sparkData.Clear();
            _pbSpark.Invalidate();
        }
    }

    private void ClearSparkline()
    {
        _sparkData.Clear();
        _lblSparkInfo.Text = "로그를 선택하면 온도 추이가 표시됩니다.";
        _pbSpark.Invalidate();
    }

    private void OnSparklinePaint(object? sender, PaintEventArgs e)
    {
        var g  = e.Graphics;
        var rc = _pbSpark.ClientRectangle;
        g.Clear(ClrCard);

        if (_sparkData.Count < 2) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;

        double threshold = FactoryMind.Services.SettingsManager.Current.GetThreshold(_sparkMachineId);
        double dataMin   = Math.Min(_sparkData.Min(), 20.0);
        double dataMax   = Math.Max(_sparkData.Max(), threshold + 5);
        double range     = dataMax - dataMin;
        if (range < 1) range = 1;

        int   pad = 6;
        float w   = rc.Width  - pad * 2;
        float h   = rc.Height - pad * 2;

        // 임계선
        float ty = pad + (float)((dataMax - threshold) / range * h);
        using var dashPen = new Pen(Color.FromArgb(160, 255, 59, 90), 1f)
            { DashStyle = DashStyle.Dash };
        g.DrawLine(dashPen, pad, ty, pad + w, ty);

        // 데이터 포인트
        var pts = new PointF[_sparkData.Count];
        for (int i = 0; i < _sparkData.Count; i++)
        {
            float x = pad + i * (w / (_sparkData.Count - 1));
            float y = pad + (float)((dataMax - _sparkData[i]) / range * h);
            pts[i] = new PointF(x, y);
        }

        // 라인
        using var linePen = new Pen(Color.FromArgb(0x00, 0xC8, 0x96), 1.8f);
        g.DrawLines(linePen, pts);

        // 마지막 포인트 강조
        var last    = pts[^1];
        bool isAlert = _sparkData[^1] > threshold;
        using var dotBrush = new SolidBrush(isAlert
            ? Color.FromArgb(0xFF, 0x3B, 0x5A)
            : Color.FromArgb(0x00, 0xC8, 0x96));
        g.FillEllipse(dotBrush, last.X - 4, last.Y - 4, 8, 8);
    }

    private void SetBusy(bool busy)
    {
        Cursor             = busy ? Cursors.WaitCursor : Cursors.Default;
        _btnSearch.Enabled = !busy; _btnExport.Enabled = !busy; _btnReset.Enabled = !busy;
        _btnSearch.Text    = busy ? "조회 중…" : "🔍  검색";
    }

    private static Label MakeLabel(string text, float size, FontStyle style, Color color) => new()
    {
        Text = text, Font = new Font("Malgun Gothic", size, style),
        ForeColor = color, BackColor = Color.Transparent,
    };
    private DateTimePicker MakeDatePicker(Point loc) => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd",
        CalendarMonthBackground = ClrCard, CalendarForeColor = ClrText,
        BackColor = ClrCard, Font = new Font("Consolas", 9f),
        Location = loc, Size = new Size(158, 26),
    };
    private static Button MakeButton(string text, Color backColor, Point loc, Size size) => new()
    {
        Text = text, BackColor = backColor, ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat, Font = new Font("Malgun Gothic", 8.5f),
        Location = loc, Size = size, Cursor = Cursors.Hand,
        FlatAppearance = { BorderSize = 0 },
        UseVisualStyleBackColor = false,
    };
}
