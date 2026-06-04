using FactoryMind.Models;
using FactoryMind.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace FactoryMind.Tests;

public class DataServiceBrokerTests
{
    [Fact]
    public void SwitchMode_ShouldChangeActiveServiceAndRouteData()
    {
        // Arrange
        string originalMode = SettingsManager.Current.DataSourceMode;
        SettingsManager.Current.DataSourceMode = "Mock"; // 초기값 세팅

        var tcpService = new TcpMachineDataService(new Mock<ILogger<TcpMachineDataService>>().Object);
        var mockService = new MockMachineDataService();
        var manualService = new ManualMachineDataService();
        var mqttService = new MqttMachineDataService(new Mock<ILogger<MqttMachineDataService>>().Object);
        var brokerLogger = new Mock<ILogger<DataServiceBroker>>().Object;

        var broker = new DataServiceBroker(tcpService, mockService, manualService, mqttService, brokerLogger);

        try
        {
            // Act 1: Switch to Manual
            broker.SwitchMode("Manual");
            
            // Manual 서비스에 데이터 주입
            manualService.InjectData("M-001", 99.9, 50.0, 1.5);
            var data = broker.GetLatestData();

            // Assert 1: 브로커가 Manual 서비스의 데이터를 반환하는지 확인
            var m001 = data.FirstOrDefault(m => m.MachineId == "M-001");
            Assert.NotNull(m001);
            Assert.Equal(99.9, m001.Temperature);

            // Act 2: 이벤트 전달(Wiring) 테스트
            bool eventFired = false;
            broker.DataReceived += (s, e) => eventFired = true;
            
            // 다시 데이터 주입하여 이벤트 발생 유도
            manualService.InjectData("M-002", 80.0, 40.0, 1.0);

            // Assert 2: 브로커를 통해 DataReceived 이벤트가 전파되었는지 확인
            Assert.True(eventFired);
        }
        finally
        {
            // 테스트 후 원래 모드로 복원 (파일 오염 방지)
            SettingsManager.Current.DataSourceMode = originalMode;
            broker.Stop();
        }
    }
}
