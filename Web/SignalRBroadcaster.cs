using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using FactoryMind.Services;

namespace FactoryMind.Web;

/// <summary>
/// 백그라운드 서비스: IMachineDataService로부터 데이터를 수신해
/// SignalR DashboardHub를 통해 웹 클라이언트에 브로드캐스트합니다.
/// </summary>
public sealed class SignalRBroadcaster : BackgroundService
{
    private readonly IHubContext<DashboardHub> _hub;
    private readonly IMachineDataService _dataService;
    private readonly ILogger<SignalRBroadcaster> _logger;

    public SignalRBroadcaster(
        IHubContext<DashboardHub> hub,
        IMachineDataService dataService,
        ILogger<SignalRBroadcaster> logger)
    {
        _hub = hub;
        _dataService = dataService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SignalR 브로드캐스터 시작");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var data = _dataService.GetLatestData();
                if (data.Count > 0)
                {
                    var payload = data.Select(m => new
                    {
                        m.MachineId,
                        m.MachineName,
                        m.Temperature,
                        m.Humidity,
                        m.Vibration,
                        m.Status,
                        m.IsAlert,
                        Timestamp = m.Timestamp.ToString("HH:mm:ss"),
                    });

                    await _hub.Clients.All.SendAsync("ReceiveData", payload, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 브로드캐스트 오류");
            }

            await Task.Delay(1000, stoppingToken);
        }

        _logger.LogInformation("SignalR 브로드캐스터 종료");
    }
}
