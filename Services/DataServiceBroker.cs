using FactoryMind.Models;
using Microsoft.Extensions.Logging;

namespace FactoryMind.Services;

/// <summary>
/// 런타임에 설정된 DataSourceMode에 따라 여러 데이터 서비스 중 하나로 
/// 로직을 위임하는 브로커 클래스입니다.
/// </summary>
public sealed class DataServiceBroker : IMachineDataService
{
    public event EventHandler? DataReceived;

    private readonly TcpMachineDataService _tcpService;
    private readonly MockMachineDataService _mockService;
    private readonly ManualMachineDataService _manualService;
    private readonly MqttMachineDataService _mqttService;
    private readonly ILogger<DataServiceBroker> _logger;

    private IMachineDataService _activeService;

    public DataServiceBroker(
        TcpMachineDataService tcpService,
        MockMachineDataService mockService,
        ManualMachineDataService manualService,
        MqttMachineDataService mqttService,
        ILogger<DataServiceBroker> logger)
    {
        _tcpService = tcpService;
        _mockService = mockService;
        _manualService = manualService;
        _mqttService = mqttService;
        _logger = logger;

        _tcpService.DataReceived += OnChildDataReceived;
        _mockService.DataReceived += OnChildDataReceived;
        _manualService.DataReceived += OnChildDataReceived;
        _mqttService.DataReceived += OnChildDataReceived;

        _activeService = GetServiceFromSettings();
    }

    private void OnChildDataReceived(object? sender, EventArgs e)
    {
        if (sender == _activeService)
        {
            DataReceived?.Invoke(this, e);
        }
    }

    private IMachineDataService GetServiceFromSettings()
    {
        string mode = SettingsManager.Current.DataSourceMode;
        if (mode == "Mock") return _mockService;
        if (mode == "Manual") return _manualService;
        if (mode == "MQTT") return _mqttService;
        return _tcpService;
    }

    public void Start()
    {
        _logger.LogInformation("DataServiceBroker 시작. 현재 모드: {Mode}", SettingsManager.Current.DataSourceMode);
        _activeService.Start();
    }

    public void Stop()
    {
        _activeService.Stop();
        // MQTT는 IDisposable이므로 앱 종료 시 명시적 정리
        _mqttService.Dispose();
        _logger.LogInformation("DataServiceBroker 종료.");
    }

    /// <summary>
    /// 런타임 데이터 소스 전환
    /// </summary>
    public void SwitchMode(string mode)
    {
        if (SettingsManager.Current.DataSourceMode == mode) return;

        _logger.LogInformation("데이터 소스 모드 전환: {OldMode} -> {NewMode}", SettingsManager.Current.DataSourceMode, mode);

        _activeService.Stop();
        
        SettingsManager.Current.DataSourceMode = mode;
        SettingsManager.Save();
        
        _activeService = GetServiceFromSettings();
        _activeService.Start();
        
        // 전환 즉시 UI 갱신을 위해 데이터 수신 이벤트 발생
        DataReceived?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 새로고침 주기 변경 후 Mock 타이머에 즉시 반영.
    /// FormSettings 저장 시 호출됩니다.
    /// </summary>
    public void UpdateInterval() => _mockService.UpdateInterval();

    public IReadOnlyList<MachineData> GetLatestData() => _activeService.GetLatestData();

    public IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30) => _activeService.GetTemperatureHistory(machineId, count);

    public void SendCommand(string machineId, string command) => _activeService.SendCommand(machineId, command);

    /// <summary>
    /// 수동 데이터 입력을 위한 전용 메서드 (수동 모드일 때만 동작)
    /// </summary>
    public void InjectManualData(string machineId, double temp, double humidity, double vib)
    {
        if (_activeService == _manualService)
        {
            _manualService.InjectData(machineId, temp, humidity, vib);
            _logger.LogInformation("수동 데이터 입력 완료. 장비: {MachineId}, 온도: {Temp}℃", machineId, temp);
        }
        else
        {
            _logger.LogWarning("현재 수동 입력 모드가 아니므로 데이터 주입이 무시되었습니다.");
        }
    }
}
