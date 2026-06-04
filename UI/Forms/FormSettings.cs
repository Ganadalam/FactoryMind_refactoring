using FactoryMind.Models;
using FactoryMind.Services;
using FactoryMind.UI;

namespace FactoryMind;

public sealed class FormSettings : Form
{
    private static Color ClrBg     => ThemeColors.Bg;
    private static Color ClrPanel  => ThemeColors.Panel;
    private static Color ClrCard   => ThemeColors.Card;
    private static Color ClrAccent => ThemeColors.Accent;
    private static Color ClrText   => ThemeColors.Text;
    private static Color ClrMuted  => ThemeColors.Muted;

    private static readonly string[] MachineIds   = AppConstants.MachineIds;
    private static readonly string[] MachineNames = AppConstants.MachineNames;

    private readonly IMachineDataService _dataService;

    // ─ 전역 설정 컨트롤 ──────────────────────────────────────────
    private NumericUpDown _numPort      = null!;
    private NumericUpDown _numAlertTemp = null!;
    private NumericUpDown _numRefresh   = null!;
    private NumericUpDown _numKeepDays  = null!;

    // ─ 장비별 임계값 컨트롤 ──────────────────────────────────────
    private readonly NumericUpDown[] _numMachineThresh = new NumericUpDown[5];

    public FormSettings(IMachineDataService dataService)
    {
        _dataService = dataService;
        BuildUi();
        LoadSettings();
    }

