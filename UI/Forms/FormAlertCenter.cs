using FactoryMind.Services;
using FactoryMind.Models;
using FactoryMind.UI;

namespace FactoryMind;

/// <summary>
/// 🔔 알림 센터 폼.
/// - 위험 알림 실시간 목록 (IsAlert 기준: 온도 임계값 초과)
/// - 심각도 분류 (위험 / 경고 / 정보)
/// - 읽음 처리 및 전체 지우기
/// - 알림 클릭 시 상세 정보 팝업
/// </summary>
public sealed partial class FormAlertCenter : Form
{
    // ─── 색상 팔레트 ────────────────────────────────────────────
    private static Color ClrBg       => ThemeColors.Bg;
    private static Color ClrPanel    => ThemeColors.Panel;
    private static Color ClrCard     => ThemeColors.Card;
    private static Color ClrAccent   => ThemeColors.Accent;
    private static Color ClrDanger   => ThemeColors.Danger;
    private static Color ClrWarning  => ThemeColors.Warning;
    private static Color ClrInfo     => ThemeColors.Info;
    private static Color ClrText     => ThemeColors.Text;
    private static Color ClrMuted    => ThemeColors.Muted;
    private static Color ClrGridHead => ThemeColors.GridHead;
    private static Color ClrGridRow  => ThemeColors.GridRow;
    private static Color ClrGridAlt  => ThemeColors.GridAlt;

    // ─── 알림 항목 모델 ────────────────────────────────────────
    private sealed class AlertItem
    {
        public long     Id          { get; init; }
        public string   MachineId   { get; init; } = "";
        public string   MachineName { get; init; } = "";
        public double   Temperature { get; init; }
        public string   Severity    { get; init; } = "위험";
        public string   Message     { get; init; } = "";
        public DateTime Timestamp   { get; init; }
        public bool     IsRead      { get; set; }
    }

    // ─── 의존성 ───────────────────────────────────────────────
    private readonly IDataLogRepository _repo;

    // ─── 컨트롤 ───────────────────────────────────────────────
    private DataGridView   _dgv          = null!;
    private Label          _lblTitle     = null!;
    private Label          _lblUnread    = null!;
    private Label          _lblTotal     = null!;
    private Button         _btnRefresh   = null!;
    private Button         _btnMarkAll   = null!;
    private Button         _btnClearAll  = null!;
    private ComboBox       _cboSeverity  = null!;
    private ComboBox       _cboMachine   = null!;
    private DateTimePicker _dtpFrom      = null!;
    private DateTimePicker _dtpTo        = null!;
    private Panel          _pnlFilter    = null!;
    private Panel          _pnlSummary   = null!;

    // 요약 카드 레이블
    private Label _lblDangerCnt  = null!;
    private Label _lblWarningCnt = null!;
    private Label _lblInfoCnt    = null!;
    private Label _lblUnreadCnt  = null!;

    // ─── 데이터 ───────────────────────────────────────────────
    private readonly List<AlertItem> _alerts = new();

    /// <summary>현재 미읽음 알림 수 (FormMain 뱃지 동기화용)</summary>
    public int UnreadCount => _alerts.Count(a => !a.IsRead);

    public FormAlertCenter(IDataLogRepository repo)
    {
        _repo = repo;
        InitializeComponent();
        BuildUi();
        Load += async (_, _) => await LoadAlertsAsync();
    }

    private void BuildUi()
    {
        Text          = "FactoryMind  –  알림 센터";
        Size          = new Size(1200, 800);
        MinimumSize   = new Size(900, 600);
        BackColor     = ClrBg;
        ForeColor     = ClrText;
        Font          = new Font("Malgun Gothic", 9.5f);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        // ★ FIX: WinForms Dock 처리 규칙 — Controls.Add 역순으로 배치됨
        //   Fill은 "남은 공간 전부"를 차지하므로 가장 먼저 추가해야 함.
        //   Top/Bottom은 나중에 추가할수록 더 위/아래를 차지함.
        //   올바른 순서: Fill → Bottom → Top들(아래→위 순)
        BuildGrid();            // Fill — 가장 먼저 추가 (남은 공간)
        BuildBottomBar();       // Bottom
        BuildSummaryCards();    // Top (필터 바로 아래)
        BuildFilterPanel();     // Top (가장 위, 마지막 추가)
    }

    private void BuildFilterPanel()
    {
        _pnlFilter = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 140,
            BackColor = ClrPanel,
            Padding   = new Padding(14, 10, 14, 10),
        };

