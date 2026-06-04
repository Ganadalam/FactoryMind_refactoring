namespace FactoryMind.Models;

public sealed class AppSettings
{
    public int    TcpPort                  { get; set; } = 5000;
    public double AlertTemperature         { get; set; } = 70.0;
    public int    KeepLogsDays             { get; set; } = 7;
    public int    RefreshIntervalSeconds   { get; set; } = 3;
    public string DataSourceMode           { get; set; } = "Mock";
    public string MqttBroker              { get; set; } = "broker.hivemq.com";
    public string MqttTopicPrefix         { get; set; } = "factorymind";

    /// <summary>
    /// 장비별 개별 온도 임계값.
    /// 키: MachineId ("M-001" … "M-005"), 값: 임계온도(℃).
    /// 해당 장비 키가 없으면 <see cref="AlertTemperature"/> 전역값 사용.
    /// </summary>
    public Dictionary<string, double> MachineThresholds { get; set; } = new();

    /// <summary>특정 장비의 실효 임계값을 반환합니다.</summary>
    public double GetThreshold(string machineId) =>
        MachineThresholds.TryGetValue(machineId, out double val) ? val : AlertTemperature;
}
