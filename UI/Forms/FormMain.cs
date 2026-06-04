using FactoryMind.Models;
using FactoryMind.Services;
using FactoryMind.UI;
using FactoryMind.UI.Controls;
using ScottPlot.WinForms;
using Microsoft.Extensions.Logging;

namespace FactoryMind;

/// <summary>
/// FactoryMind 메인 대시보드.
/// - 다크 테마 (#202020)
/// - 좌측 사이드 메뉴
/// - 상단 상태바 (알림 카운트)
/// - KPI 카드 패널
/// - 실시간 DataGridView
/// - GDI+ 인라인 스파크라인 차트
/// - SQLite 1초 배치 저장
/// </summary>
public sealed partial class FormMain : Form
{
    // ─── 서비스 및 로거 (DI 주입) ──────────────────────────────────────────
    private readonly IMachineDataService  _dataService;
    private readonly IDataLogRepository   _logRepo;
    private readonly UserContext          _userContext;
    private readonly ILogger<FormMain>    _logger;
    private readonly IServiceProvider     _sp;

    private User _currentUser => _userContext.CurrentUser!;

    // DB 저장 상태 표시 레이블
    private Label _lblDbStatus = null!;

    // 로그 폼 메뉴 버튼 참조 (사이드 메뉴에서 클릭)
    private Label? _menuLogLabel;

    // ─── 색상 팔레트 ───────────────────────────────────────────────────
    private static readonly Color ClrBg        = Color.FromArgb(0x20, 0x20, 0x20);
    private static readonly Color ClrSide      = Color.FromArgb(0x18, 0x18, 0x1C);
    private static readonly Color ClrCard      = Color.FromArgb(0x2A, 0x2A, 0x30);
    private static readonly Color ClrAccent    = Color.FromArgb(0x00, 0xC8, 0x96);
    private static readonly Color ClrDanger    = Color.FromArgb(0xFF, 0x3B, 0x5A);
    private static readonly Color ClrText      = Color.FromArgb(0xE8, 0xE8, 0xF0);
    private static readonly Color ClrMuted     = Color.FromArgb(0x88, 0x88, 0x98);
    private static readonly Color ClrGridHead  = Color.FromArgb(0x30, 0x30, 0x38);
    private static readonly Color ClrGridRow   = Color.FromArgb(0x26, 0x26, 0x2C);
    private static readonly Color ClrGridAlt   = Color.FromArgb(0x2C, 0x2C, 0x34);

    // ─── UI 컨트롤 ───────────────────────────────────────────────────
    private Panel        _pnlSide     = null!;
    private Panel        _pnlTop      = null!;
    private Panel        _pnlMain     = null!;
    private Panel        _pnlKpi      = null!;
    private FormsPlot    _formsPlot   = null!;
    private Label        _lblClock    = null!;
    private Label        _lblAlert    = null!;
    private DataGridView _dgv         = null!;
    private NotifyIcon   _notifyIcon  = null!;
    private ComboBox     _cmbMachine  = null!;
    // ★ 장비별 알림 추적 (이전 틱에서 위험이었던 장비 ID 집합)
    private readonly HashSet<string> _prevAlertSet = new();

    // 자동 정리 타이머 (24시간 주기)
    private System.Windows.Forms.Timer _purgeTimer = null!;

    // KPI 카드 참조
    private KpiCard _cardTemp  = null!;
    private KpiCard _cardHum   = null!;
    private KpiCard _cardVib   = null!;
    private KpiCard _cardAlert = null!;

    // 알림 카운터
    private int _alertCount;

    // GDI 누수 방지: dangerStyle 폰트와 스타일을 필드로 캐시
    private readonly Font _dangerFont;
    private readonly DataGridViewCellStyle _dangerStyle;

    // 차트용 히스토리 (M-001 온도)
    private readonly Queue<double> _chartData = new();
    private const int ChartPoints = 40;

    // ─── 사이드 메뉴 항목 ─────────────────────────────────────────────
    private readonly string[] _menuItems =
        ["🏭  대시보드", "📊  통계 분석", "⚙️  장비 관리", "🔔  알림 센터", "🗄  로그 조회", "💾  데이터 내보내기", "📄  PDF 리포트 생성", "⚙️  설정"];

    public FormMain(
        IDataLogRepository logRepo, 
        IMachineDataService dataService, 
        UserContext userContext, 
        ILogger<FormMain> logger,
        IServiceProvider sp)
    {
        _logRepo = logRepo;
        _dataService = dataService;
        _userContext = userContext;
        _logger = logger;
        _sp = sp;

        _dangerFont = new Font("Malgun Gothic", 9f, FontStyle.Bold);
        _dangerStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(80, 255, 59, 90),
            ForeColor = Color.White,
            Font = _dangerFont,
        };

        // ★ ScottPlot 한글 폰트 등록: Font.Automatic()/FontName 지정은 SkiaSharp 렌더러에서
        //   시스템 폰트를 직접 찾지 못함 → TTF 파일 경로로 명시적 등록이 유일한 해결책
        ScottPlotFontHelper.Register();

        InitializeComponent();
        BuildUi();
        // DB는 이미 Program.cs에서 초기화 완료
        UpdateDbStatus("SQLite 연결됨", connected: true);
        StartNetworkService();
        
