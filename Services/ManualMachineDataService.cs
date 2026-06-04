using FactoryMind.Models;

namespace FactoryMind.Services;

/// <summary>
/// 사용자가 수동으로 입력한 데이터를 수신하여 시스템에 반영하는 서비스.
/// </summary>
public sealed class ManualMachineDataService : IMachineDataService
{
    public event EventHandler? DataReceived;

    private static readonly string[] MachineIds   = ["M-001", "M-002", "M-003", "M-004", "M-005"];
    private static readonly string[] MachineNames = ["압출기 #1", "사출기 #2", "컨베이어 #3", "용접기 #4", "CNC #5"];

    private readonly Dictionary<string, Queue<double>> _tempHistory =
        MachineIds.ToDictionary(id => id, _ => new Queue<double>());

    private readonly List<MachineData> _current = MachineIds
        .Select((id, i) => new MachineData {
            MachineId = id,
            MachineName = MachineNames[i],
            Temperature = 25.0,
            AlertThreshold = SettingsManager.Current.AlertTemperature,
            Humidity = 50.0,
            Vibration = 0.5,
            Status = "정상",
            Timestamp = DateTime.Now
        })
        .ToList();

    public IReadOnlyList<MachineData> GetLatestData() => _current.AsReadOnly();

    public IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30)
    {
        if (!_tempHistory.TryGetValue(machineId, out var q)) return [];
        return q.TakeLast(count).ToList().AsReadOnly();
    }

    public void Start()
    {
        // 초기 데이터를 한번 전송하여 UI를 그립니다.
        DataReceived?.Invoke(this, EventArgs.Empty);
    }

    public void Stop() { }

    public void SendCommand(string machineId, string command)
    {
        // 수동 모드에서는 무시
    }

    /// <summary>
    /// 외부 UI에서 수동으로 데이터를 주입할 때 호출
    /// </summary>
    public void InjectData(string machineId, double temp, double humidity, double vib)
    {
        var target = _current.FirstOrDefault(m => m.MachineId == machineId);
        if (target != null)
        {
            target.Temperature = temp;
            target.Humidity = humidity;
            target.Vibration = vib;
            target.Status = target.IsAlert ? "위험" : "정상";
            target.Timestamp = DateTime.Now;

            var q = _tempHistory[target.MachineId];
            q.Enqueue(target.Temperature);
            if (q.Count > 120) q.Dequeue();

            DataReceived?.Invoke(this, EventArgs.Empty);
        }
    }
}