    private void BuildUi()
    {
        Text            = "환경 설정";
        Size            = new Size(420, 660);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        BackColor       = ClrBg;
        ForeColor       = ClrText;
        Font            = new Font("Malgun Gothic", 10f);

        // ─ 타이틀 바 ──────────────────────────────────────────────
        var pnlTitle = new Panel
        {
            Dock = DockStyle.Top, Height = 44,
            BackColor = ClrPanel, Padding = new Padding(18, 0, 0, 0),
        };
        var lblTitle = new Label
        {
            Text = "⚙️  환경 설정",
            Font = new Font("Malgun Gothic", 12f, FontStyle.Bold),
            ForeColor = ClrAccent, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        pnlTitle.Controls.Add(lblTitle);
        Controls.Add(pnlTitle);

        int labelX = 30, ctrlX = 220, rowH = 50;
        int yBase  = 56;

        // ── 전역 설정 ──────────────────────────────────────────────
        AddSectionHeader("🌐  전역 설정", yBase - 4);

        MakeRow(labelX, ctrlX, yBase + 20,        rowH, "TCP 수신 포트",            ref _numPort,      1024, 65535, 0);
        MakeRow(labelX, ctrlX, yBase + 20 + rowH, rowH, "전역 위험 온도 임계값 (℃)", ref _numAlertTemp, 30,   150,   1);
        MakeRow(labelX, ctrlX, yBase + 20 + rowH*2, rowH, "대시보드 갱신 주기 (초)", ref _numRefresh,   1,    60,    0);
        MakeRow(labelX, ctrlX, yBase + 20 + rowH*3, rowH, "로그 자동 보존 기간 (일)", ref _numKeepDays,  1,    365,   0);

        // ── 구분선 ────────────────────────────────────────────────
        int sepY = yBase + 20 + rowH * 4 + 4;
        var sep = new Panel { Location = new Point(labelX, sepY), Size = new Size(360, 1), BackColor = Color.FromArgb(50, 50, 58) };
        Controls.Add(sep);

        // ── 장비별 임계값 ──────────────────────────────────────────
        int threshY = sepY + 12;
        AddSectionHeader("🎛  장비별 온도 임계값 (℃)", threshY);

        for (int i = 0; i < 5; i++)
        {
            var lbl = new Label
            {
                Text      = $"{MachineIds[i]}  {MachineNames[i]}",
                Location  = new Point(labelX, threshY + 22 + rowH * i + (rowH - 18) / 2),
                AutoSize  = true, ForeColor = ClrText,
            };
            var num = new NumericUpDown
            {
                Location      = new Point(ctrlX, threshY + 22 + rowH * i + (rowH - 26) / 2),
                Width         = 110,
                Minimum       = 30, Maximum = 150,
                DecimalPlaces = 1,
                BackColor     = ClrCard, ForeColor = ClrText,
                BorderStyle   = BorderStyle.FixedSingle,
                Font          = new Font("Malgun Gothic", 10f),
            };
            _numMachineThresh[i] = num;
            Controls.Add(lbl);
            Controls.Add(num);
        }

        // ── 저장 / 취소 ───────────────────────────────────────────
        int btnY = threshY + 22 + rowH * 5 + 8;
        var btnSave = new Button
        {
            Text      = "저장",
            Location  = new Point(40, btnY),
            Width     = 150, Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrAccent, ForeColor = Color.FromArgb(0x10, 0x10, 0x10),
            Font      = new Font("Malgun Gothic", 10f, FontStyle.Bold),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += BtnSave_Click;

        var btnCancel = new Button
        {
            Text      = "취소",
            Location  = new Point(210, btnY),
            Width     = 150, Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrCard, ForeColor = ClrText,
            Font      = new Font("Malgun Gothic", 10f),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btnCancel.FlatAppearance.BorderColor = ClrMuted;
        btnCancel.FlatAppearance.BorderSize  = 1;
        btnCancel.Click += (_, _) => Close();

        Controls.Add(btnSave);
        Controls.Add(btnCancel);
    }

    private void AddSectionHeader(string text, int y)
    {
        Controls.Add(new Label
        {
            Text      = text,
            Font      = new Font("Malgun Gothic", 9f, FontStyle.Bold),
            ForeColor = ClrMuted,
            Location  = new Point(30, y),
            AutoSize  = true,
        });
    }

    private void MakeRow(int labelX, int ctrlX, int y, int rowH,
                         string label, ref NumericUpDown num,
                         decimal min, decimal max, int decimals)
    {
        var lbl = new Label
        {
            Text     = label,
            Location = new Point(labelX, y + (rowH - 18) / 2),
            AutoSize = true, ForeColor = ClrText,
        };
        num = new NumericUpDown
        {
            Location      = new Point(ctrlX, y + (rowH - 26) / 2),
            Width         = 110,
            Minimum       = min, Maximum = max,
            DecimalPlaces = decimals,
            BackColor     = ClrCard, ForeColor = ClrText,
            BorderStyle   = BorderStyle.FixedSingle,
            Font          = new Font("Malgun Gothic", 10f),
        };
        Controls.Add(lbl);
        Controls.Add(num);
    }

    private void LoadSettings()
    {
        var s = SettingsManager.Current;
        _numPort.Value      = s.TcpPort;
        _numAlertTemp.Value = (decimal)s.AlertTemperature;
        _numRefresh.Value   = s.RefreshIntervalSeconds;
        _numKeepDays.Value  = s.KeepLogsDays;

        // 장비별 임계값 로드 (없으면 전역값)
        for (int i = 0; i < 5; i++)
        {
            double thresh = s.GetThreshold(MachineIds[i]);
            _numMachineThresh[i].Value = (decimal)thresh;
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        var s = SettingsManager.Current;
        s.TcpPort                = (int)_numPort.Value;
        s.AlertTemperature       = (double)_numAlertTemp.Value;
        s.RefreshIntervalSeconds = (int)_numRefresh.Value;
        s.KeepLogsDays           = (int)_numKeepDays.Value;

        // 장비별 임계값 저장
        s.MachineThresholds.Clear();
        for (int i = 0; i < 5; i++)
            s.MachineThresholds[MachineIds[i]] = (double)_numMachineThresh[i].Value;

        SettingsManager.Save();

        // ★ 새로고침 주기 즉시 반영 (앱 재시작 불필요)
        if (_dataService is DataServiceBroker broker)
            broker.UpdateInterval();

        MessageBox.Show(
            "설정이 저장되었습니다.\n" +
            "・새로고침 주기, 임계값: 즉시 적용\n" +
            "・TCP 포트 변경: 앱 재시작 후 적용",
            "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Close();
    }
}
