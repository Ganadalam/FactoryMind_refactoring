using FactoryMind.Models;

namespace FactoryMind.Services;

/// <summary>
/// 머신 데이터 공급 인터페이스.
/// Mock → SQLite → MQTT(TCP) 순으로 구현체만 교체하면 됩니다.
/// </summary>
public interface IMachineDataService
{
    event EventHandler? DataReceived;

    /// <summary>현재 스냅샷 반환 (호출마다 갱신)</summary>
    IReadOnlyList<MachineData> GetLatestData();

    /// <summary>히스토리 차트용 온도 시계열 (최근 N개)</summary>
    IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30);

    void Start();
    void Stop();

    /// <summary>특정 장비로 양방향 제어 명령 송신 (TCP용)</summary>
    void SendCommand(string machineId, string command);
}
