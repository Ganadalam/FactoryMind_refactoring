using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using FactoryMind.Models;
using FactoryMind.Data;
using BC = BCrypt.Net.BCrypt;

namespace FactoryMind.Services;

public sealed class EfDataLogRepository : IDataLogRepository
{
    private readonly ILogger<EfDataLogRepository> _logger;
    public string DatabasePath { get; }

    public EfDataLogRepository(ILogger<EfDataLogRepository> logger, string? dbPath = null)
    {
        _logger = logger;
        DatabasePath = dbPath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "factory_log.db");
    }

    public void Dispose()
    {
        // No-op for now
    }

    private AppDbContext CreateContext() => new AppDbContext(DatabasePath);

    public async Task InitializeAsync()
    {
        using var db = CreateContext();
        
        // 데이터베이스가 없으면 생성하고, 스키마를 구성합니다.
        await db.Database.EnsureCreatedAsync();

        // 관리자 계정 초기화
        if (!await db.Users.AnyAsync(u => u.Id == "U001"))
        {
            db.Users.AddRange(
                new User { Id = "U001", Username = "admin", Password = BC.HashPassword("admin123"), Role = "Admin" },
                new User { Id = "U002", Username = "user", Password = BC.HashPassword("user123"), Role = "User" }
            );
            await db.SaveChangesAsync();
        }

        _logger.LogInformation("EF Core Database 초기화 완료 (Path: {Path})", DatabasePath);
    }

    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        using var db = CreateContext();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
        if (user != null && BC.Verify(password, user.Password))
            return user;
        return null;
    }

    public async Task SaveBatchAsync(IReadOnlyList<MachineData> data)
    {
        if (data == null || data.Count == 0) return;

        using var db = CreateContext();
        var entries = data.Select(m => new FactoryMind.Services.MachineLogEntry
        {
            MachineId = m.MachineId,
            MachineName = m.MachineName,
            Temperature = m.Temperature,
            Humidity = m.Humidity,
            Vibration = m.Vibration,
            Status = m.Status,
            Timestamp = m.Timestamp
        });

        await db.MachineLog.AddRangeAsync(entries);
        await db.SaveChangesAsync();
    }

    public async Task<(IReadOnlyList<FactoryMind.Services.MachineLogEntry> Rows, int TotalCount)> QueryAsync(LogQueryFilter filter)
    {
        using var db = CreateContext();
        var query = db.MachineLog.AsNoTracking();

        if (filter.From.HasValue)
        {
            query = query.Where(m => m.Timestamp >= filter.From.Value);
        }
        if (filter.To.HasValue)
        {
            query = query.Where(m => m.Timestamp <= filter.To.Value);
        }
        if (!string.IsNullOrEmpty(filter.MachineId) && filter.MachineId != "ALL")
        {
            query = query.Where(m => m.MachineId == filter.MachineId);
        }

        if (filter.AlertOnly == true)
        {
            double threshold = FactoryMind.Services.SettingsManager.Current.AlertTemperature;
            query = query.Where(m => m.Temperature > threshold);
        }

        // 간단한 페이징 및 정렬
        if (filter.OrderBy == "Timestamp DESC")
        {
            query = query.OrderByDescending(m => m.Timestamp);
        }
        else
        {
            query = query.OrderBy(m => m.Timestamp);
        }

        int totalCount = await query.CountAsync();
        var list = await query.Skip(filter.PageIndex * filter.PageSize).Take(filter.PageSize).ToListAsync();
        
        return (list, totalCount);
    }

    public async Task PurgeOldRecordsAsync(int keepDays = 7)
    {
        using var db = CreateContext();
        var cutoff = DateTime.Now.AddDays(-keepDays);
        
        // EF Core 7+ 벌크 삭제 사용
        int deleted = await db.MachineLog
            .Where(m => m.Timestamp < cutoff)
            .ExecuteDeleteAsync();

        _logger.LogInformation("EF Core 오래된 로그 정리 완료. {Deleted}건 삭제", deleted);
    }
}
