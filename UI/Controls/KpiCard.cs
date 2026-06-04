namespace FactoryMind.UI.Controls;

/// <summary>
/// 상단 KPI 카드 하나를 표현하는 재사용 컨트롤.
/// 배경색·아이콘 문자·값·단위를 외부에서 설정합니다.
/// </summary>
public sealed class KpiCard : Panel
{
    private readonly Label _lblIcon;
    private readonly Label _lblTitle;
    private readonly Label _lblValue;
    private readonly Label _lblUnit;

    public string Icon  { set => _lblIcon.Text  = value; }
    public string Title { set => _lblTitle.Text = value; }
    public string Unit  { set => _lblUnit.Text  = value; }

    public string Value
    {
        set
        {
            // UI 스레드 보호: 타이머 콜백이 다른 스레드에서 호출될 경우 대비
            if (InvokeRequired) { Invoke(() => _lblValue.Text = value); return; }
            _lblValue.Text = value;
        }
    }

    public KpiCard()
    {
        Size            = new Size(200, 110);
        MinimumSize     = new Size(160, 95);
        BackColor       = Color.FromArgb(42, 42, 48);
        BorderStyle     = BorderStyle.None;
        Padding         = new Padding(12, 10, 12, 10);
        Cursor          = Cursors.Default;

        // 깜빡임(흰 배경 플래시) 방지: DoubleBuffered
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint  |
            ControlStyles.UserPaint,
            true);

        // 아이콘
        _lblIcon = new Label
        {
            Font      = new Font("Segoe UI Emoji", 20f),
            ForeColor = Color.White,
            AutoSize  = false,
            Size      = new Size(44, 44),
            Location  = new Point(0, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
        };

        // 타이틀
        _lblTitle = new Label
        {
            Font      = new Font("Malgun Gothic", 8.5f),
            ForeColor = Color.FromArgb(160, 160, 170),
            AutoSize  = true,
            Location  = new Point(52, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
        };

        // 값 — 동적 크기 조정
        _lblValue = new Label
        {
            Font          = new Font("Consolas", 20f, FontStyle.Bold),
            ForeColor     = Color.White,
            AutoSize      = true,
            Location      = new Point(52, 22),
            TextAlign     = ContentAlignment.MiddleLeft,
            BackColor     = Color.Transparent,
        };

        // 단위 — 동적 크기 조정
        _lblUnit = new Label
        {
            Font      = new Font("Malgun Gothic", 7.5f),
            ForeColor = Color.FromArgb(130, 130, 140),
            AutoSize  = true,
            Location  = new Point(52, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
        };

        Controls.AddRange([_lblIcon, _lblTitle, _lblValue, _lblUnit]);

        // 크기 변경 시 레이아웃 재조정
        Resize += OnKpiCardResize;
    }

    private void OnKpiCardResize(object? sender, EventArgs e)
    {
        int padL  = Padding.Left;
        int iconW = 44;
        int valueX = padL + iconW + 6;

        _lblIcon.Location  = new Point(padL, (Height - 44) / 2);
        _lblTitle.Location = new Point(valueX, Padding.Top);
        _lblValue.Location = new Point(valueX, Padding.Top + 18);
        _lblUnit.Location  = new Point(valueX, Padding.Top + 18 + _lblValue.PreferredHeight + 2);
    }

    // 카드 테두리 둥글게(GDI+)
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Color.FromArgb(60, 60, 68), 1);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
