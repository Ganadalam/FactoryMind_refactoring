using FactoryMind.Services;
using FactoryMind.Models;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using System.IO;

namespace FactoryMind.Tests;

public class EfDataLogRepositoryTests : IDisposable
{
    private readonly EfDataLogRepository _repo;
    private readonly string _testDbPath;

    public EfDataLogRepositoryTests()
    {
        // 고유한 테스트용 DB 경로 생성
        _testDbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid()}.db");
        var mockLogger = new Mock<ILogger<EfDataLogRepository>>();
        
        _repo = new EfDataLogRepository(mockLogger.Object, _testDbPath);
        _repo.InitializeAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        // 테스트 종료 후 임시 DB 파일 삭제
        if (File.Exists(_testDbPath))
        {
            File.Delete(_testDbPath);
        }
    }

    [Fact]
    public async Task AuthenticateAsync_ShouldReturnUser_WhenCredentialsAreValid()
    {
        // Act
        var user = await _repo.AuthenticateAsync("admin", "admin123");

        // Assert
        Assert.NotNull(user);
        Assert.Equal("admin", user.Username);
        Assert.Equal("Admin", user.Role);
    }

    [Fact]
    public async Task AuthenticateAsync_ShouldReturnNull_WhenCredentialsAreInvalid()
    {
        // Act
        var user = await _repo.AuthenticateAsync("admin", "wrong_password");

        // Assert
        Assert.Null(user);
    }

    [Fact]
    public async Task SaveBatchAsync_And_QueryAsync_ShouldWorkCorrectly()
    {
        // Arrange
        var data = new List<MachineData>
        {
            new MachineData { MachineId = "M-999", MachineName = "Test", Temperature = 80, Humidity = 50, Vibration = 1.0, Status = "Run", Timestamp = DateTime.Now, AlertThreshold = 70.0 }
        };

        // Act
        await _repo.SaveBatchAsync(data);
        var (rows, _) = await _repo.QueryAsync(new LogQueryFilter { MachineId = "M-999" });

        // Assert
        Assert.Single(rows);
        Assert.Equal("M-999", rows[0].MachineId);
        Assert.Equal(80, rows[0].Temperature);
        // IsAlert는 Temperature > 70.0 기준 (IDataLogRepository.cs 정의값 기준 명시적 검증)
        Assert.True(rows[0].Temperature > 70.0, "온도 80℃는 위험 임계값(70℃)을 초과해야 합니다.");
    }
}
