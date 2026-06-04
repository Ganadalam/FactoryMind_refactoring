using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using FactoryMind.Models;

namespace FactoryMind.Services;

/// <summary>
/// TCP/IP 소켓을 통해 외부에서 머신 데이터를 수신하는 구현체.
/// JSON 형태의 데이터를 5000번 포트로 수신 시 대시보드 이벤트를 발생시킵니다.
/// </summary>
public sealed class TcpMachineDataService : IMachineDataService
{
    public event EventHandler? DataReceived;

    private static readonly string[] MachineIds   = ["M-001", "M-002", "M-003", "M-004", "M-005"];
    private static readonly string[] MachineNames = ["압출기 #1", "사출기 #2", "컨베이어 #3", "용접기 #4", "CNC #5"];

    private TcpListener? _listener;
    private bool _isRunning;
    private readonly ILogger<TcpMachineDataService> _logger;

    public TcpMachineDataService(ILogger<TcpMachineDataService> logger)
    {
        _logger = logger;
    }

    // 장비별 송신 스트림 관리
    private readonly ConcurrentDictionary<string, StreamWriter> _writers = new();

    // 머신별 히스토리 (lock으로 보호)
    private readonly Dictionary<string, Queue<double>> _tempHistory =
        MachineIds.ToDictionary(id => id, _ => new Queue<double>());

    // 현재 상태 리스트 (lock으로 보호)
    private readonly List<MachineData> _current = MachineIds
        .Select((id, i) => new MachineData {
            MachineId = id,
            MachineName = MachineNames[i],
            Timestamp = DateTime.Now,
            AlertThreshold = SettingsManager.Current.AlertTemperature
        })
        .ToList();

    private readonly object _dataLock = new();

    public IReadOnlyList<MachineData> GetLatestData()
    {
        lock (_dataLock) { return _current.ToList().AsReadOnly(); }
    }

    public IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30)
    {
        lock (_dataLock)
        {
            if (!_tempHistory.TryGetValue(machineId, out var q)) return [];
            return q.TakeLast(count).ToList().AsReadOnly();
        }
    }

    public void Start()
    {
        _isRunning = true;
        int port = SettingsManager.Current.TcpPort;
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        Task.Run(AcceptClientsAsync);
    }

    private async Task AcceptClientsAsync()
    {
        while (_isRunning)
        {
            try
            {
                var client = await _listener!.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleClientAsync(client));
            }
            catch
            {
                // listener stopped
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        var remoteEndpoint = client.Client.RemoteEndPoint?.ToString() ?? "Unknown";
        _logger.LogInformation("새로운 클라이언트 접속: {Endpoint}", remoteEndpoint);

        using (client)
        using (var stream = client.GetStream())
        using (var reader = new StreamReader(stream))
        {
            while (_isRunning && client.Connected)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;

                try
                {
                    var data = JsonSerializer.Deserialize<MachineData>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (data != null && !string.IsNullOrEmpty(data.MachineId))
                    {
                        lock (_dataLock)
                        {
                            var target = _current.FirstOrDefault(m => m.MachineId == data.MachineId);
                            if (target != null)
                            {
                                // 송신 스트림 등록
                                _writers[target.MachineId] = new StreamWriter(stream) { AutoFlush = true };

                                target.Temperature = data.Temperature;
                                target.Humidity    = data.Humidity;
                                target.Vibration   = data.Vibration;
                                target.Status      = target.IsAlert ? "위험" : "정상";
                                target.Timestamp   = DateTime.Now;

                                var q = _tempHistory[target.MachineId];
                                q.Enqueue(target.Temperature);
                                if (q.Count > 120) q.Dequeue();
                            }
                        }
                        DataReceived?.Invoke(this, EventArgs.Empty);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "클라이언트[{Endpoint}]로부터 수신한 JSON 파싱 실패. Line: {Line}", remoteEndpoint, line);
                }
            }
        }
        
        _logger.LogInformation("클라이언트 접속 해제: {Endpoint}", remoteEndpoint);
    }

    public void SendCommand(string machineId, string command)
    {
        if (_writers.TryGetValue(machineId, out var writer))
        {
            try
            {
                writer.WriteLine($"CMD:{command}");
                _logger.LogInformation("명령 송신 성공 -> {MachineId}: {Command}", machineId, command);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "명령 송신 실패 -> {MachineId}", machineId);
                _writers.TryRemove(machineId, out _);
            }
        }
        else
        {
            _logger.LogWarning("명령 송신 대상 장비({MachineId})의 활성 연결을 찾을 수 없습니다.", machineId);
        }
    }

    public void Stop()
    {
        _isRunning = false;
        _listener?.Stop();
        foreach (var w in _writers.Values) w.Dispose();
        _writers.Clear();
    }
}
