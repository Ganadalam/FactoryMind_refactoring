using MQTTnet;
using MQTTnet.Client;
using System.Text.Json;
using FactoryMind.Models;
using Microsoft.Extensions.Logging;

namespace FactoryMind.Services;

public sealed class MqttMachineDataService : IMachineDataService, IDisposable
{
    public event EventHandler? DataReceived;

    private static readonly string[] MachineIds = ["M-001", "M-002", "M-003", "M-004", "M-005"];
    private static readonly string[] MachineNames = ["압출기 #1", "사출기 #2", "컨베이어 #3", "용접기 #4", "CNC #5"];

    private readonly IMqttClient _mqttClient;
    private readonly ILogger<MqttMachineDataService> _logger;

    private readonly Dictionary<string, Queue<double>> _tempHistory =
        MachineIds.ToDictionary(id => id, _ => new Queue<double>());

    private readonly List<MachineData> _current = MachineIds
        .Select((id, i) => new MachineData {
            MachineId = id,
            MachineName = MachineNames[i],
            Timestamp = DateTime.Now,
            AlertThreshold = SettingsManager.Current.AlertTemperature
        })
        .ToList();

    private bool _isIntentionalStop;

    public MqttMachineDataService(ILogger<MqttMachineDataService> logger)
    {
        _logger = logger;
        var factory = new MqttFactory();
        _mqttClient = factory.CreateMqttClient();
        
        _mqttClient.ApplicationMessageReceivedAsync += OnApplicationMessageReceivedAsync;
        _mqttClient.DisconnectedAsync += OnDisconnectedAsync;
    }

    public IReadOnlyList<MachineData> GetLatestData() => _current.AsReadOnly();

    public IReadOnlyList<double> GetTemperatureHistory(string machineId, int count = 30)
    {
        if (!_tempHistory.TryGetValue(machineId, out var q)) return [];
        return q.TakeLast(count).ToList().AsReadOnly();
    }

    public void Start()
    {
        _isIntentionalStop = false;
        _ = ConnectInternalAsync();
    }

    private async Task ConnectInternalAsync()
    {
        string broker = SettingsManager.Current.MqttBroker;
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(broker)
            .WithClientId($"FactoryMind_Dashboard_{Guid.NewGuid()}")
            .Build();

        try
        {
            await _mqttClient.ConnectAsync(options, CancellationToken.None);
            _logger.LogInformation("MQTT 브로커에 연결되었습니다: {Broker}", broker);

            string prefix = SettingsManager.Current.MqttTopicPrefix;
            string topicFilter = $"{prefix}/+/telemetry";

            var subscribeOptions = new MqttFactory().CreateSubscribeOptionsBuilder()
                .WithTopicFilter(f => { f.WithTopic(topicFilter); })
                .Build();

            await _mqttClient.SubscribeAsync(subscribeOptions, CancellationToken.None);
            _logger.LogInformation("MQTT 토픽을 구독합니다: {TopicFilter}", topicFilter);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 브로커 연결 또는 구독 실패");
        }
    }

    private Task OnApplicationMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        string payload = e.ApplicationMessage.ConvertPayloadToString();
        
        try
        {
            var data = JsonSerializer.Deserialize<MachineData>(payload, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (data != null && !string.IsNullOrEmpty(data.MachineId))
            {
                var target = _current.FirstOrDefault(m => m.MachineId == data.MachineId);
                if (target != null)
                {
                    target.Temperature = data.Temperature;
                    target.Humidity = data.Humidity;
                    target.Vibration = data.Vibration;
                    target.Status = target.IsAlert ? "위험" : "정상";
                    target.Timestamp = DateTime.Now;

                    var q = _tempHistory[target.MachineId];
                    q.Enqueue(target.Temperature);
                    if (q.Count > 120) q.Dequeue();

                    DataReceived?.Invoke(this, EventArgs.Empty);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "MQTT 메시지 파싱 실패. Payload: {Payload}", payload);
        }

        return Task.CompletedTask;
    }

    private async Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        if (_isIntentionalStop) return;

        _logger.LogWarning("MQTT 브로커와의 연결이 끊어졌습니다. 5초 후 재연결 시도...");
        await Task.Delay(TimeSpan.FromSeconds(5));
        
        if (!_mqttClient.IsConnected && !_isIntentionalStop)
        {
            Start(); // Try to reconnect
        }
    }

    public void SendCommand(string machineId, string command)
    {
        if (!_mqttClient.IsConnected) return;

        string prefix = SettingsManager.Current.MqttTopicPrefix;
        string topic = $"{prefix}/{machineId}/command";

        var msg = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(command)
            .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        _ = SendCommandInternalAsync(msg, topic, command);
    }

    private async Task SendCommandInternalAsync(MqttApplicationMessage msg, string topic, string command)
    {
        try
        {
            await _mqttClient.PublishAsync(msg, CancellationToken.None);
            _logger.LogInformation("MQTT 명령 송신 성공 -> {Topic}: {Command}", topic, command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 명령 송신 실패 -> {Topic}", topic);
        }
    }

    public void Stop()
    {
        _isIntentionalStop = true;
        if (_mqttClient.IsConnected)
        {
            _mqttClient.DisconnectAsync().GetAwaiter().GetResult();
        }
    }

    public void Dispose()
    {
        _mqttClient?.Dispose();
    }
}
