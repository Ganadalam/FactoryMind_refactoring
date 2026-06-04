using FactoryMind.Services;

namespace FactoryMind;

public sealed class FormManualInput : Form
{
    private static readonly Color ClrBg     = Color.FromArgb(0x20, 0x20, 0x20);
    private static readonly Color ClrCard   = Color.FromArgb(0x2A, 0x2A, 0x30);
    private static readonly Color ClrAccent = Color.FromArgb(0x00, 0xC8, 0x96);
    private static readonly Color ClrText   = Color.FromArgb(0xE8, 0xE8, 0xF0);

    private readonly DataServiceBroker _broker;

    private ComboBox _cmbMachineId = null!;
    private NumericUpDown _numTemp = null!;
    private NumericUpDown _numHum = null!;
    private NumericUpDown _numVib = null!;

    public FormManualInput(DataServiceBroker broker)
    {
        _broker = broker;
        BuildUi();
    }

    private void BuildUi()
    {
        Text = "수동 데이터 입력";
        Size = new Size(350, 320);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = ClrBg;
        ForeColor = ClrText;
        Font = new Font("Malgun Gothic", 10f);

        var lblMachine = new Label { Text = "대상 장비", Location = new Point(30, 30), AutoSize = true };
        _cmbMachineId = new ComboBox
        {
            Location = new Point(150, 28),
            Width = 130,
            BackColor = ClrCard,
            ForeColor = ClrText,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat
        };
        _cmbMachineId.Items.AddRange(["M-001", "M-002", "M-003", "M-004", "M-005"]);
        _cmbMachineId.SelectedIndex = 0;

        var lblTemp = new Label { Text = "온도 (℃)", Location = new Point(30, 80), AutoSize = true };
        _numTemp = new NumericUpDown
        {
            Location = new Point(150, 78), Width = 130, Minimum = 0, Maximum = 150, DecimalPlaces = 1, Value = 25.0m, BackColor = ClrCard, ForeColor = ClrText
        };

        var lblHum = new Label { Text = "습도 (%)", Location = new Point(30, 130), AutoSize = true };
        _numHum = new NumericUpDown
        {
            Location = new Point(150, 128), Width = 130, Minimum = 0, Maximum = 100, DecimalPlaces = 1, Value = 50.0m, BackColor = ClrCard, ForeColor = ClrText
        };

        var lblVib = new Label { Text = "진동 (G)", Location = new Point(30, 180), AutoSize = true };
        _numVib = new NumericUpDown
        {
            Location = new Point(150, 178), Width = 130, Minimum = 0, Maximum = 10, DecimalPlaces = 2, Value = 0.5m, BackColor = ClrCard, ForeColor = ClrText
        };

        var btnSend = new Button
        {
            Text = "전송", Location = new Point(50, 230), Width = 100, Height = 35,
            FlatStyle = FlatStyle.Flat, BackColor = ClrAccent, ForeColor = Color.Black,
            UseVisualStyleBackColor = false,
        };
        btnSend.Click += BtnSend_Click;

        var btnClose = new Button
        {
            Text = "닫기", Location = new Point(180, 230), Width = 100, Height = 35,
            FlatStyle = FlatStyle.Flat, BackColor = ClrCard, ForeColor = ClrText,
            UseVisualStyleBackColor = false,
        };
        btnClose.Click += (_, _) => Close();

        Controls.AddRange([lblMachine, _cmbMachineId, lblTemp, _numTemp, lblHum, _numHum, lblVib, _numVib, btnSend, btnClose]);
    }

    private void BtnSend_Click(object? sender, EventArgs e)
    {
        string machineId = _cmbMachineId.SelectedItem?.ToString() ?? "M-001";
        double temp = (double)_numTemp.Value;
        double hum = (double)_numHum.Value;
        double vib = (double)_numVib.Value;

        _broker.InjectManualData(machineId, temp, hum, vib);
    }
}
