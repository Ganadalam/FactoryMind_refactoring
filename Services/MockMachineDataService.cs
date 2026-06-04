using FactoryMind.Models;

namespace FactoryMind.Services;

/// <summary>
/// 실제 MQTT/DB 없이 난수로 더미 데이터를 생성하는 Mock 구현체.
/// 장비별 기준 온도 + 작은 노이즈로 현실적인 분포를 생성합니다.
/// 위험(IsAlert) 발생 확률: 평균 약 5~8% (실제 공장 수준).
/// </summary>
public sealed class MockMachineDataService : IMachineDataService
{
    private static readonly string[] MachineIds   = ["M-001", "M-002", "M-003", "M-004", "M-005"];
    private static readonly string[] MachineNames = ["압출기 #1", "사출기 #2", "컨베이어 #3", "용접기 #4", "CNC #5"];

    // 장비별 기준 온도 (정상 운전 시 평균 온도) - 용접기·압출기는 더 뜨거움
    private static readonly double[] BaseTempC    = [62.0, 55.0, 42.0, 68.0, 50.0];
    private static readonly double[] BaseHumidity = [55.0, 60.0, 48.0, 40.0, 52.0];
    private static readonly double[] BaseVibration= [1.2, 0.8, 2.1, 1.5, 0.6];

    private readonly Random _rng = new();

    private readonly Dictionary<string, Queue<double>> _tempHistory =
        MachineIds.ToDictionary(id => id, _ => new Queue<double>());

    private readonly List<MachineData> _current = MachineIds
        .Select((id, i) => new MachineData
        {
            MachineId       = id,
            MachineName     = MachineNames[i],
            AlertThreshold  = SettingsManager.Current.AlertTemperature,
        })
        .ToList();

    public IReadOnlyList<MachineData> GetLatestData()
    {
        for (int i = 0; i < _current.Count; i++)
        {
            var m = _current[i];
            // ★ 장비별 개별 임계값 적용 (없으면 전역값)
            m.AlertThreshold = SettingsManager.Current.GetThreshold(m.MachineId);

            // 정규분포 유사: Box-Muller 변환 (표준편차 4℃)
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = 1.0 - _rng.NextDouble();
            double normal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);

            double spike = _rng.NextDouble() < 0.06 ? _rng.NextDouble() * 18 : 0;
            m.Temperature = Math.Round(Math.Clamp(BaseTempC[i] + normal * 4.0 + spike, 20.0, 100.0), 1);

            double hn = Math.Sqrt(-2.0 * Math.Log(1.0 - _rng.NextDouble()))
                      * Math.Cos(2.0 * Math.PI * _rng.NextDouble());
            m.Humidity  = Math.Round(Math.Clamp(BaseHumidity[i] + hn * 5.0, 10.0, 99.0), 1);

            double vspike = _rng.NextDouble() < 0.04 ? _rng.NextDouble() * 2.5 : 0;
            m.Vibration = Math.Round(Math.Clamp(BaseVibration[i] + (_rng.NextDouble() - 0.5) * 0.6 + vspike, 0.0, 8.0), 2);

            m.Status    = m.IsAlert ? "위험" : "정상";
            m.Timestamp = DateTime.Now;

            var q = _tempHistory[m.MachineId];
            q.Enqueue(m.Temperature);
            if (q.Count > 120) q.Dequeue();
        }
        return _current.AsReadOnly();
    }

    public IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30)
    {
        if (!_tempHistory.TryGetValue(machineId, out var q)) return [];
        return q.TakeLast(count).ToList().AsReadOnly();
    }

    public event EventHandler? DataReceived;
    private System.Timers.Timer? _timer;

    public void Start()
    {
        if (_timer == null)
        {
            int intervalMs = SettingsManager.Current.RefreshIntervalSeconds * 1000;
            _timer = new System.Timers.Timer(Math.Max(intervalMs, 1000));
            _timer.Elapsed += (s, e) => DataReceived?.Invoke(this, EventArgs.Empty);
        }
        _timer.Start();
    }

    public void Stop() => _timer?.Stop();

    /// <summary>
    /// 새로고침 주기 설정 저장 후 타이머 구간 즉시 반영.
    /// FormSettings 저장 시 호출됩니다.
    /// </summary>
    public void UpdateInterval()
    {
        if (_timer == null) return;
        bool wasRunning = _timer.Enabled;
        _timer.Stop();
        int intervalMs = SettingsManager.Current.RefreshIntervalSeconds * 1000;
        _timer.Interval = Math.Max(intervalMs, 1000);
        if (wasRunning) _timer.Start();
    }

    public void SendCommand(string machineId, string command)
    {
        // Mock은 무시
    }
}
