using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using FactoryMind.Models;
using BC = BCrypt.Net.BCrypt;

namespace FactoryMind.Services;

/// <summary>
/// Microsoft.Data.Sqlite 기반 로그 저장소.
///
/// 설계 원칙:
///  - WAL(Write-Ahead Logging) 모드: 읽기와 쓰기 동시 허용
///  - 배치 INSERT + 트랜잭션: 1초마다 5건씩 쌓아도 성능 부하 없음
///  - 파라미터 바인딩: SQL Injection 원천 차단
///  - Connection 풀링: SqliteConnection 재사용 (싱글톤 수명)
///  - async/await: UI 스레드 블로킹 없는 비동기 I/O
/// </summary>
public sealed class SQLiteDataLogRepository : IDataLogRepository
{
    private readonly SqliteConnection _conn;
    private readonly ILogger<SQLiteDataLogRepository> _logger;

    public string DatabasePath { get; }

    public SQLiteDataLogRepository(ILogger<SQLiteDataLogRepository> logger, string? dbPath = null)
    {
        _logger = logger;
        // 기본 경로: 실행 파일 옆에 factory_log.db
        DatabasePath = dbPath
            ?? Path.Combine(
                AppContext.BaseDirectory,
                "factory_log.db");

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode       = SqliteOpenMode.ReadWriteCreate,
            Cache      = SqliteCacheMode.Shared,
        };
        _conn = new SqliteConnection(builder.ToString());
    }

    // ════════════════════════════════════════════════════════════════
    //  초기화
    // ════════════════════════════════════════════════════════════════
    public async Task InitializeAsync()
    {
        await _conn.OpenAsync();

        // WAL 모드 활성화 → 읽기/쓰기 동시성 향상
        await ExecuteNonQueryAsync("PRAGMA journal_mode=WAL;");
        await ExecuteNonQueryAsync("PRAGMA synchronous=NORMAL;");
        await ExecuteNonQueryAsync("PRAGMA foreign_keys=ON;");

        // 메인 로그 테이블
        await ExecuteNonQueryAsync("""
            CREATE TABLE IF NOT EXISTS MachineLog (
                Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                MachineId   TEXT    NOT NULL,
                MachineName TEXT    NOT NULL,
                Temperature REAL    NOT NULL,
                Humidity    REAL    NOT NULL,
                Vibration   REAL    NOT NULL,
                Status      TEXT    NOT NULL,
                IsAlert     INTEGER NOT NULL DEFAULT 0,
                Timestamp   TEXT    NOT NULL
            );
            """);

        // 자주 쓰이는 검색 컬럼 인덱스
        await ExecuteNonQueryAsync("""
            CREATE INDEX IF NOT EXISTS idx_log_machine    ON MachineLog(MachineId);
            CREATE INDEX IF NOT EXISTS idx_log_timestamp  ON MachineLog(Timestamp);
            CREATE INDEX IF NOT EXISTS idx_log_alert      ON MachineLog(IsAlert);
            """);

        // Users 테이블 생성 및 기본 계정 삽입
        await ExecuteNonQueryAsync("""
            CREATE TABLE IF NOT EXISTS Users (
                Id          TEXT    PRIMARY KEY,
                Username    TEXT    UNIQUE NOT NULL,
                Password    TEXT    NOT NULL,
                Role        TEXT    NOT NULL
            );
            """);

        // 기본 계정 삽입 (비밀번호 해싱)
        var adminHash = BC.HashPassword("admin123");
        var userHash = BC.HashPassword("user123");
        await ExecuteNonQueryAsync("""
            INSERT OR IGNORE INTO Users (Id, Username, Password, Role) VALUES 
            ('U001', 'admin', @adminHash, 'Admin'),
            ('U002', 'user', @userHash, 'User');
            """,
            new Dictionary<string, object>
            {
                { "@adminHash", adminHash },
                { "@userHash", userHash }
            });

        _logger.LogInformation("SQLite Database 초기화 완료 (Path: {Path})", DatabasePath);
    }

    // ════════════════════════════════════════════════════════════════
    //  배치 저장
    // ════════════════════════════════════════════════════════════════
    public async Task SaveBatchAsync(IReadOnlyList<MachineData> records)
    {
        if (records.Count == 0) return;

        // 단일 트랜잭션으로 묶어 디스크 I/O 최소화
        await using var tx  = await _conn.BeginTransactionAsync();
        await using var cmd = _conn.CreateCommand();

        cmd.Transaction = (SqliteTransaction)tx;
        cmd.CommandText = """
            INSERT INTO MachineLog
                (MachineId, MachineName, Temperature, Humidity, Vibration, Status, IsAlert, Timestamp)
            VALUES
                ($mid, $name, $temp, $hum, $vib, $status, $alert, $ts);
            """;

        // 파라미터 객체 재사용 (매 루프마다 Add 하지 않음)
        var pMid    = cmd.Parameters.Add("$mid",    SqliteType.Text);
        var pName   = cmd.Parameters.Add("$name",   SqliteType.Text);
        var pTemp   = cmd.Parameters.Add("$temp",   SqliteType.Real);
        var pHum    = cmd.Parameters.Add("$hum",    SqliteType.Real);
        var pVib    = cmd.Parameters.Add("$vib",    SqliteType.Real);
        var pStatus = cmd.Parameters.Add("$status", SqliteType.Text);
        var pAlert  = cmd.Parameters.Add("$alert",  SqliteType.Integer);
        var pTs     = cmd.Parameters.Add("$ts",     SqliteType.Text);

        foreach (var r in records)
        {
            pMid.Value    = r.MachineId;
            pName.Value   = r.MachineName;
            pTemp.Value   = r.Temperature;
            pHum.Value    = r.Humidity;
            pVib.Value    = r.Vibration;
            pStatus.Value = r.Status;
            pAlert.Value  = r.IsAlert ? 1 : 0;
            pTs.Value     = r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff");

            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    // ════════════════════════════════════════════════════════════════
    //  조건부 페이징 조회
    // ════════════════════════════════════════════════════════════════
    public async Task<(IReadOnlyList<MachineLogEntry> Rows, int TotalCount)> QueryAsync(
        LogQueryFilter filter)
    {
        // ── WHERE 절 동적 구성 ──────────────────────────────────────
        var conditions = new List<string>();
        var cmd        = _conn.CreateCommand();

        if (!string.IsNullOrEmpty(filter.MachineId))
        {
            conditions.Add("MachineId = $mid");
            cmd.Parameters.AddWithValue("$mid", filter.MachineId);
        }
        if (filter.From.HasValue)
        {
            conditions.Add("Timestamp >= $from");
            cmd.Parameters.AddWithValue("$from",
                filter.From.Value.ToString("yyyy-MM-dd HH:mm:ss"));
        }
        if (filter.To.HasValue)
        {
            conditions.Add("Timestamp <= $to");
            cmd.Parameters.AddWithValue("$to",
                filter.To.Value.ToString("yyyy-MM-dd HH:mm:ss"));
        }
        if (filter.AlertOnly == true)
        {
            // DB 컬럼 IsAlert는 저장 시점의 장비별 임계값 기준으로 기록된 값.
            // 장비별 임계값이 변경되었을 때도 올바르게 필터링되도록
            // 전역 기본 임계값 기준의 온도 조건과 OR로 보정.
            // 최종 IsAlert 판정은 MachineLogEntry.IsAlert 속성이 담당.
            double globalThreshold = FactoryMind.Services.SettingsManager.Current.AlertTemperature;
            conditions.Add($"(IsAlert = 1 OR Temperature > {globalThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
        }

        string where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : "";

        // ── COUNT 쿼리 ──────────────────────────────────────────────
        cmd.CommandText = $"SELECT COUNT(*) FROM MachineLog {where};";
        int total = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);

        // ── 데이터 쿼리 (페이징) ─────────────────────────────────────
        // ORDER BY 화이트리스트 검증 (SQL Injection 방지) – 모든 정렬 가능 컬럼 포함
        string safeOrder = filter.OrderBy switch
        {
            "Id ASC"           => "Id ASC",
            "Id DESC"          => "Id DESC",
            "MachineId ASC"    => "MachineId ASC",
            "MachineId DESC"   => "MachineId DESC",
            "Temperature ASC"  => "Temperature ASC",
            "Temperature DESC" => "Temperature DESC",
            "Humidity ASC"     => "Humidity ASC",
            "Humidity DESC"    => "Humidity DESC",
            "Vibration ASC"    => "Vibration ASC",
            "Vibration DESC"   => "Vibration DESC",
            "Timestamp ASC"    => "Timestamp ASC",
            _                  => "Timestamp DESC",   // "Timestamp DESC" 포함 기본값
        };

        cmd.CommandText = $"""
            SELECT Id, MachineId, MachineName, Temperature, Humidity,
                   Vibration, Status, IsAlert, Timestamp
            FROM   MachineLog
            {where}
            ORDER  BY {safeOrder}
            LIMIT  $limit OFFSET $offset;
            """;
        cmd.Parameters.AddWithValue("$limit",  filter.PageSize);
        cmd.Parameters.AddWithValue("$offset", filter.PageIndex * filter.PageSize);

        var rows = new List<MachineLogEntry>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new MachineLogEntry
            {
                Id          = reader.GetInt64(0),
                MachineId   = reader.GetString(1),
                MachineName = reader.GetString(2),
                Temperature = reader.GetDouble(3),
                Humidity    = reader.GetDouble(4),
                Vibration   = reader.GetDouble(5),
                Status      = reader.GetString(6),
                // IsAlert: 계산 프로퍼티이므로 컬럼 7은 무시
                Timestamp   = DateTime.Parse(reader.GetString(8)),
            });
        }

        return (rows.AsReadOnly(), total);
    }

    // ════════════════════════════════════════════════════════════════
    //  오래된 데이터 정리 (자동 보존 정책)
    // ════════════════════════════════════════════════════════════════
    public async Task PurgeOldRecordsAsync(int keepDays = 7)
    {
        var cutoff = DateTime.Now.AddDays(-keepDays).ToString("yyyy-MM-dd HH:mm:ss");
        await using var cmd = _conn.CreateCommand();
        cmd.CommandText = "DELETE FROM MachineLog WHERE Timestamp < $cutoff;";
        cmd.Parameters.AddWithValue("$cutoff", cutoff);
        int deleted = await cmd.ExecuteNonQueryAsync();
        
        _logger.LogInformation("오래된 로그 정리 완료. {Deleted}건 삭제 (기준: {Cutoff})", deleted, cutoff);
    }

    // ════════════════════════════════════════════════════════════════
    //  사용자 인증
    // ════════════════════════════════════════════════════════════════
    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        await using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Username, Password, Role FROM Users WHERE Username = $user LIMIT 1;";
        cmd.Parameters.AddWithValue("$user", username);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            var storedHash = reader.GetString(2);
            if (BC.Verify(password, storedHash))
            {
                return new User
                {
                    Id = reader.GetString(0),
                    Username = reader.GetString(1),
                    Password = storedHash,
                    Role = reader.GetString(3)
                };
            }
        }
        return null;
    }

    // ════════════════════════════════════════════════════════════════
    //  유틸
    // ════════════════════════════════════════════════════════════════
    private async Task ExecuteNonQueryAsync(string sql)
    {
        await using var cmd = _conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task ExecuteNonQueryAsync(string sql, Dictionary<string, object> parameters)
    {
        await using var cmd = _conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var param in parameters)
        {
            cmd.Parameters.AddWithValue(param.Key, param.Value);
        }
        await cmd.ExecuteNonQueryAsync();
    }

    public void Dispose()
    {
        _conn.Close();
        _conn.Dispose();
    }
}
