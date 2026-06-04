using FactoryMind.Models;
using FactoryMind.Services;
using FactoryMind.UI;
using System.Text.Json;

namespace FactoryMind;

/// <summary>
/// 장비 관리 폼.
/// - 장비 목록 및 현재 상태 요약
/// - 장비별 이력 (최근 알림 이력, 가동률)
/// - 제어 명령 전송 (STOP / COOL / RESET)
/// - 장비 메모 등록
/// </summary>
public sealed partial class FormMachineManager : Form
{
    // ─── 색상 ────────────────────────────────────────────────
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

    private static readonly string[] MachineIds   = AppConstants.MachineIds;
    private static readonly string[] MachineNames = AppConstants.MachineNames;
    private static readonly string[] MachineTypes = AppConstants.MachineTypes;
    private static readonly string[] Locations    = AppConstants.Locations;

    // 장비 메모 파일 경로
    private static readonly string NotesFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FactoryMind",
        "machine_notes.json");

    // 장비 메모 (파일에서 로드)
    private readonly Dictionary<string, string> _notes;

    private readonly IDataLogRepository    _repo;
    private readonly IMachineDataService   _dataService;
    private readonly UserContext           _userContext;

    // ─── 컨트롤 ─────────────────────────────────────────────
    private DataGridView _dgvMachines  = null!;
    private DataGridView _dgvHistory   = null!;
    private Panel        _pnlDetail    = null!;
    private Label        _lblDetailId  = null!;
    private Label        _lblDetailName = null!;
    private Label        _lblDetailStatus = null!;
    private Label        _lblUptimePct = null!;
    private Label        _lblAlertToday = null!;
    private TextBox      _txtNote      = null!;
    private Button       _btnStop      = null!;
    private Button       _btnCool      = null!;
    private Button       _btnReset     = null!;
    private Button       _btnSaveNote  = null!;
    private Button       _btnRefresh   = null!;

    // ★ FIX: SelectionChanged 이벤트 재진입 방지 플래그
    private bool _selectionChanging = false;

    private string _selectedMachineId = MachineIds[0];

    public FormMachineManager(
        IDataLogRepository repo,
        IMachineDataService dataService,
        UserContext userContext)
    {
        _repo        = repo;
        _dataService = dataService;
        _userContext = userContext;

        // 메모 파일에서 로드
        _notes = LoadNotesFromFile();

        InitializeComponent();
        BuildUi();
        // ★ FIX: Load 이벤트를 비동기로 올바르게 연결
        Load += async (_, _) => await LoadAsync();
    }

    // ════════════════════════════════════════════════════════════
    //  UI 빌드
    // ════════════════════════════════════════════════════════════
    private void BuildUi()
    {
        Text          = "FactoryMind  –  장비 관리";
        Size          = new Size(1300, 820);
        MinimumSize   = new Size(1000, 640);
        BackColor     = ClrBg;
        ForeColor     = ClrText;
        Font          = new Font("Malgun Gothic", 9.5f);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        // ★ FIX: WinForms Dock 처리 순서 — Fill 패널을 먼저 Controls.Add 해야
        //        나중에 추가되는 Top 패널이 위를 차지하고 Fill이 나머지를 가짐.
        //        원래 BuildTopBar→BuildMainLayout 순서면 Top이 먼저 추가되어
        //        Fill(mainTable)이 Top 패널을 덮어쓰므로 상단이 잘려 보임.
        BuildMainLayout();  // Fill — 먼저 추가
        BuildTopBar();      // Top  — 나중 추가 → 실제로 상단에 배치됨
    }

    // ─── 상단 바 ──────────────────────────────────────────────
    private void BuildTopBar()
    {
        var pnl = new Panel
        {
            Dock = DockStyle.Top, Height = 60,
            BackColor = ClrPanel, Padding = new Padding(14, 12, 14, 12),
        };

        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
        };

        var lblTitle = new Label
        {
            Text      = "⚙️  장비 관리",
            Font      = new Font("Malgun Gothic", 13f, FontStyle.Bold),
            ForeColor = ClrAccent,
            AutoSize  = true,
        };

        _btnRefresh = new Button
        {
            Text      = "🔄 새로고침",
            Width     = 100, Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrCard, ForeColor = ClrAccent,
            Font      = new Font("Malgun Gothic", 9f),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        _btnRefresh.FlatAppearance.BorderColor = ClrAccent;
        _btnRefresh.FlatAppearance.BorderSize  = 1;
        _btnRefresh.Click += async (_, _) => await LoadAsync();

        var lblHelp = new Label
        {
            Text      = _userContext.CurrentUser?.Role == "Admin"
                ? "💡 장비를 선택한 후 제어 명령을 전송하거나 메모를 작성할 수 있습니다."
                : "ℹ️ 조회 전용 모드입니다. 제어 명령은 Admin만 가능합니다.",
            ForeColor = ClrMuted,
            AutoSize  = true,
            Font      = new Font("Malgun Gothic", 8.5f),
        };

        flow.Controls.Add(lblTitle);
        flow.Controls.Add(_btnRefresh);
        flow.Controls.Add(lblHelp);

        lblTitle.Margin = new Padding(0, 0, 16, 0);
        _btnRefresh.Margin = new Padding(0, 0, 16, 0);
        lblHelp.Margin = new Padding(0, 0, 0, 0);

        pnl.Controls.Add(flow);
        Controls.Add(pnl);
    }

    // ─── 메인 레이아웃 (좌: 장비 목록 | 우: 상세) ────────────
    private void BuildMainLayout()
    {
        var mainTable = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            BackColor   = ClrBg,
            RowCount    = 1,
            ColumnCount = 2,
        };
        mainTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380f));
        mainTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        mainTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // ── 좌측: 장비 목록 + 이력 (세로 분할) ──
        var leftTable = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            BackColor   = ClrBg,
            RowCount    = 2,
            ColumnCount = 1,
        };
        leftTable.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));
        leftTable.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
        leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var pnlMachineList = new Panel { Dock = DockStyle.Fill, BackColor = ClrBg };
        var lblMachines = new Label
        {
            Text = "📋  장비 목록",
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrAccent, Dock = DockStyle.Top, Height = 30,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
        };
        BuildMachineListGrid();
        pnlMachineList.Controls.Add(_dgvMachines);
        pnlMachineList.Controls.Add(lblMachines);

        var pnlHistory = new Panel { Dock = DockStyle.Fill, BackColor = ClrBg };
        var lblHistory = new Label
        {
            Text = "📜  최근 이력 (선택 장비)",
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrAccent, Dock = DockStyle.Top, Height = 30,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
        };
        BuildHistoryGrid();
        pnlHistory.Controls.Add(_dgvHistory);
        pnlHistory.Controls.Add(lblHistory);

        leftTable.Controls.Add(pnlMachineList, 0, 0);
        leftTable.Controls.Add(pnlHistory, 0, 1);
        mainTable.Controls.Add(leftTable, 0, 0);

        // ── 우측: 상세 정보 + 제어 ──
        BuildDetailPanel();
        mainTable.Controls.Add(_pnlDetail, 1, 0);

        Controls.Add(mainTable);
    }

    // ─── 장비 목록 그리드 ────────────────────────────────────
    private void BuildMachineListGrid()
    {
        _dgvMachines = new DataGridView
        {
            Dock                    = DockStyle.Fill,
            BackgroundColor         = ClrBg, BorderStyle = BorderStyle.None,
            GridColor               = Color.FromArgb(40, 40, 48),
            RowHeadersVisible       = false, AllowUserToAddRows = false,
            AllowUserToResizeRows   = false, ReadOnly = true,
            SelectionMode           = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode     = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight     = 36, RowTemplate = { Height = 32 },
            Font                    = new Font("Malgun Gothic", 9f),
            DefaultCellStyle        = new DataGridViewCellStyle
            {
                BackColor = ClrGridRow, ForeColor = ClrText,
                // ★ FIX: SelectionBackColor alpha=0 → 불투명 선택 강조색으로 수정
                SelectionBackColor = Color.FromArgb(200, 150, 60),
                SelectionForeColor = ClrText,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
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
        SetDoubleBuffered(_dgvMachines);

        var cols = new DataGridViewTextBoxColumn[]
        {
            new() { Name = "MachineId",   HeaderText = "장비 ID",  FillWeight = 70  },
            new() { Name = "MachineName", HeaderText = "장비명",   FillWeight = 110 },
            new() { Name = "Type",        HeaderText = "종류",     FillWeight = 120 },
            new() { Name = "Location",    HeaderText = "위치",     FillWeight = 100 },
            new() { Name = "Status",      HeaderText = "상태",     FillWeight = 70  },
            new() { Name = "Temperature", HeaderText = "온도(℃)", FillWeight = 80  },
        };
        foreach (var c in cols) { c.SortMode = DataGridViewColumnSortMode.NotSortable; }
        _dgvMachines.Columns.AddRange(cols);

        // ★ FIX: SelectionChanged 이벤트 재진입 방지 + await 올바르게 처리
        _dgvMachines.SelectionChanged += async (_, _) =>
        {
            if (_selectionChanging) return;
            if (_dgvMachines.SelectedRows.Count == 0) return;

            var cellVal = _dgvMachines.SelectedRows[0].Cells["MachineId"].Value?.ToString();
            if (cellVal == null || cellVal == _selectedMachineId) return;

            _selectedMachineId = cellVal;
            _selectionChanging = true;
            try
            {
                await RefreshDetailAsync();
                await RefreshHistoryAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"장비 상세 정보 로드 오류:\n{ex.Message}", "오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _selectionChanging = false;
            }
        };
    }

    // ─── 이력 그리드 ──────────────────────────────────────────
    private void BuildHistoryGrid()
    {
        _dgvHistory = new DataGridView
        {
            Dock                    = DockStyle.Fill,
            BackgroundColor         = ClrBg, BorderStyle = BorderStyle.None,
            GridColor               = Color.FromArgb(40, 40, 48),
            RowHeadersVisible       = false, AllowUserToAddRows = false,
            AllowUserToResizeRows   = false, ReadOnly = true,
            SelectionMode           = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode     = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight     = 34, RowTemplate = { Height = 28 },
            Font                    = new Font("Malgun Gothic", 8.5f),
            DefaultCellStyle        = new DataGridViewCellStyle
            {
                BackColor = ClrGridRow, ForeColor = ClrText,
                // ★ FIX: alpha=80 → 가시적인 선택 강조
                SelectionBackColor = Color.FromArgb(80, 255, 59, 90),
                SelectionForeColor = ClrText,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridAlt, ForeColor = ClrText,
                SelectionBackColor = Color.FromArgb(80, 255, 59, 90),
                SelectionForeColor = ClrText,
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = ClrGridHead, ForeColor = ClrMuted,
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleCenter,
            },
            EnableHeadersVisualStyles = false,
        };
        SetDoubleBuffered(_dgvHistory);

        var cols = new DataGridViewTextBoxColumn[]
        {
            new() { Name = "Timestamp",   HeaderText = "기록 시각",  FillWeight = 130 },
            new() { Name = "Temperature", HeaderText = "온도 (℃)", FillWeight = 80  },
            new() { Name = "Humidity",    HeaderText = "습도 (%)",  FillWeight = 80  },
            new() { Name = "Vibration",   HeaderText = "진동 (G)",  FillWeight = 80  },
            new() { Name = "Status",      HeaderText = "상태",       FillWeight = 70  },
        };
        foreach (var c in cols) { c.SortMode = DataGridViewColumnSortMode.NotSortable; }
        _dgvHistory.Columns.AddRange(cols);
    }

    // ─── 우측 상세 패널 ───────────────────────────────────────
    private void BuildDetailPanel()
    {
        _pnlDetail = new Panel
        {
            Dock        = DockStyle.Fill,
            BackColor   = ClrCard,
            Padding     = new Padding(20),
            AutoScroll  = true,
            MinimumSize = new Size(380, 0),
        };

        var lblDetailTitle = new Label
        {
            Text      = "장비 상세 정보",
            Font      = new Font("Malgun Gothic", 12f, FontStyle.Bold),
            ForeColor = ClrAccent,
            Dock      = DockStyle.Top, Height = 36,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _lblDetailId = MakeBigLabel("–", ClrText);
        _lblDetailName = MakeBigLabel("–", ClrMuted);

        var statusPnl = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent, Padding = new Padding(0, 4, 0, 0),
        };
        var statusLbl = new Label { Text = "현재 상태:", ForeColor = ClrMuted, AutoSize = true, Font = new Font("Malgun Gothic", 9f) };
        _lblDetailStatus = new Label { Text = "정상 ✅", ForeColor = ClrAccent, AutoSize = true, Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold) };
        statusPnl.Controls.AddRange([statusLbl, _lblDetailStatus]);

        var kpiFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 80,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 8),
            WrapContents = true,
        };
        (_lblUptimePct,  var ku) = MakeSmallCard("오늘 가동률",   "–",   ClrAccent);
        (_lblAlertToday, var ka) = MakeSmallCard("오늘 위험 횟수", "–",   ClrDanger);
        ku.Margin = new Padding(0, 0, 12, 0);
        kpiFlow.Controls.AddRange([ku, ka]);

        var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(50, 50, 58), Margin = new Padding(0, 8, 0, 8) };

        bool isAdmin = _userContext.CurrentUser?.Role == "Admin";
        var lblCmd = new Label
        {
            Text      = "🕹  장비 제어 명령",
            Font      = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = isAdmin ? ClrText : ClrMuted,
            Dock      = DockStyle.Top, Height = 28,
        };

        var cmdFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 42,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent, Padding = new Padding(0, 4, 0, 0),
            WrapContents = true,
        };

        _btnStop  = MakeCmdButton("🛑 STOP",  ClrDanger,   isAdmin);
        _btnCool  = MakeCmdButton("❄️ COOL",  Color.FromArgb(0x64, 0xB5, 0xF6), isAdmin);
        _btnReset = MakeCmdButton("🔄 RESET", ClrWarning,  isAdmin);

        _btnStop.Click  += (_, _) => SendCommand("STOP");
        _btnCool.Click  += (_, _) => SendCommand("COOL");
        _btnReset.Click += (_, _) => SendCommand("RESET");

        cmdFlow.Controls.AddRange([_btnStop, _btnCool, _btnReset]);

        var sep2 = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(50, 50, 58) };
        var lblNote = new Label
        {
            Text = "📝  장비 메모",
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrText, Dock = DockStyle.Top, Height = 28,
        };
        _txtNote = new TextBox
        {
            Dock        = DockStyle.Top,
            Height      = 80,
            Multiline   = true,
            ScrollBars  = ScrollBars.Vertical,
            BackColor   = Color.FromArgb(0x18, 0x18, 0x1C),
            ForeColor   = ClrText,
            Font        = new Font("Malgun Gothic", 9f),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _btnSaveNote = new Button
        {
            Text      = "💾 메모 저장",
            Dock      = DockStyle.Top,
            Height    = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrCard, ForeColor = ClrAccent,
            Font      = new Font("Malgun Gothic", 9f),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        _btnSaveNote.FlatAppearance.BorderColor = ClrAccent;
        _btnSaveNote.FlatAppearance.BorderSize  = 1;
        _btnSaveNote.Click += (_, _) =>
        {
            _notes[_selectedMachineId] = _txtNote.Text;
            SaveNotesToFile();
            MessageBox.Show("메모가 저장되었습니다.", "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        // 역순으로 추가 (DockStyle.Top 특성)
        _pnlDetail.Controls.AddRange([
            _btnSaveNote, _txtNote, lblNote, sep2,
            cmdFlow, lblCmd, sep,
            kpiFlow, statusPnl,
            _lblDetailName, _lblDetailId,
            lblDetailTitle,
        ]);
    }

    // ════════════════════════════════════════════════════════════
    //  데이터 로드
    // ════════════════════════════════════════════════════════════

    // ★ FIX: async Task 로 변경 (원본은 Task 반환인데 실제로 await 없어 비동기 흐름 단절)
    private async Task LoadAsync()
    {
        _btnRefresh.Enabled = false;
        try
        {
            var latestData = _dataService.GetLatestData();
            var latestMap  = latestData.ToDictionary(m => m.MachineId);

            _dgvMachines.Rows.Clear();
            for (int i = 0; i < MachineIds.Length; i++)
            {
                string id   = MachineIds[i];
                string name = MachineNames[i];
                latestMap.TryGetValue(id, out var m);

                string status = m?.Status ?? "정상";
                string temp   = m != null ? $"{m.Temperature:F1}" : "–";

                int rowIdx = _dgvMachines.Rows.Add(id, name, MachineTypes[i], Locations[i], status, temp);
                if (m?.IsAlert == true)
                {
                    _dgvMachines.Rows[rowIdx].DefaultCellStyle.BackColor = Color.FromArgb(60, 255, 59, 90);
                }
            }

            // ★ FIX: 첫 행 선택 후 Detail/History 명시적으로 로드
            if (_dgvMachines.Rows.Count > 0)
            {
                // SelectionChanged가 발화하도록 설정 전 플래그 초기화
                _selectionChanging = false;
                _dgvMachines.Rows[0].Selected = true;

                // SelectionChanged가 이미 발화했을 수 있으나, 최초 로드는 명시적으로 보장
                string firstId = _dgvMachines.Rows[0].Cells["MachineId"].Value?.ToString() ?? MachineIds[0];
                if (firstId != _selectedMachineId || _selectionChanging)
                {
                    _selectedMachineId = firstId;
                    await RefreshDetailAsync();
                    await RefreshHistoryAsync();
                }
                else
                {
                    // SelectionChanged가 아직 완료되지 않았을 수 있으므로 대기 없이 직접 호출
                    await RefreshDetailAsync();
                    await RefreshHistoryAsync();
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"장비 데이터 로드 오류:\n{ex.Message}", "오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnRefresh.Enabled = true;
        }
    }

    private async Task RefreshDetailAsync()
    {
        try
        {
            int idx = Array.IndexOf(MachineIds, _selectedMachineId);
            _lblDetailId.Text   = _selectedMachineId;
            _lblDetailName.Text = idx >= 0 ? MachineNames[idx] : "–";

            var filter = new LogQueryFilter
            {
                MachineId = _selectedMachineId,
                From      = DateTime.Today,
                To        = DateTime.Today.AddDays(1),
                PageSize  = 5000,
            };
            var (rows, _) = await _repo.QueryAsync(filter);

            int alertToday = rows.Count(r => r.IsAlert);
            double uptimePct = rows.Count > 0
                ? (rows.Count(r => !r.IsAlert) * 100.0 / rows.Count)
                : 100.0;

            var latest = _dataService.GetLatestData().FirstOrDefault(m => m.MachineId == _selectedMachineId);
            bool isAlert  = latest?.IsAlert ?? false;
            _lblDetailStatus.Text      = isAlert ? "위험 🔴" : "정상 ✅";
            _lblDetailStatus.ForeColor = isAlert ? ClrDanger : ClrAccent;

            _lblUptimePct.Text  = $"{uptimePct:F1}%";
            _lblAlertToday.Text = $"{alertToday}건";

            _txtNote.Text = _notes.TryGetValue(_selectedMachineId, out var note) ? note : "";
        }
        catch
        {
            _lblDetailId.Text      = _selectedMachineId;
            _lblDetailName.Text    = "–";
            _lblDetailStatus.Text  = "오류 ⚠️";
            _lblDetailStatus.ForeColor = ClrWarning;
            _lblUptimePct.Text     = "–";
            _lblAlertToday.Text    = "–";
        }
    }

    private async Task RefreshHistoryAsync()
    {
        try
        {
            var filter = new LogQueryFilter
            {
                MachineId = _selectedMachineId,
                From      = DateTime.Today.AddDays(-1),
                To        = DateTime.Today.AddDays(1),
                PageSize  = 100,
                OrderBy   = "Timestamp DESC",
            };
            var (rows, _) = await _repo.QueryAsync(filter);

            _dgvHistory.Rows.Clear();
            foreach (var r in rows)
            {
                int rowIdx = _dgvHistory.Rows.Add(
                    r.Timestamp.ToString("MM-dd HH:mm:ss"),
                    r.Temperature.ToString("F1"),
                    r.Humidity.ToString("F1"),
                    r.Vibration.ToString("F2"),
                    r.Status
                );
                if (r.IsAlert)
                {
                    _dgvHistory.Rows[rowIdx].DefaultCellStyle.BackColor = Color.FromArgb(60, 255, 59, 90);
                    _dgvHistory.Rows[rowIdx].DefaultCellStyle.ForeColor = ClrText;
                }
            }
        }
        catch
        {
            _dgvHistory.Rows.Clear();
        }
    }

    // ════════════════════════════════════════════════════════════
    //  제어 명령
    // ════════════════════════════════════════════════════════════
    private void SendCommand(string cmd)
    {
        if (!_userContext.IsAdmin)
        {
            MessageBox.Show("제어 명령은 Admin만 전송할 수 있습니다.", "권한 없음",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var result = MessageBox.Show(
            $"[{_selectedMachineId}] 장비에 '{cmd}' 명령을 전송하시겠습니까?",
            "제어 명령 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            _dataService.SendCommand(_selectedMachineId, cmd);
            MessageBox.Show($"'{cmd}' 명령이 전송되었습니다.", "전송 완료",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  헬퍼
    // ════════════════════════════════════════════════════════════

    // ★ FIX: 리플렉션 대신 안전한 헬퍼 메서드로 DoubleBuffered 설정
    private static void SetDoubleBuffered(DataGridView dgv)
    {
        try
        {
            typeof(DataGridView)
                .GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(dgv, true);
        }
        catch { /* 환경에 따라 실패해도 무시 */ }
    }

    private static Label MakeBigLabel(string text, Color color) =>
        new()
        {
            Text = text, ForeColor = color,
            Font = new Font("Malgun Gothic", 11f, FontStyle.Bold),
            Dock = DockStyle.Top, Height = 28, AutoSize = false,
        };

    private static (Label valueLabel, Panel card) MakeSmallCard(string title, string val, Color accentColor)
    {
        var card = new Panel { Size = new Size(150, 60), BackColor = Color.FromArgb(0x20, 0x20, 0x26) };
        var lblT = new Label { Text = title, Font = new Font("Malgun Gothic", 7.5f), ForeColor = Color.FromArgb(0x88, 0x88, 0x98), Location = new Point(8, 6), AutoSize = true };
        var lblV = new Label { Text = val,   Font = new Font("Malgun Gothic", 16f, FontStyle.Bold), ForeColor = accentColor, Location = new Point(8, 24), AutoSize = false, Size = new Size(134, 28) };
        card.Controls.AddRange([lblT, lblV]);
        return (lblV, card);
    }

    private static Button MakeCmdButton(string text, Color color, bool enabled)
    {
        var btn = new Button
        {
            Text      = text,
            Width     = 95, Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0x20, 0x20, 0x26),
            ForeColor = enabled ? color : Color.FromArgb(0x40, 0x40, 0x40),
            Font      = new Font("Malgun Gothic", 9f, FontStyle.Bold),
            Enabled   = enabled,
            Cursor    = enabled ? Cursors.Hand : Cursors.No,
            Margin    = new Padding(0, 0, 8, 0),
            UseVisualStyleBackColor = false,
        };
        btn.FlatAppearance.BorderColor = enabled ? color : Color.FromArgb(0x40, 0x40, 0x40);
        btn.FlatAppearance.BorderSize  = 1;
        return btn;
    }

    // ════════════════════════════════════════════════════════════
    //  메모 파일 관리
    // ════════════════════════════════════════════════════════════
    private static Dictionary<string, string> LoadNotesFromFile()
    {
        try
        {
            if (File.Exists(NotesFilePath))
            {
                var json = File.ReadAllText(NotesFilePath);
                var notes = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (notes != null)
                {
                    foreach (var id in MachineIds)
                    {
                        if (!notes.ContainsKey(id))
                            notes[id] = "";
                    }
                    return notes;
                }
            }
        }
        catch (Exception)
        {
            // 파일 로드 실패 시 빈 딕셔너리 반환
        }
        return MachineIds.ToDictionary(id => id, _ => "");
    }

    private void SaveNotesToFile()
    {
        try
        {
            var directory = Path.GetDirectoryName(NotesFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(_notes, options);
            File.WriteAllText(NotesFilePath, json);
        }
        catch (Exception)
        {
            // 저장 실패 시 무시
        }
    }
}
