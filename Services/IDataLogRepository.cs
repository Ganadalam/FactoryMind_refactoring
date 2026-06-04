using FactoryMind.Models;

namespace FactoryMind.Services;

/// <summary>
/// 머신 데이터 로그 저장/조회 인터페이스.
/// SQLiteDataLogRepository가 기본 구현체이며,
/// 추후 PostgreSQL / InfluxDB 등 교체 시 이 인터페이스만 재구현합니다.
/// </summary>
public interface IDataLogRepository : IDisposable
{
    /// <summary>DB 스키마를 초기화합니다 (앱 시작 시 1회 호출).</summary>
    Task InitializeAsync();

    /// <summary>MachineData 스냅샷 목록을 일괄 INSERT합니다.</summary>
    Task SaveBatchAsync(IReadOnlyList<MachineData> records);

    /// <summary>
    /// 조건부 페이징 조회.
    /// </summary>
    /// <param name="filter">검색 조건 (null이면 전체)</param>
    Task<(IReadOnlyList<MachineLogEntry> Rows, int TotalCount)> QueryAsync(LogQueryFilter filter);

    /// <summary>지정 일수보다 오래된 레코드를 삭제합니다.</summary>
    Task PurgeOldRecordsAsync(int keepDays = 7);

    /// <summary>사용자 인증</summary>
    Task<User?> AuthenticateAsync(string username, string password);

    /// <summary>DB 파일 경로</summary>
    string DatabasePath { get; }
}

/// <summary>로그 조회 필터</summary>
public sealed record LogQueryFilter
{
    public string?   MachineId    { get; init; }
    public DateTime? From         { get; init; }
    public DateTime? To           { get; init; }
    public bool?     AlertOnly    { get; init; }
    public int       PageIndex    { get; init; } = 0;
    public int       PageSize     { get; init; } = 200;
    public string    OrderBy      { get; init; } = "Timestamp DESC";
}

/// <summary>DB에서 읽어온 로그 행</summary>
public sealed class MachineLogEntry
{
    public long     Id          { get; set; }
    public string   MachineId   { get; set; } = "";
    public string   MachineName { get; set; } = "";
    public double   Temperature { get; set; }
    public double   Humidity    { get; set; }
    public double   Vibration   { get; set; }
    public string   Status      { get; set; } = "";
    public DateTime Timestamp   { get; set; }
    /// <summary>
    /// 장비별 임계값을 고려한 알림 여부.
    /// SettingsManager.Current.GetThreshold(MachineId)를 통해 장비별 설정값 우선 사용.
    /// </summary>
    public bool IsAlert =>
        Temperature > FactoryMind.Services.SettingsManager.Current.GetThreshold(MachineId);
}