        // 상단 타이틀 행
        var pnlTitleRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Color.Transparent,
        };

        _lblTitle = new Label
        {
            Text      = "🔔  알림 센터",
            Font      = new Font("Malgun Gothic", 13f, FontStyle.Bold),
            ForeColor = ClrAccent,
            AutoSize  = true,
            Location  = new Point(0, 4),
        };

        // ★ FIX: 초기 Width=0 문제 → Anchor+Resize 로 처리하되 초기값을 큰 값으로 설정
        _lblUnread = new Label
        {
            Text      = "미읽음  0",
            Font      = new Font("Malgun Gothic", 9f, FontStyle.Bold),
            ForeColor = ClrDanger,
            AutoSize  = true,
            Anchor    = AnchorStyles.Top | AnchorStyles.Right,
        };

        pnlTitleRow.Controls.Add(_lblTitle);
        pnlTitleRow.Controls.Add(_lblUnread);

        // ★ FIX: Resize 이벤트로 우측 정렬 (Layout 완료 후 위치 결정)
        pnlTitleRow.Resize += (_, _) =>
        {
            if (pnlTitleRow.Width > 0)
                _lblUnread.Location = new Point(pnlTitleRow.Width - _lblUnread.Width - 10, 6);
        };
        // ★ FIX: HandleCreated 이후 최초 1회 배치
        pnlTitleRow.HandleCreated += (_, _) =>
        {
            if (pnlTitleRow.Width > 0)
                _lblUnread.Location = new Point(pnlTitleRow.Width - _lblUnread.Width - 10, 6);
        };

        // 하단 필터 컨트롤 행
        var pnlFilterRow = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
        };

        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = true,
            BackColor     = Color.Transparent,
            Dock          = DockStyle.Fill,
            Padding       = new Padding(0, 4, 0, 0),
        };

        var lblSev = MakeLabel("심각도", 8.5f, ClrMuted);
        lblSev.AutoSize = true;

        _cboSeverity = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard, ForeColor = ClrText, FlatStyle = FlatStyle.Flat,
            Font = new Font("Malgun Gothic", 9f),
            Width = 90, Height = 26,
        };
        _cboSeverity.Items.AddRange(["전체", "위험", "경고", "정보"]);
        _cboSeverity.SelectedIndex = 0;
        _cboSeverity.SelectedIndexChanged += async (_, _) => await LoadAlertsAsync();

        var lblMachine = MakeLabel("장비", 8.5f, ClrMuted);
        lblMachine.AutoSize = true;

        _cboMachine = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard, ForeColor = ClrText, FlatStyle = FlatStyle.Flat,
            Font = new Font("Malgun Gothic", 9f),
            Width = 110, Height = 26,
        };
        _cboMachine.Items.Add("전체 장비");
        foreach (var id in AppConstants.MachineIds)
            _cboMachine.Items.Add(id);
        _cboMachine.SelectedIndex = 0;
        _cboMachine.SelectedIndexChanged += async (_, _) => await LoadAlertsAsync();

        var lblFrom = MakeLabel("시작", 8.5f, ClrMuted);
        lblFrom.AutoSize = true;
        _dtpFrom = MakeDatePicker();
        _dtpFrom.Value = DateTime.Today.AddDays(-7);

        var lblTo = MakeLabel("종료", 8.5f, ClrMuted);
        lblTo.AutoSize = true;
        _dtpTo = MakeDatePicker();
        _dtpTo.Value = DateTime.Today.AddDays(1);

        _btnRefresh = MakeButton("🔄 새로고침", ClrAccent, new Size(100, 28));
        _btnRefresh.Click += async (_, _) => await LoadAlertsAsync();

        _btnMarkAll = MakeButton("✅ 전체 읽음", Color.FromArgb(0x38, 0x38, 0x42), new Size(100, 28));
        _btnMarkAll.Click += (_, _) => MarkAllAsRead();

        _btnClearAll = MakeButton("🗑 전체 지우기", Color.FromArgb(0x50, 0x20, 0x28), new Size(110, 28));
        _btnClearAll.Click += (_, _) => ClearAll();

        flow.Controls.Add(lblSev);
        flow.Controls.Add(_cboSeverity);
        flow.Controls.Add(lblMachine);
        flow.Controls.Add(_cboMachine);
        flow.Controls.Add(lblFrom);
        flow.Controls.Add(_dtpFrom);
        flow.Controls.Add(lblTo);
        flow.Controls.Add(_dtpTo);
        flow.Controls.Add(_btnRefresh);
        flow.Controls.Add(_btnMarkAll);
        flow.Controls.Add(_btnClearAll);

        lblSev.Margin      = new Padding(0, 0, 4, 0);
        _cboSeverity.Margin = new Padding(0, 0, 12, 0);
        lblMachine.Margin  = new Padding(0, 0, 4, 0);
        _cboMachine.Margin = new Padding(0, 0, 12, 0);
        lblFrom.Margin     = new Padding(0, 0, 4, 0);
        _dtpFrom.Margin    = new Padding(0, 0, 8, 0);
        lblTo.Margin       = new Padding(0, 0, 4, 0);
        _dtpTo.Margin      = new Padding(0, 0, 12, 0);
        _btnRefresh.Margin = new Padding(0, 0, 8, 0);
        _btnMarkAll.Margin = new Padding(0, 0, 8, 0);

        pnlFilterRow.Controls.Add(flow);

        // DockStyle.Top 역순 추가
        _pnlFilter.Controls.Add(pnlFilterRow);
        _pnlFilter.Controls.Add(pnlTitleRow);
        Controls.Add(_pnlFilter);
    }

    private void BuildSummaryCards()
    {
        _pnlSummary = new Panel
        {
            Dock = DockStyle.Top, Height = 80,
            BackColor = ClrBg, Padding = new Padding(14, 8, 14, 8),
        };

        var flow = new FlowLayoutPanel
        {
            Dock          = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents  = false,
            BackColor     = Color.Transparent,
        };

        string[] icons   = ["🚨", "⚠️",  "ℹ️",  "📭"];
        string[] labels  = ["위험", "경고", "정보", "미읽음"];
        Color[]  accents = [ClrDanger, ClrWarning, ClrInfo, ClrAccent];
        // ★ FIX: 심각도 필터 배열 (미읽음 카드 클릭 시 "전체"로)
        string[] sevFilters = ["위험", "경고", "정보", "전체"];

        Label[] valueLabels = new Label[4];

        for (int i = 0; i < 4; i++)
        {
            var card = new Panel
            {
                Size = new Size(180, 62), BackColor = ClrCard,
                Margin = new Padding(0, 0, 12, 0),
            };
            var lblIcon = new Label
            {
                Text = icons[i], Font = new Font("Segoe UI Emoji", 18f),
                ForeColor = accents[i], AutoSize = false,
                Size = new Size(42, 46), Location = new Point(10, 8),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            var lblName = new Label
            {
                Text = labels[i], Font = new Font("Malgun Gothic", 7.5f),
                ForeColor = ClrMuted, AutoSize = true, Location = new Point(56, 10),
            };
            var lblVal = new Label
            {
                Text = "0", Font = new Font("Malgun Gothic", 22f, FontStyle.Bold),
                ForeColor = accents[i], AutoSize = true, Location = new Point(54, 24),
            };
            valueLabels[i] = lblVal;
            card.Controls.AddRange([lblIcon, lblName, lblVal]);
            flow.Controls.Add(card);

            // ★ FIX: 클로저 캡처 버그 수정 → 루프 변수를 로컬 복사본으로 캡처
            var capturedSev = sevFilters[i];
            card.Cursor = Cursors.Hand;
            card.Click += async (_, _) =>
            {
                _cboSeverity.SelectedItem = capturedSev;
                await LoadAlertsAsync();
            };
            foreach (Control child in card.Controls)
            {
                child.Cursor = Cursors.Hand;
                child.Click += async (_, _) =>
                {
                    _cboSeverity.SelectedItem = capturedSev;
                    await LoadAlertsAsync();
                };
            }
        }

        _lblDangerCnt  = valueLabels[0];
        _lblWarningCnt = valueLabels[1];
        _lblInfoCnt    = valueLabels[2];
        _lblUnreadCnt  = valueLabels[3];

        _pnlSummary.Controls.Add(flow);
        Controls.Add(_pnlSummary);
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
            ColumnHeadersHeight = 38, RowTemplate = { Height = 36 },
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

        (string name, string header, int weight)[] cols =
        [
            ("ReadMark",    "읽음",     30),
            ("Severity",    "심각도",   60),
            ("MachineId",   "장비 ID",  70),
            ("MachineName", "장비명",   100),
            ("Temperature", "온도 (℃)", 80),
            ("Message",     "알림 내용",300),
            ("Timestamp",   "발생 시각",140),
        ];
        foreach (var (name, header, weight) in cols)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name, HeaderText = header, FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            col.DefaultCellStyle.Alignment = name == "Message"
                ? DataGridViewContentAlignment.MiddleLeft
                : DataGridViewContentAlignment.MiddleCenter;
            _dgv.Columns.Add(col);
        }
        _dgv.CellDoubleClick += OnRowDoubleClick;
        Controls.Add(_dgv);
    }

    private void BuildBottomBar()
    {
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom, Height = 36, BackColor = ClrPanel,
        };
        _lblTotal = new Label
        {
            Text = "총 0건", Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = ClrAccent, Location = new Point(14, 9), AutoSize = true,
        };
        var lblHint = new Label
        {
            Text = "더블클릭 → 상세 보기 및 읽음 처리",
            Font = new Font("Malgun Gothic", 8f),
            ForeColor = ClrMuted, Location = new Point(130, 10), AutoSize = true,
        };
        pnlBottom.Controls.AddRange([_lblTotal, lblHint]);
        Controls.Add(pnlBottom);
    }

    private async Task LoadAlertsAsync()
    {
        SetBusy(true);
        try
        {
            var filter = new LogQueryFilter
            {
                From      = _dtpFrom.Value.Date,
                To        = _dtpTo.Value.Date.AddDays(1).AddSeconds(-1),
                // ★ FIX: AlertOnly=true 는 DB의 IsAlert=1 OR Temp>threshold 조건인데
                //        심각도 "정보" (75℃ 이상)는 IsAlert 기준(70℃)과 달라 일부가 빠짐.
                //        AlertOnly 필터를 끄고 전체를 가져온 뒤 앱단에서 심각도 분류 필터링.
                AlertOnly = false,
                PageIndex = 0, PageSize = 10000,
                OrderBy   = "Timestamp DESC",
            };
            var (rows, _) = await _repo.QueryAsync(filter);
            // ★ FIX: Clear() 전에 읽음 ID 집합을 캡처해야 읽음 상태가 유지됨
            var readIds = _alerts.Where(a => a.IsRead).Select(a => a.Id).ToHashSet();
            _alerts.Clear(); // readIds 캡처 후 Clear

            string selSev     = _cboSeverity.SelectedItem?.ToString() ?? "전체";
            string selMachine = _cboMachine.SelectedItem?.ToString() ?? "전체 장비";

            double threshold = FactoryMind.Services.SettingsManager.Current.AlertTemperature;

            foreach (var r in rows)
            {
                // ★ FIX: null! 대신 명시적 nullable string? 사용
                //        임계값은 SettingsManager에서 읽어 동적으로 적용
                string? sev = r.Temperature >= 90          ? "위험"
                            : r.Temperature >= 75          ? "경고"
                            : r.Temperature >= threshold   ? "정보"
                            : null;  // 임계값 미만 = 정상, 알림 센터에 표시 안 함

                if (sev is null) continue;  // 정상 데이터 제외

                if (selSev != "전체" && sev != selSev) continue;
                if (selMachine != "전체 장비" && r.MachineId != selMachine) continue;

                _alerts.Add(new AlertItem
                {
                    Id          = r.Id,
                    MachineId   = r.MachineId,
                    MachineName = r.MachineName,
                    Temperature = r.Temperature,
                    Severity    = sev!,
                    Message     = BuildMessage(r),
                    Timestamp   = r.Timestamp,
                    // ★ FIX: readIds는 Clear() 전에 캡처된 값 — 읽음 상태 올바르게 복원
                    IsRead      = readIds.Contains(r.Id),
                });
            }
            PopulateGrid();
            UpdateSummaryCards();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"알림 로드 오류:\n{ex.Message}", "오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { SetBusy(false); }
    }

    private static string BuildMessage(MachineLogEntry r)
    {
        if (r.Temperature >= 90) return $"[긴급] {r.MachineName} 온도 {r.Temperature:F1}℃ – 즉각 조치 필요";
        if (r.Temperature >= 75) return $"[경고] {r.MachineName} 온도 {r.Temperature:F1}℃ – 임계값 초과";
        return $"[알림] {r.MachineName} 온도 {r.Temperature:F1}℃ – 모니터링 권고";
    }

    private void PopulateGrid()
    {
        _dgv.SuspendLayout();
        _dgv.Rows.Clear();
        foreach (var a in _alerts)
        {
            string sevIcon = a.Severity switch
            {
                "위험" => "🚨 위험", "경고" => "⚠️ 경고", _ => "ℹ️ 정보",
            };
            int idx = _dgv.Rows.Add(
                a.IsRead ? "✔" : "●", sevIcon,
                a.MachineId, a.MachineName,
                $"{a.Temperature:F1}", a.Message,
                a.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));

            var row = _dgv.Rows[idx];
            Color rowBg = a.Severity switch
            {
                "위험" => Color.FromArgb(a.IsRead ? 30 : 65, 255, 59, 90),
                "경고" => Color.FromArgb(a.IsRead ? 20 : 50, 255, 193, 7),
                _      => Color.FromArgb(a.IsRead ? 15 : 35, 23, 162, 248),
            };
            row.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor          = rowBg,
                ForeColor          = a.IsRead ? ClrMuted : ClrText,
                SelectionBackColor = Color.FromArgb(80, 0, 200, 150),
                SelectionForeColor = ClrText,
                Font               = a.IsRead
                    ? new Font(_dgv.Font, FontStyle.Regular)
                    : new Font(_dgv.Font, FontStyle.Bold),
            };
            row.Cells["ReadMark"].Style.ForeColor = a.IsRead ? ClrMuted : ClrDanger;
        }
        _dgv.ResumeLayout();
        _lblTotal.Text = $"총  {_alerts.Count:N0}건";
    }

    private void UpdateSummaryCards()
    {
        _lblDangerCnt.Text  = _alerts.Count(a => a.Severity == "위험").ToString("N0");
        _lblWarningCnt.Text = _alerts.Count(a => a.Severity == "경고").ToString("N0");
        _lblInfoCnt.Text    = _alerts.Count(a => a.Severity == "정보").ToString("N0");
        int unread          = _alerts.Count(a => !a.IsRead);
        _lblUnreadCnt.Text  = unread.ToString("N0");
        _lblUnread.Text     = $"미읽음  {unread}";

        // ★ FIX: 미읽음 레이블 텍스트 변경 후 위치 재조정
        if (_lblUnread.Parent is Panel p && p.Width > 0)
            _lblUnread.Location = new Point(p.Width - _lblUnread.Width - 10, 6);
    }

    private void OnRowDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _alerts.Count) return;
        var alert = _alerts[e.RowIndex];
        alert.IsRead = true;
        MessageBox.Show(
            $"장비 ID    : {alert.MachineId}\n" +
            $"장비명     : {alert.MachineName}\n" +
            $"심각도     : {alert.Severity}\n" +
            $"온도       : {alert.Temperature:F1} ℃\n" +
            $"발생 시각  : {alert.Timestamp:yyyy-MM-dd HH:mm:ss}\n\n" +
            $"내용:\n{alert.Message}",
            "알림 상세 정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
        PopulateGrid();
        UpdateSummaryCards();
    }

    private void MarkAllAsRead()
    {
        foreach (var a in _alerts) a.IsRead = true;
        PopulateGrid();
        UpdateSummaryCards();
    }

    private void ClearAll()
    {
        if (MessageBox.Show("화면의 알림 목록을 모두 지웁니다.\n(DB 데이터는 삭제되지 않습니다)\n\n계속하시겠습니까?",
            "알림 지우기", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _alerts.Clear();
        _dgv.Rows.Clear();
        _lblTotal.Text = "총  0건";
        UpdateSummaryCards();
    }

    private void SetBusy(bool busy)
    {
        Cursor              = busy ? Cursors.WaitCursor : Cursors.Default;
        _btnRefresh.Enabled = !busy;
        _btnMarkAll.Enabled = !busy;
        _btnRefresh.Text    = busy ? "로드 중…" : "🔄  새로고침";
    }

    private static Label MakeLabel(string text, float size, Color color) => new()
    {
        Text = text, Font = new Font("Malgun Gothic", size),
        ForeColor = color, BackColor = Color.Transparent,
    };
    private DateTimePicker MakeDatePicker() => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd",
        CalendarMonthBackground = ClrCard, CalendarForeColor = ClrText,
        BackColor = ClrCard, Font = new Font("Consolas", 9f),
        Width = 130, Height = 26,
    };
    private static Button MakeButton(string text, Color backColor, Size size) => new()
    {
        Text = text, BackColor = backColor, ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat, Font = new Font("Malgun Gothic", 8.5f),
        Size = size, Cursor = Cursors.Hand,
        FlatAppearance = { BorderSize = 0 },
        // ★ FIX: true이면 OS 비주얼 스타일이 BackColor를 덮어씌워 색이 안 나옴
        UseVisualStyleBackColor = false,
    };
}
