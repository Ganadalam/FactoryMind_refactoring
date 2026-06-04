using System.Drawing.Drawing2D;
using FactoryMind.Models;
using FactoryMind.Services;
using FactoryMind.UI;
using Microsoft.Extensions.Logging;

namespace FactoryMind;

public sealed class FormLogin : Form
{
    // 색상 팔레트 (ThemeColors 위임)
    private static Color ClrBg     => ThemeColors.Bg;
    private static Color ClrCard   => ThemeColors.Card;
    private static Color ClrAccent => ThemeColors.Accent;
    private static Color ClrDanger => ThemeColors.Danger;
    private static Color ClrText   => ThemeColors.Text;
    private static Color ClrMuted  => ThemeColors.Muted;

    private TextBox _txtId   = null!;
    private TextBox _txtPass = null!;
    private Label   _lblMsg  = null!;

    private readonly IDataLogRepository _repo;
    private readonly UserContext        _userContext;
    private readonly ILogger<FormLogin> _logger;

    public FormLogin(IDataLogRepository repo, UserContext userContext, ILogger<FormLogin> logger)
    {
        _repo = repo;
        _userContext = userContext;
        _logger = logger;
        BuildUi();
    }

    private void BuildUi()
    {
        Text            = "로그인 - FactoryMind";
        Size            = new Size(400, 450);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterScreen;
        BackColor       = ClrBg;
        ForeColor       = ClrText;
        Font            = new Font("Malgun Gothic", 10f);

        // 로고 레이블
        var lblLogo = new Label
        {
            Text      = "⚡ FactoryMind",
            Font      = new Font("Malgun Gothic", 18f, FontStyle.Bold),
            ForeColor = ClrAccent,
            AutoSize  = true,
            Location  = new Point((Width - 200) / 2 + 10, 40),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblSub = new Label
        {
            Text      = "스마트 공장 모니터링 시스템",
            Font      = new Font("Malgun Gothic", 9.5f),
            ForeColor = ClrMuted,
            AutoSize  = true,
            Location  = new Point((Width - 200) / 2 + 10, 75),
            TextAlign = ContentAlignment.MiddleCenter
        };

        // ID 라벨 및 텍스트박스
        var lblId = new Label
        {
            Text      = "아이디",
            Location  = new Point(50, 130),
            AutoSize  = true,
            ForeColor = ClrText
        };

        _txtId = new TextBox
        {
            Location    = new Point(50, 155),
            Width       = 280,
            Font        = new Font("Malgun Gothic", 11f),
            BackColor   = ClrCard,
            ForeColor   = ClrText,
            BorderStyle = BorderStyle.FixedSingle
        };

        // 패스워드 라벨 및 텍스트박스
        var lblPass = new Label
        {
            Text      = "비밀번호",
            Location  = new Point(50, 200),
            AutoSize  = true,
            ForeColor = ClrText
        };

        _txtPass = new TextBox
        {
            Location    = new Point(50, 225),
            Width       = 280,
            Font        = new Font("Malgun Gothic", 11f),
            BackColor   = ClrCard,
            ForeColor   = ClrText,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true
        };

        // 에러 메시지 라벨
        _lblMsg = new Label
        {
            Text      = "",
            Location  = new Point(50, 270),
            AutoSize  = true,
            ForeColor = ClrDanger,
            Font      = new Font("Malgun Gothic", 9f)
        };

        // 로그인 버튼
        var btnLogin = new Button
        {
            Text      = "로그인",
            Location  = new Point(50, 310),
            Width     = 280,
            Height    = 45,
            FlatStyle = FlatStyle.Flat,
            BackColor = ClrAccent,
            ForeColor = Color.FromArgb(0x10, 0x10, 0x10),
            Font      = new Font("Malgun Gothic", 11f, FontStyle.Bold),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btnLogin.FlatAppearance.BorderSize = 0;
        btnLogin.Click += BtnLogin_Click;

        Controls.Add(lblLogo);
        Controls.Add(lblSub);
        Controls.Add(lblId);
        Controls.Add(_txtId);
        Controls.Add(lblPass);
        Controls.Add(_txtPass);
        Controls.Add(_lblMsg);
        Controls.Add(btnLogin);

        // 엔터키 지원
        AcceptButton = btnLogin;
    }

    private async void BtnLogin_Click(object? sender, EventArgs e)
    {
        string id = _txtId.Text.Trim();
        string pass = _txtPass.Text.Trim();

        _logger.LogInformation("로그인 시도 - 사용자 ID: {UserId}", id);

        try
        {
            var user = await _repo.AuthenticateAsync(id, pass);
            if (user != null)
            {
                _logger.LogInformation("로그인 성공 - 사용자 ID: {UserId}, 권한: {Role}", id, user.Role);
                _userContext.CurrentUser = user;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _logger.LogWarning("로그인 실패 - 사용자 ID: {UserId}", id);
                _lblMsg.Text = "아이디 또는 비밀번호가 일치하지 않습니다.";
                _txtPass.Clear();
                _txtPass.Focus();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "로그인 중 오류 발생");
            _lblMsg.Text = "서버 오류가 발생했습니다. 잠시 후 다시 시도해 주세요.";
        }
    }
}
