namespace FactoryMind.Models;

/// <summary>
/// 머신 실시간 스냅샷 데이터.
/// MachineId/MachineName은 불변(init), 센서값은 in-place 업데이트를 위해 set 허용.
/// (record의 value-equality는 유지되나, 동일 인스턴스 재사용으로 GC 부하 최소화)
/// </summary>
public sealed record MachineData
{
    public required string MachineId   { get; init; }
    public required string MachineName { get; init; }
    public double   Temperature        { get; set; }
    public double   Humidity           { get; set; }
    public double   Vibration          { get; set; }
    public string   Status             { get; set; } = "정상";
    public DateTime Timestamp          { get; set; } = DateTime.Now;
    public double   AlertThreshold     { get; set;  } = 70.0; // 기본값 (set: 런타임 갱신 허용)
    public bool     IsAlert            => Temperature > AlertThreshold;
}