        _logger.LogInformation("FormMain 대시보드 UI 초기화 완료. 사용자: {User}", _currentUser.Username);
    }

    // (InitDbAndStartAsync는 제거됨)

    private void UpdateDbStatus(string msg, bool connected)
    {
        if (_lblDbStatus is null || IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(() => UpdateDbStatus(msg, connected)); }
            catch (ObjectDisposedException) { }
            return;
        }
        _lblDbStatus.Text      = connected ? $"💾 {msg}" : $"⚠ {msg}";
        _lblDbStatus.ForeColor = connected ? ClrAccent : ClrDanger;
    }

    // ════════════════════════════════════════════════════════════════
    //  UI 구성
    // ════════════════════════════════════════════════════════════════
    private void BuildUi()
    {
        // ── Form 기본 설정 ──────────────────────────────────────────
        Text            = "FactoryMind  –  스마트 공장 모니터링";
        Size            = new Size(1400, 860);
        MinimumSize     = new Size(1100, 680);
        BackColor       = ClrBg;
        ForeColor       = ClrText;
        Font            = new Font("Malgun Gothic", 9.5f);
        StartPosition   = FormStartPosition.CenterScreen;
        // DPI 스케일 지원: App.config / csproj에서 설정하고 여기서 DPI 인식
        AutoScaleMode   = AutoScaleMode.Dpi;
        // ★ 폼 자체 DoubleBuffered: 초기 표시 시 흰 배경 플래시 제거
        DoubleBuffered  = true;

        // ── 사이드 패널 ────────────────────────────────────────────
        _pnlSide = new Panel
        {
            Dock      = DockStyle.Left,
            Width     = 210,
            BackColor = ClrSide,
        };
        BuildSideMenu();

        // ── 상단 상태바 ────────────────────────────────────────────
        _pnlTop = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 52,
            BackColor = Color.FromArgb(0x1A, 0x1A, 0x1E),
        };
        BuildTopBar();

        // ── 메인 컨텐츠 영역 ───────────────────────────────────────
        _pnlMain = new Panel
        {
            Dock      = DockStyle.Fill,
            BackColor = ClrBg,
            Padding   = new Padding(16),
        };
        BuildMainContent();

        // ── 시스템 트레이 아이콘 ──────────────────────────────────
        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Warning,
            Text = "FactoryMind 모니터링",
            Visible = true
        };
        _notifyIcon.BalloonTipClicked += (_, _) => OpenAlertCenterForm();

        // ── 자동 정리 타이머 (24h 주기, 시작 시 1회 즉시 실행) ────
        _purgeTimer = new System.Windows.Forms.Timer { Interval = 24 * 60 * 60 * 1000 };
        _purgeTimer.Tick += async (_, _) => await PurgeOldDataAsync();
        _purgeTimer.Start();
        _ = PurgeOldDataAsync(); // 시작 시 즉시 1회

        // ★ Dock 추가 순서 중요: Fill → Top → Left 순서로 추가해야 올바르게 배치됨
        // WinForms는 나중에 추가된 Dock 컨트롤이 먼저 배치됨(역순 처리)
        Controls.Add(_pnlMain);   // Fill (먼저 추가 → 마지막 배치, 나머지 공간 차지)
        Controls.Add(_pnlTop);    // Top  (두 번째 → 사이드 제외 상단)
        Controls.Add(_pnlSide);   // Left (마지막 추가 → 가장 먼저 배치, 왼쪽 고정)
    }

    // ─── 사이드 메뉴 ──────────────────────────────────────────────
    private void BuildSideMenu()
    {
        // 로고
        var logo = new Label
        {
            Text = "⚡ FactoryMind",
            Font = new Font("Malgun Gothic", 13f, FontStyle.Bold),
            ForeColor = ClrAccent,
            Dock = DockStyle.Top,
            Height = 64,
            TextAlign = ContentAlignment.MiddleCenter,
        };
        _pnlSide.Controls.Add(logo);

        // 구분선
        var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(50, 50, 58) };
        _pnlSide.Controls.Add(sep);

        // 메뉴 항목 (역순 추가 → DockStyle.Top 특성 때문)
        for (int i = _menuItems.Length - 1; i >= 0; i--)
        {
            int idx = i;
            var btn = new Label
            {
                Text = _menuItems[i],
                Font = new Font("Malgun Gothic", 9.5f),
                ForeColor = idx == 0 ? ClrAccent : ClrMuted,
                BackColor = idx == 0 ? Color.FromArgb(0, 200, 150, 30) : Color.Transparent,
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(18, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
            };
            btn.MouseEnter += (_, _) => { if (idx != 0) btn.ForeColor = ClrText; };
            btn.MouseLeave += (_, _) => { if (idx != 0) btn.ForeColor = ClrMuted; };

            // ── RBAC 권한 분리: 일반 User는 관리 기능 접근 제한 ──
            if (_currentUser.Role != "Admin" &&
                (_menuItems[idx].Contains("설정") || _menuItems[idx].Contains("데이터 내보내기") || _menuItems[idx].Contains("로그 조회") || _menuItems[idx].Contains("PDF 리포트 생성")))
            {
                btn.ForeColor = Color.FromArgb(0x40, 0x40, 0x40); // 비활성화 색상
                btn.Cursor = Cursors.No;
            }
            else
            {
                // 📊 통계 분석 메뉴 → FormStatistics 열기
                if (_menuItems[idx].Contains("통계 분석"))
                {
                    btn.Click += (_, _) => OpenStatisticsForm();
                }
                // ⚙️ 장비 관리 메뉴 → FormMachineManager 열기
                else if (_menuItems[idx].Contains("장비 관리"))
                {
                    btn.Click += (_, _) => OpenMachineManagerForm();
                }
                // 🔔 알림 센터 메뉴 → FormAlertCenter 열기
                else if (_menuItems[idx].Contains("알림 센터"))
                {
                    btn.Click += (_, _) => OpenAlertCenterForm();
                }
                // 🗄 로그 조회 메뉴 (인덱스 4) 클릭 → FormLog 열기
                else if (_menuItems[idx].Contains("로그 조회"))
                {
                    _menuLogLabel = btn;
                    btn.Click += (_, _) => OpenLogForm();
                }
                else if (_menuItems[idx].Contains("데이터 내보내기"))
                {
                    btn.Click += async (_, _) => await ExportToExcelAsync();
                }
                else if (_menuItems[idx].Contains("PDF 리포트 생성"))
                {
                    btn.Click += async (_, _) =>
                    {
                        try
                        {
                            btn.Text = "⏳  생성 중...";
                            btn.Enabled = false;

                            using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(_sp);
                            var pdfService = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<PdfReportService>(scope.ServiceProvider);
                            string path = await pdfService.GenerateDailyReportAsync();

                            MessageBox.Show("PDF 리포트가 성공적으로 생성되었습니다.", "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show($"PDF 생성 중 오류 발생: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        finally
                        {
                            btn.Text = _menuItems[idx];
                            btn.Enabled = true;
                        }
                    };
                }
                else if (_menuItems[idx].Contains("설정"))
                {
                    btn.Click += (_, _) =>
                    {
                        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(_sp);
                        var settingsForm = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormSettings>(scope.ServiceProvider);
                        settingsForm.ShowDialog(this);
                    };
                }
            }

            _pnlSide.Controls.Add(btn);
        }

        // ── 하단 고정 영역: 프로필 카드 + 로그아웃 ──────────────────
        // 구분선
        var sepBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = Color.FromArgb(50, 50, 58),
        };

        // 로그아웃 버튼
        var btnLogout = new Label
        {
            Text = "🚪  로그아웃",
            Font = new Font("Malgun Gothic", 9.5f),
            ForeColor = ClrDanger,
            BackColor = Color.Transparent,
            Dock = DockStyle.Bottom,
            Height = 42,
            Padding = new Padding(18, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
        };
        btnLogout.MouseEnter += (_, _) => btnLogout.BackColor = Color.FromArgb(255, 59, 90, 20);
        btnLogout.MouseLeave += (_, _) => btnLogout.BackColor = Color.Transparent;
        btnLogout.Click += OnLogoutClicked;

        // 사용자 프로필 카드
        var pnlProfile = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = Color.FromArgb(0x1C, 0x1C, 0x22),
            Padding = new Padding(14, 8, 10, 8),
        };

        string roleTag = _currentUser.Role == "Admin" ? "🔑 Admin" : "👤 User";
        Color roleColor = _currentUser.Role == "Admin" ? ClrAccent : ClrMuted;

        var lblName = new Label
        {
            Text = _currentUser.Username,
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            ForeColor = ClrText,
            AutoSize = false,
            Size = new Size(160, 22),
            Location = new Point(14, 10),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var lblRole = new Label
        {
            Text = roleTag,
            Font = new Font("Malgun Gothic", 8f),
            ForeColor = roleColor,
            AutoSize = false,
            Size = new Size(160, 18),
            Location = new Point(14, 32),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        pnlProfile.Controls.AddRange([lblName, lblRole]);

        // 버전 표기
        var ver = new Label
        {
            Text = "v1.1.0  SQLite",
            Font = new Font("Consolas", 7.5f),
            ForeColor = Color.FromArgb(70, 70, 80),
            Dock = DockStyle.Bottom,
            Height = 24,
            TextAlign = ContentAlignment.MiddleCenter,
        };

        _pnlSide.Controls.AddRange([ver, pnlProfile, btnLogout, sepBottom]);
    }

    // ─── 상단 바 ──────────────────────────────────────────────────
    private void BuildTopBar()
    {
        // 좌측 컨트롤들을 담을 패널 (유연한 레이아웃)
        var pnlLeft = new Panel
        {
            Dock = DockStyle.Fill,   // Fill로 변경: 우측 고정 패널 제외 나머지 공간 전부 사용
            BackColor = Color.Transparent,
            Padding = new Padding(14, 0, 0, 0),
        };

        // 페이지 제목 (로그인된 유저 표시)
        var title = new Label
        {
            Text      = $"실시간 대시보드 [{_currentUser.Username}]",
            Font      = new Font("Malgun Gothic", 12f, FontStyle.Bold),
            ForeColor = ClrText,
            AutoSize  = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        // 데이터 소스 라벨
        var lblMode = new Label
        {
            Text      = "데이터 소스:",
            Font      = new Font("Malgun Gothic", 8.5f),
            ForeColor = ClrText,
            AutoSize  = true,
        };

        // 데이터 소스 콤보박스
        var cmbMode = new ComboBox
        {
            Width = 100,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrCard,
            ForeColor = ClrText,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Malgun Gothic", 9f)
        };
        cmbMode.Items.AddRange(new object[] { "TCP", "Mock", "Manual", "MQTT" });
        cmbMode.SelectedItem = SettingsManager.Current.DataSourceMode;

        // 수동 입력 버튼
        var btnManual = new Button
        {
            Text = "직접 입력",
            Width = 80,
            Height = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrAccent,
            ForeColor = Color.Black,
            Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
            Visible = cmbMode.SelectedItem?.ToString() == "Manual"
        };

        cmbMode.SelectedIndexChanged += (s, e) => 
        {
            string mode = cmbMode.SelectedItem?.ToString() ?? "TCP";
            if (_dataService is DataServiceBroker broker)
            {
                broker.SwitchMode(mode);
            }
            btnManual.Visible = (mode == "Manual");
        };

        btnManual.Click += (s, e) =>
        {
            using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(_sp);
            var manualForm = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormManualInput>(scope.ServiceProvider);
            manualForm.ShowDialog(this);
        };

        // DB 저장 상태
        _lblDbStatus = new Label
        {
            Text      = "💾 DB 초기화 중…",
            Font      = new Font("Malgun Gothic", 8f),
            ForeColor = ClrMuted,
            AutoSize  = true,
        };

        // FlowLayoutPanel으로 좌측 컨트롤 배치
        var flowLeft = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            Height = 52,
            AutoSize = false,
        };
        // FlowLayout 수직 중앙 정렬
        foreach (Control c in new Control[] { title, lblMode, cmbMode, btnManual, _lblDbStatus })
            c.Anchor = AnchorStyles.None;
        flowLeft.Padding = new Padding(0, 12, 0, 0);
        flowLeft.Controls.Add(title);
        flowLeft.Controls.Add(lblMode);
        flowLeft.Controls.Add(cmbMode);
        flowLeft.Controls.Add(btnManual);
        flowLeft.Controls.Add(_lblDbStatus);

        // 컨트롤 간 간격 조정
        title.Margin = new Padding(0, 0, 16, 0);
        lblMode.Margin = new Padding(0, 0, 4, 0);
        cmbMode.Margin = new Padding(0, 0, 8, 0);
        btnManual.Margin = new Padding(0, 0, 16, 0);
        _lblDbStatus.Margin = new Padding(0, 0, 0, 0);

        pnlLeft.Controls.Add(flowLeft);

        // 알림 뱃지
        _lblAlert = new Label
        {
            Text      = "🔔  알림  0",
            Font      = new Font("Malgun Gothic", 9f, FontStyle.Bold),
            ForeColor = ClrDanger,
            AutoSize  = true,
        };

        // 시계
        _lblClock = new Label
        {
            Text      = DateTime.Now.ToString("HH:mm:ss"),
            Font      = new Font("Consolas", 11f, FontStyle.Bold),
            ForeColor = ClrMuted,
            AutoSize  = true,
        };

        // 우측 패널 (알림 + 시계 + 로그아웃)
        var pnlRight = new Panel
        {
            Dock      = DockStyle.Right,
            Width     = 280,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 14, 0),
        };

        // FlowLayoutPanel으로 우측 컨트롤 배치
        var flowRight = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            Height = 52,
            AutoSize = false,
            Padding = new Padding(0, 12, 0, 0),
        };

        // 로그아웃 버튼 (상단바 우측)
        var btnLogoutTop = new Button
        {
            Text      = "로그아웃",
            Font      = new Font("Malgun Gothic", 8f),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0x38, 0x18, 0x1C),
            ForeColor = ClrDanger,
            Cursor    = Cursors.Hand,
            Size      = new Size(72, 26),
        };
        btnLogoutTop.FlatAppearance.BorderColor = ClrDanger;
        btnLogoutTop.FlatAppearance.BorderSize  = 1;
        btnLogoutTop.Click += OnLogoutClicked;

        flowRight.Controls.Add(_lblAlert);
        flowRight.Controls.Add(_lblClock);
        flowRight.Controls.Add(btnLogoutTop);

        // 컨트롤 간 간격 조정
        _lblAlert.Margin = new Padding(0, 0, 12, 0);
        _lblClock.Margin = new Padding(0, 0, 12, 0);
        btnLogoutTop.Margin = new Padding(0, 0, 0, 0);

        pnlRight.Controls.Add(flowRight);

        // ★ Dock 추가 순서: Fill(pnlLeft)를 먼저, Right(pnlRight)를 나중에 추가
        _pnlTop.Controls.Add(pnlLeft);
        _pnlTop.Controls.Add(pnlRight);
    }

    // ─── 메인 컨텐츠 ──────────────────────────────────────────────
    private void BuildMainContent()
    {
        // 전체 레이아웃: TableLayoutPanel 2행
        var tbl = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            RowCount    = 3,
            ColumnCount = 1,
            BackColor   = Color.Transparent,
        };
        tbl.RowStyles.Add(new RowStyle(SizeType.Absolute,  120)); // KPI 카드
        tbl.RowStyles.Add(new RowStyle(SizeType.Absolute,  300)); // 차트 (헤더 40 + 그래프 260)
        tbl.RowStyles.Add(new RowStyle(SizeType.Percent,   100)); // 그리드

        // KPI 카드 패널
        _pnlKpi = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        BuildKpiCards();
        tbl.Controls.Add(_pnlKpi, 0, 0);

        // 차트 컨테이너 패널
        var pnlChart = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8), BackColor = ClrCard };
        
        var pnlChartHeader = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(10) };
        _cmbMachine = new ComboBox 
        { 
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ClrBg,
            ForeColor = ClrText,
            FlatStyle = FlatStyle.Flat,
            Width = 150,
            Font = new Font("Malgun Gothic", 10F, FontStyle.Bold)
        };
        _cmbMachine.Items.AddRange(new object[] { "M-001", "M-002", "M-003", "M-004", "M-005" });
        _cmbMachine.SelectedIndex = 0;
        _cmbMachine.SelectedIndexChanged += (s, e) => {
            if (_formsPlot != null) {
                _formsPlot.Plot.Title($"{_cmbMachine.SelectedItem} 실시간 온도 (°C)");
                ApplyKoreanFont(_formsPlot.Plot);
                OnDataReceived(this, EventArgs.Empty);
            }
        };

        var lblSelect = new Label { Text = "📊 모니터링 대상 장비:", ForeColor = ClrText, AutoSize = true, Font = new Font("Malgun Gothic", 10F), Location = new Point(10, 12) };
        _cmbMachine.Location = new Point(170, 10);
        
        pnlChartHeader.Controls.Add(lblSelect);
        pnlChartHeader.Controls.Add(_cmbMachine);

        // 차트 패널 (ScottPlot)
        _formsPlot = new FormsPlot
        {
            Dock      = DockStyle.Fill,
            BackColor = ClrCard,
        };
        _formsPlot.Plot.FigureBackground.Color = ScottPlot.Color.FromHex("#2A2A30");
        _formsPlot.Plot.DataBackground.Color = ScottPlot.Color.FromHex("#2A2A30");
        _formsPlot.Plot.Axes.Color(ScottPlot.Color.FromHex("#888898"));
        
        _formsPlot.Plot.Title("M-001 실시간 온도 (°C)");
        // ★ Font.Automatic(): ScottPlot이 각 텍스트 내용에 맞는 폰트를 자동 선택 (한글 지원)
        ApplyKoreanFont(_formsPlot.Plot);
        
        pnlChart.Controls.Add(_formsPlot);
        pnlChart.Controls.Add(pnlChartHeader);

        tbl.Controls.Add(pnlChart, 0, 1);

        // 그리드
        BuildGrid();
        tbl.Controls.Add(_dgv, 0, 2);

        _pnlMain.Controls.Add(tbl);
    }

    // ─── KPI 카드 ─────────────────────────────────────────────────
    private void BuildKpiCards()
    {
        _cardTemp  = new KpiCard { Icon = "🌡",  Title = "평균 온도",    Unit = "℃  (전체 평균)" };
        _cardHum   = new KpiCard { Icon = "💧",  Title = "평균 습도",    Unit = "%  (전체 평균)" };
        _cardVib   = new KpiCard { Icon = "📳",  Title = "평균 진동",    Unit = "G  (전체 평균)" };
        _cardAlert = new KpiCard { Icon = "🚨",  Title = "위험 장비 수", Unit = "대  (70℃ 초과)" };

        var cards = new[] { _cardTemp, _cardHum, _cardVib, _cardAlert };

        // ★ TableLayoutPanel 4열 균등 배치: 창 크기에 맞게 카드가 늘어남
        var tblCards = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            ColumnCount = 4,
            RowCount    = 1,
            BackColor   = Color.Transparent,
            Padding     = new Padding(0, 6, 0, 6),
            Margin      = Padding.Empty,
        };
        tblCards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
            tblCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].Dock   = DockStyle.Fill;     // ★ 카드가 셀을 꽉 채움
            cards[i].Margin = new Padding(0, 0, i < cards.Length - 1 ? 10 : 0, 0);
            tblCards.Controls.Add(cards[i], i, 0);
        }
        _pnlKpi.Controls.Add(tblCards);
    }

    // ─── DataGridView ─────────────────────────────────────────────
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
            ColumnHeadersHeight     = 38,
            RowTemplate             = { Height = 36 },
            Font                    = new Font("Malgun Gothic", 9f),
            ForeColor               = ClrText,
            DefaultCellStyle        = new DataGridViewCellStyle
            {
                BackColor    = ClrGridRow,
                ForeColor    = ClrText,
                SelectionBackColor = Color.FromArgb(60, 0, 200, 120),  // ★ FIX: alpha=0→60 (반투명 초록 강조)
                SelectionForeColor = ClrText,
                Padding      = new Padding(6, 0, 6, 0),
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor    = ClrGridAlt,
                ForeColor    = ClrText,
                SelectionBackColor = Color.FromArgb(60, 0, 200, 120),  // ★ FIX: alpha=0→60
                SelectionForeColor = ClrText,
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor    = ClrGridHead,
                ForeColor    = ClrAccent,
                Font         = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                Alignment    = DataGridViewContentAlignment.MiddleCenter,
            },
            // ★ 핵심: false가 아니면 ColumnHeadersDefaultCellStyle이 무시되고
            //         Windows 시스템 테마(흰 배경)가 헤더에 강제 적용됨
            EnableHeadersVisualStyles = false,
        };
        // ★ DoubleBuffered: 데이터 갱신 시 흰 배경 플래시(깜빡임) 방지
        typeof(DataGridView)
            .GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(_dgv, true);

        // 컬럼 정의
        var cols = new DataGridViewTextBoxColumn[]
        {
            new() { Name = "MachineId",   HeaderText = "장비 ID",    FillWeight = 80  },
            new() { Name = "MachineName", HeaderText = "장비명",     FillWeight = 120 },
            new() { Name = "Temperature", HeaderText = "온도 (℃)",   FillWeight = 90  },
            new() { Name = "Humidity",    HeaderText = "습도 (%)",   FillWeight = 90  },
            new() { Name = "Vibration",   HeaderText = "진동 (G)",   FillWeight = 90  },
            new() { Name = "Status",      HeaderText = "상태",       FillWeight = 70  },
            new() { Name = "Timestamp",   HeaderText = "최종 갱신",  FillWeight = 130 },
        };
        foreach (var c in cols)
        {
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        _dgv.Columns.AddRange(cols);

        // ── 우클릭 제어 메뉴 ──
        var ctxMenu = new ContextMenuStrip();
        ctxMenu.BackColor = ClrCard;
        ctxMenu.ForeColor = ClrText;
        
        var menuStop = new ToolStripMenuItem("🚨 강제 가동 중지 (STOP)");
        menuStop.Click += (s, e) => SendGridCommand("STOP");
        
        var menuCool = new ToolStripMenuItem("❄️ 냉각 팬 가동 (COOL)");
        menuCool.Click += (s, e) => SendGridCommand("COOL");

        ctxMenu.Items.AddRange([menuStop, menuCool]);

        _dgv.CellContextMenuStripNeeded += (s, e) =>
        {
            if (e.RowIndex >= 0 && _currentUser.Role == "Admin")
            {
                _dgv.ClearSelection();
                _dgv.Rows[e.RowIndex].Selected = true;
                e.ContextMenuStrip = ctxMenu;
            }
        };
    }

    private void SendGridCommand(string cmd)
    {
        // RBAC 이중 검증: 핸들러에서도 권한 체크
        if (!_userContext.IsAdmin)
        {
            MessageBox.Show("제어 명령은 Admin만 전송할 수 있습니다.", "권한 없음",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_dgv.SelectedRows.Count == 0) return;
        var machineId = _dgv.SelectedRows[0].Cells["MachineId"].Value?.ToString();
        if (!string.IsNullOrEmpty(machineId))
        {
            _dataService.SendCommand(machineId, cmd);
            MessageBox.Show($"[{machineId}] 장비에 '{cmd}' 명령을 전송했습니다.", "명령 전송", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ─── 네트워크 수신 ───────────────────────────────────────────────────
    private void StartNetworkService()
    {
        try
        {
            _dataService.DataReceived += OnDataReceived;
            _dataService.Start();
            _logger.LogInformation("TCP 네트워크 서비스가 시작되었습니다. (Port: {Port})", SettingsManager.Current.TcpPort);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "네트워크 서비스 시작 실패");
        }
        OnDataReceived(this, EventArgs.Empty);
    }

    // ════════════════════════════════════════════════════════════════
    //  데이터 수신 콜백 (Background 스레드에서 호출될 수 있으므로 Invoke 필요)
    // ════════════════════════════════════════════════════════════════
    private void OnDataReceived(object? sender, EventArgs e)
    {
        // 폼이 이미 닫혔거나 dispose된 경우 백그라운드 스레드 콜백 무시
        if (IsDisposed || Disposing) return;

        if (InvokeRequired)
        {
            // BeginInvoke: 비동기 post → 큐에 올라갈 시점에 폼이 닫혀도 안전하게 무시
            try { BeginInvoke(new EventHandler(OnDataReceived), sender, e); }
            catch (ObjectDisposedException) { }
            return;
        }

        var data = _dataService.GetLatestData();

        // 데이터가 없으면 UI 갱신 스킵 (TCP 모드에서 클라이언트 미연결 시)
        if (data.Count == 0) return;

        // ── 시계 갱신 ──
        _lblClock.Text = DateTime.Now.ToString("HH:mm:ss");

        // ── KPI 집계 ──
        double avgTemp  = data.Average(m => m.Temperature);
        double avgHum   = data.Average(m => m.Humidity);
        double avgVib   = data.Average(m => m.Vibration);
        int    alertCnt = data.Count(m => m.IsAlert);

        _cardTemp .Value = avgTemp.ToString("F1");
        _cardHum  .Value = avgHum .ToString("F1");
        _cardVib  .Value = avgVib .ToString("F2");
        _cardAlert.Value = alertCnt.ToString();

        // ── 신규 위험 장비 감지 → 장비별 트레이 토스트 알림 ────────
        // 이전 틱에 없었던 장비가 새로 위험이 된 경우만 알림 발생
        var currentAlertIds = data.Where(m => m.IsAlert).Select(m => m.MachineId).ToHashSet();
        var newAlerts = data
            .Where(m => m.IsAlert && !_prevAlertSet.Contains(m.MachineId))
            .ToList();
        if (newAlerts.Count > 0)
        {
            _logger.LogWarning("신규 위험 감지! 장비: {Machines}",
                string.Join(", ", newAlerts.Select(m => m.MachineId)));
            System.Media.SystemSounds.Exclamation.Play();

            // 한 개면 상세 메시지, 여러 개면 목록
            string title   = $"⚠️ FactoryMind 위험 경보 ({newAlerts.Count}대)";
            string message = newAlerts.Count == 1
                ? $"🔴 {newAlerts[0].MachineName} ({newAlerts[0].MachineId})\n" +
                  $"   온도 {newAlerts[0].Temperature:F1}℃ — 임계값 초과!"
                : string.Join("\n", newAlerts.Select(m =>
                    $"• {m.MachineName}  {m.Temperature:F1}℃"));

            _notifyIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Warning);
        }
        _prevAlertSet.Clear();
        _prevAlertSet.UnionWith(currentAlertIds);

        // ── 알림 카운터 ──
        _alertCount += alertCnt;
        _lblAlert.Text = $"🔔  알림  {_alertCount}";

        // ── 차트 데이터 (선택된 장비 온도 히스토리) ──
        string selectedMachine = _cmbMachine?.SelectedItem?.ToString() ?? "M-001";
        var history = _dataService.GetTemperatureHistory(selectedMachine, ChartPoints);
        if (history.Count > 1)
        {
            _formsPlot.Plot.Clear();
            var sig = _formsPlot.Plot.Add.Signal(history.ToArray());
            sig.Color = ScottPlot.Color.FromHex("#00C896");
            sig.LineWidth = 2.5f;

            var hline = _formsPlot.Plot.Add.HorizontalLine(SettingsManager.Current.AlertTemperature);
            hline.Color = ScottPlot.Color.FromHex("#FF3B5A");
            hline.LinePattern = ScottPlot.LinePattern.Dashed;
            hline.LineWidth = 2;

            _formsPlot.Plot.Axes.SetLimitsY(20, 100);
            // ★ Plot.Clear() 후에도 Font.Automatic()으로 한글 폰트 자동 재적용
            ApplyKoreanFont(_formsPlot.Plot);
            _formsPlot.Refresh();
        }

        // ── 그리드 갱신 ──
        UpdateGrid(data);

        // ── SQLite 비동기 저장 (Fire-and-forget, UI 블로킹 없음) ──
        // ConfigureAwait(false): 완료 후 UI 스레드 복귀 불필요
        _ = SaveToDbAsync(data);
    }

    /// <summary>
    /// 현재 스냅샷을 SQLite에 비동기 저장.
    /// 오류 발생 시 UI에 상태 표시만 하고 앱을 중단하지 않음.
    /// </summary>
    private async Task SaveToDbAsync(IReadOnlyList<MachineData> data)
    {
        try
        {
            await _logRepo.SaveBatchAsync(data);
            // 성공 시 상태 표시 (스로틀: 매번 갱신하면 깜빡임)
            UpdateDbStatus($"SQLite 저장됨  {DateTime.Now:HH:mm:ss}", connected: true);
        }
        catch (Exception ex)
        {
            UpdateDbStatus($"저장 실패: {ex.Message}", connected: false);
        }
    }

    /// <summary>통계 분석 폼 열기</summary>
    private void OpenStatisticsForm()
    {
        foreach (Form f in Application.OpenForms)
        {
            if (f is FormStatistics existing) { existing.BringToFront(); return; }
        }
        var form = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormStatistics>(_sp);
        form.Show(this);
    }

    /// <summary>장비 관리 폼 열기</summary>
    private void OpenMachineManagerForm()
    {
        foreach (Form f in Application.OpenForms)
        {
            if (f is FormMachineManager existing) { existing.BringToFront(); return; }
        }
        var form = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormMachineManager>(_sp);
        form.Show(this);
    }

    /// <summary>알림 센터 폼 열기</summary>
    private void OpenAlertCenterForm()
    {
        foreach (Form f in Application.OpenForms)
        {
            if (f is FormAlertCenter existing) { existing.BringToFront(); return; }
        }
        var alertForm = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormAlertCenter>(_sp);

        // ★ 알림 센터가 포커스를 받거나 닫힐 때 미읽음 뱃지 동기화
        alertForm.Activated += (_, _) => SyncAlertBadge(alertForm);
        alertForm.FormClosed += (_, _) => SyncAlertBadge(null);

        alertForm.Show(this);
        SyncAlertBadge(alertForm);
    }

    /// <summary>알림 센터의 미읽음 수를 상단 뱃지에 반영합니다.</summary>
    private void SyncAlertBadge(FormAlertCenter? alertForm)
    {
        int unread = alertForm?.UnreadCount ?? 0;
        if (unread > 0)
        {
            _lblAlert.Text      = $"🔔  알림  {unread}";
            _lblAlert.ForeColor = Color.FromArgb(0xFF, 0x3B, 0x5A);
        }
        else
        {
            _lblAlert.Text      = "🔔  알림  0";
            _lblAlert.ForeColor = Color.FromArgb(0x88, 0x88, 0x98);
        }
    }

    /// <summary>로그 조회 폼 열기</summary>
    private void OpenLogForm()
    {
        // 이미 열려 있으면 포커스만 이동
        foreach (Form f in Application.OpenForms)
        {
            if (f is FormLog existing)
            {
                existing.BringToFront();
                return;
            }
        }
        var logForm = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<FormLog>(_sp);
        logForm.Show(this); // 모달리스: 대시보드 조작 유지
    }

    // ─── 그리드 행 갱신 ──────────────────────────────────────────
    private void UpdateGrid(IReadOnlyList<MachineData> data)
    {
        // 행이 없으면 초기화
        if (_dgv.Rows.Count != data.Count)
        {
            _dgv.Rows.Clear();
            foreach (var m in data) _dgv.Rows.Add();
        }

        _dgv.SuspendLayout();
        for (int i = 0; i < data.Count; i++)
        {
            var m   = data[i];
            var row = _dgv.Rows[i];

            row.Cells["MachineId"]  .Value = m.MachineId;
            row.Cells["MachineName"].Value = m.MachineName;
            row.Cells["Temperature"].Value = $"{m.Temperature:F1}";
            row.Cells["Humidity"]   .Value = $"{m.Humidity:F1}";
            row.Cells["Vibration"]  .Value = $"{m.Vibration:F2}";
            row.Cells["Status"]     .Value = m.Status;
            row.Cells["Timestamp"]  .Value = m.Timestamp.ToString("HH:mm:ss");

            // ── 이상 감지: 온도 > 70℃ → 행 배경 빨간색 ──
            // 캐시된 dangerStyle 재사용 (GDI 핸들 누수 방지)
            row.DefaultCellStyle = m.IsAlert ? _dangerStyle : null!;
        }
        _dgv.ResumeLayout();
    }

    // ════════════════════════════════════════════════════════════════
    //  N일 이전 데이터 자동 정리
    // ════════════════════════════════════════════════════════════════
    private async Task PurgeOldDataAsync()
    {
        try
        {
            int keepDays = SettingsManager.Current.KeepLogsDays;
            await _logRepo.PurgeOldRecordsAsync(keepDays);
            _logger.LogInformation("자동 데이터 정리 완료 (보존 기간: {Days}일)", keepDays);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "자동 데이터 정리 중 오류");
        }
    }

    // ════════════════════════════════════════════════════════════════
    //  데이터 내보내기 (Excel Export – 현재 필터 적용)
    // ════════════════════════════════════════════════════════════════
    private async Task ExportToExcelAsync()
    {
        // ── 필터 입력 미니 다이얼로그 ─────────────────────────────
        using var dlgFilter = new Form
        {
            Text            = "Excel 내보내기 – 기간 설정",
            Size            = new Size(360, 220),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox     = false, MinimizeBox = false,
            StartPosition   = FormStartPosition.CenterParent,
            BackColor       = Color.FromArgb(0x20, 0x20, 0x20),
            ForeColor       = Color.FromArgb(0xE8, 0xE8, 0xF0),
            Font            = new Font("Malgun Gothic", 9.5f),
        };
        var lf = new Label { Text = "시작일", Location = new Point(20, 20), AutoSize = true };
        var lt = new Label { Text = "종료일", Location = new Point(20, 70), AutoSize = true };
        var dtpFrom = new DateTimePicker
        {
            Format       = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd",
            Value        = DateTime.Today.AddDays(-7),
            Location     = new Point(80, 16), Size = new Size(200, 26),
            BackColor    = Color.FromArgb(0x2A, 0x2A, 0x30),
        };
        var dtpTo = new DateTimePicker
        {
            Format       = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd",
            Value        = DateTime.Today,
            Location     = new Point(80, 66), Size = new Size(200, 26),
            BackColor    = Color.FromArgb(0x2A, 0x2A, 0x30),
        };
        var btnOk = new Button
        {
            Text = "내보내기", DialogResult = DialogResult.OK,
            Location = new Point(80, 120), Size = new Size(100, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0x00, 0xC8, 0x96), ForeColor = Color.Black,
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
            // ★ FIX: OS 비주얼 스타일이 BackColor를 덮어씌우지 않도록
            UseVisualStyleBackColor = false,
        };
        btnOk.FlatAppearance.BorderSize = 0;
        var btnCancel2 = new Button
        {
            Text = "취소", DialogResult = DialogResult.Cancel,
            Location = new Point(196, 120), Size = new Size(84, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0x38, 0x38, 0x42), ForeColor = Color.White,
            // ★ FIX: OS 비주얼 스타일이 BackColor를 덮어씌우지 않도록
            UseVisualStyleBackColor = false,
        };
        btnCancel2.FlatAppearance.BorderSize = 0;
        dlgFilter.Controls.AddRange([lf, lt, dtpFrom, dtpTo, btnOk, btnCancel2]);
        dlgFilter.AcceptButton = btnOk;
        dlgFilter.CancelButton = btnCancel2;

        if (dlgFilter.ShowDialog(this) != DialogResult.OK) return;

        var sfd = new SaveFileDialog
        {
            Filter   = "Excel 통합 문서|*.xlsx",
            Title    = "데이터 내보내기",
            FileName = $"FactoryMind_Export_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
        };
        if (sfd.ShowDialog() != DialogResult.OK) return;

        try
        {
            // ★ 현재 필터 조건 적용 (날짜 범위 + 최대 10만 건)
            var filter = new FactoryMind.Services.LogQueryFilter
            {
                From      = dtpFrom.Value.Date,
                To        = dtpTo.Value.Date.AddDays(1).AddSeconds(-1),
                PageIndex = 0,
                PageSize  = 100_000,
                OrderBy   = "Timestamp DESC",
            };
            var (exportRows, total) = await _logRepo.QueryAsync(filter);

            using var workbook = new ClosedXML.Excel.XLWorkbook();
            var sheet = workbook.Worksheets.Add("LogData");

            // 헤더
            string[] headers = ["ID", "장비 ID", "장비명", "온도(℃)", "습도(%)", "진동(G)", "상태", "위험여부", "기록 시간"];
            for (int c = 0; c < headers.Length; c++)
                sheet.Cell(1, c + 1).Value = headers[c];

            var headerRange = sheet.Range(1, 1, 1, headers.Length);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.LightBlue;

            for (int i = 0; i < exportRows.Count; i++)
            {
                var r = exportRows[i];
                sheet.Cell(i + 2, 1).Value = r.Id;
                sheet.Cell(i + 2, 2).Value = r.MachineId;
                sheet.Cell(i + 2, 3).Value = r.MachineName;
                sheet.Cell(i + 2, 4).Value = r.Temperature;
                sheet.Cell(i + 2, 5).Value = r.Humidity;
                sheet.Cell(i + 2, 6).Value = r.Vibration;
                sheet.Cell(i + 2, 7).Value = r.Status;
                sheet.Cell(i + 2, 8).Value = r.IsAlert ? "위험" : "정상";
                sheet.Cell(i + 2, 9).Value = r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss");

                // 위험 행 강조
                if (r.IsAlert)
                    sheet.Range(i + 2, 1, i + 2, headers.Length)
                         .Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.LightPink;
            }
            sheet.Columns().AdjustToContents();
            workbook.SaveAs(sfd.FileName);

            MessageBox.Show(
                $"엑셀 추출이 완료되었습니다.\n{exportRows.Count:N0}건 저장됨\n\n{sfd.FileName}",
                "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"추출 중 오류가 발생했습니다: {ex.Message}", "오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ════════════════════════════════════════════════════════════════
    //  로그아웃
    // ════════════════════════════════════════════════════════════════
    private void OnLogoutClicked(object? sender, EventArgs e)
    {
        var result = MessageBox.Show(
            $"{_currentUser.Username} 님, 정말 로그아웃하시겠습니까?",
            "로그아웃 확인",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);   // 기본값: No (실수 방지)

        if (result != DialogResult.Yes) return;

        _logger.LogInformation("사용자 로그아웃: {User}", _currentUser.Username);

        // 열려 있는 하위 폼 모두 닫기
        foreach (Form f in Application.OpenForms.Cast<Form>().ToArray())
        {
            if (f != this) f.Close();
        }

        _userContext.Logout();      // UserContext에 로그아웃 플래그 설정
        Close();                    // FormMain 닫기 → Program 루프가 로그인 화면 재표시
    }

    // ════════════════════════════════════════════════════════════════
    //  폼 닫기 시 정리
    // ════════════════════════════════════════════════════════════════
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // ★ try/finally: 예외가 발생해도 트레이 아이콘이 반드시 제거되도록 보장
        try
        {
            _dataService.Stop();
            _purgeTimer.Stop();
            _purgeTimer.Dispose();
            _dangerFont.Dispose();   // GDI 핸들 반환
            // DataGridViewCellStyle은 IDisposable이 아니므로 Dispose 불필요
            if (!_userContext.IsLogoutRequested)
                _logRepo.Dispose();  // 로그아웃 시엔 다음 세션에서 재사용하므로 유지
        }
        finally
        {
            // 트레이 아이콘은 finally에서 반드시 정리 (유령 아이콘 방지)
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // OnFormClosing 이후에도 트레이 아이콘이 남아있는 엣지 케이스 방어
        // NotifyIcon은 IsDisposed를 public으로 노출하지 않으므로
        // try/catch로 중복 Dispose를 안전하게 처리
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch (ObjectDisposedException) { /* 이미 정리됨 — 무시 */ }
        base.OnFormClosed(e);
    }

    /// <summary>
    /// ScottPlot 플롯의 모든 텍스트 요소에 등록된 한글 폰트를 명시적으로 적용.
    /// Font.Automatic()은 한국어 환경에서 폰트를 올바로 감지하지 못하는 버그가 있음.
    /// </summary>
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
