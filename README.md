# 🏭 FactoryMind
### Enterprise-grade Smart Factory Dashboard

> **WinForms + Kestrel + SignalR 하이브리드 스마트 공장 관제 시스템**
>
> MES(Manufacturing Execution System)는 공장의 생산 현황을 실시간으로 수집·관제하는 시스템입니다.
> FactoryMind는 그 핵심 기능인 **센서 데이터 수집 · 이상 감지 · 자동 리포팅**을 .NET 8로 직접 구현한 풀스택 프로젝트입니다.
>
> 5대 산업 설비의 온도·습도·진동 데이터를 실시간으로 수집·저장·시각화하고,
> 데스크톱과 웹/모바일 브라우저에서 **동시에** 관제할 수 있는 엔터프라이즈 아키텍처 기반 애플리케이션입니다.

[![.NET](https://img.shields.io/badge/.NET_8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23_12-239120?style=for-the-badge&logo=c-sharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![SignalR](https://img.shields.io/badge/SignalR-0058A9?style=for-the-badge&logo=signal&logoColor=white)](https://dotnet.microsoft.com/apps/aspnet/signalr)
[![MQTT](https://img.shields.io/badge/MQTT-3C5280?style=for-the-badge&logo=mqtt&logoColor=white)](https://mqtt.org/)
[![EF Core](https://img.shields.io/badge/EF_Core_8-388E3C?style=for-the-badge&logo=entityframework&logoColor=white)](https://learn.microsoft.com/ef/core/)
[![xUnit](https://img.shields.io/badge/xUnit-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://xunit.net/)

---

## 📌 프로젝트 개요

| 항목 | 내용 |
|------|------|
| **플랫폼** | Windows 10/11 (WinForms + 내장 웹 서버) |
| **핵심 목표** | 단순 WinForms를 넘어, DI · ORM · 웹 하이브리드가 통합된 엔터프라이즈 아키텍처 구현 |
| **모니터링 장비** | 5대 (압출기 · 사출기 · 컨베이어 · 용접기 · CNC) |
| **데이터 소스** | TCP · MQTT · Mock · 수동 입력 (런타임 전환 가능, 재시작 불필요) |
| **대시보드** | 데스크톱(WinForms) + 웹 브라우저(SignalR) 동시 관제 |

---

## 📸 화면 구성

```text
┌────────────────────────────────────────────────────────────────────────┐
│ ⚡ FactoryMind  │   [ 📊 모니터링 장비: M-002 ▼ ]    🔔 알림 3      │
├────────────┬───────────────────────────────────────────────────────────┤
│            │  [🌡 평균온도] [💧 평균습도] [📳 진동] [🚨 위험]        │
│  사이드     │  ─────────────────────────────────────────────────────── │
│  메뉴       │  M-002 실시간 온도 (℃) — ScottPlot 동적 렌더링         │
│            │  📈 〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️〰️                    │
│  대시보드   │  ─────────────────────────────────────────────────────── │
│  장비 관리  │  장비ID │ 장비명  │ 온도  │ 습도  │ 진동 │ 상태       │
│  알림 센터  │  M-001  │ 압출기  │ 72.3  │ 55.1  │ 2.31 │ 위험🔴     │
│  데이터 추출│  M-002  │ 사출기  │ 45.6  │ 61.2  │ 1.05 │ 정상       │
│ 📄 PDF 생성 │  ...                                                   │
└────────────┴───────────────────────────────────────────────────────────┘
```

> 📷 실제 스크린샷은 `docs/screenshots/` 폴더를 참고하세요.

---

## 🛠 기술 스택

### Core & Framework

| 기술 | 버전 | 역할 |
|------|------|------|
| **C# 12 / .NET 8.0** | 8.0 | `sealed record`, Pattern Matching, Collection Expression `[..]` 등 최신 문법 활용 |
| **WinForms** | .NET 8 | 다크 테마 데스크톱 UI (DoubleBuffered · PerMonitorV2 DPI) |
| **ASP.NET Core (Kestrel)** | 8.0 | WinForms 앱 내부에 임베딩된 경량 웹 서버 (포트 5050) |
| **SignalR** | 8.0 | 서버 → 웹 클라이언트 단방향 브로드캐스트 (현재 구현은 `SignalRBroadcaster`의 1초 폴링 방식) |

### Architecture & Data

| 기술 | 버전 | 역할 |
|------|------|------|
| **Microsoft.Extensions.DependencyInjection** | 8.0 | `WebApplication.CreateBuilder()` 기반 단일 DI 컨테이너 — WinForms와 웹 레이어가 공유 |
| **EF Core (SQLite)** | 8.0 | Code-First + `EnsureCreatedAsync()` 자동 스키마 생성, `ExecuteDeleteAsync()` 벌크 삭제 |
| **MQTTnet** | 4.3.1 | IoT 표준 MQTT 프로토콜 클라이언트 (자동 재연결 · 의도적 종료 구분 플래그) |
| **BCrypt.Net-Next** | 4.0.3 | 비밀번호 단방향 해시 저장 (`BCrypt.HashPassword` / `BCrypt.Verify`) |
| **Serilog** | 3.1 | 파일 + 콘솔 Rolling 비동기 로깅 |

### Visualization & Export

| 기술 | 버전 | 역할 |
|------|------|------|
| **ScottPlot.WinForms** | 5.0.35 | 데스크톱 실시간 스파크라인 차트 (PNG 메모리 변환 후 PDF 삽입에도 활용) |
| **Chart.js** | CDN | 브라우저 실시간 라인 차트 (SignalR 연동) |
| **QuestPDF** | 2026.5.0 | Fluent API 기반 PDF 일일 보고서 자동 생성 (ScottPlot 차트 이미지 포함) |
| **ClosedXML** | 0.102.2 | `.xlsx` 형식 로그 데이터 추출 |

### Testing

| 기술 | 역할 |
|------|------|
| **xUnit + Moq** | 서비스 격리 단위 테스트 (`ILogger` 등 의존성 Mocking, 임시 DB 파일로 EF Core 통합 테스트) |

---

## ✨ 주요 기능 및 설계 포인트

### 🌐 1. 하이브리드 아키텍처 — WinForms 내장 Kestrel 웹 서버

WinForms 앱 안에서 ASP.NET Core 서버를 백그라운드 태스크로 구동합니다.
두 레이어가 **동일한 DI 컨테이너를 공유**하므로 `IMachineDataService` 싱글턴이 단 하나만 생성되어 데스크톱 UI와 브라우저가 항상 같은 데이터를 바라봅니다.

```csharp
// Program.cs — DI 컨테이너 하나로 WinForms + ASP.NET Core 통합
var builder = WebApplication.CreateBuilder();
ConfigureServices(builder.Services);          // WinForms 서비스도 여기에 등록
builder.Services.AddSignalR();
builder.Services.AddHostedService<SignalRBroadcaster>();

var app = builder.Build();
app.UseStaticFiles();
app.MapHub<DashboardHub>("/hub");
_ = app.RunAsync("http://localhost:5050");    // 백그라운드 실행

// WinForms 폼을 동일한 app.Services에서 Resolve → 싱글턴 공유
var sp = app.Services;
while (true)
{
    using var loginForm = sp.GetRequiredService<FormLogin>();
    if (loginForm.ShowDialog() != DialogResult.OK) break;

    using var mainForm = sp.GetRequiredService<FormMain>();
    Application.Run(mainForm);               // 로그아웃 시 루프 복귀

    if (!sp.GetRequiredService<UserContext>().IsLogoutRequested) break;
    sp.GetRequiredService<UserContext>().Reset();
}
```

---

### 🧩 2. 전략/브로커 패턴 — 런타임 데이터 소스 전환

`DataServiceBroker`가 4가지 구현체를 **전략 패턴**으로 관리합니다.
상위 레이어는 `IMachineDataService` 인터페이스만 바라보며, UI 콤보박스 선택 하나로 앱 재시작 없이 소스가 실시간 전환됩니다.
이벤트 전파는 현재 활성 서비스(`_activeService`)에서 발생한 이벤트만 상위로 릴레이하여 비활성 소스의 노이즈를 차단합니다.

```csharp
// DataServiceBroker.cs — 활성 서비스 이벤트만 릴레이
private void OnChildDataReceived(object? sender, EventArgs e)
{
    if (sender == _activeService)         // 활성 소스만 통과
        DataReceived?.Invoke(this, e);
}

public void SwitchMode(string mode)
{
    if (SettingsManager.Current.DataSourceMode == mode) return;  // 중복 전환 방지

    _activeService.Stop();
    SettingsManager.Current.DataSourceMode = mode;
    SettingsManager.Save();
    _activeService = GetServiceFromSettings();
    _activeService.Start();

    DataReceived?.Invoke(this, EventArgs.Empty);   // 전환 즉시 UI 갱신 트리거
}
```

| 모드 | 구현체 | 설명 |
|------|--------|------|
| `Mock` | `MockMachineDataService` | `RefreshIntervalSeconds`(기본 3초, 최소 1초) 타이머로 난수 데이터 자동 생성 |
| `TCP` | `TcpMachineDataService` | 포트 5000에서 JSON 수신, `ConcurrentDictionary`로 다중 클라이언트 관리 |
| `MQTT` | `MqttMachineDataService` | `broker.hivemq.com` 연결, `factorymind/+/telemetry` 구독, 자동 재연결 |
| `Manual` | `ManualMachineDataService` | `InjectData()` 직접 호출, UI 폼에서 수동 입력 |

---

### 📡 3. TCP 양방향 제어

데이터 수신 전용이 아닌 **양방향 제어**를 지원합니다.
그리드 우클릭 → `STOP` / `COOL` 명령을 해당 장비 소켓으로 역전송할 수 있습니다 (Admin 전용). `FormMachineManager`에서는 추가로 `RESET` 명령도 지원합니다.

```csharp
// TcpMachineDataService.cs
public void SendCommand(string machineId, string command)
{
    if (_writers.TryGetValue(machineId, out var writer))
        writer.WriteLine($"CMD:{command}");
}
```

---

### 📄 4. QuestPDF 자동 보고서 생성

버튼 한 번으로 DB 데이터 + ScottPlot 차트 이미지가 포함된 **A4 PDF 보고서** 자동 생성 후 뷰어 오픈.
ScottPlot의 `Plot.GetImageBytes()`를 활용해 파일 I/O 없이 PNG를 메모리 바이트 배열로 변환하여 QuestPDF에 직접 삽입합니다.

```csharp
// PdfReportService.cs
byte[] chartBytes = GenerateChartImage(rows);   // ScottPlot → PNG 메모리 변환
Document.Create(container => {
    container.Page(page => {
        page.Header().Element(ComposeHeader);
        page.Content().Element(x => ComposeContent(x, rows, chartBytes));
        page.Footer().Element(ComposeFooter);
    });
}).GeneratePdf(filePath);
```

---

### 🔐 5. RBAC 권한 분리 + BCrypt 인증

비밀번호는 BCrypt로 단방향 해시 저장되며, `EfDataLogRepository.AuthenticateAsync()`에서 `BCrypt.Verify()`로 검증합니다.
로그인 성공 후 `UserContext` 싱글턴에 사용자 정보가 저장되어 앱 전역에서 Role을 참조할 수 있습니다.

```csharp
// EfDataLogRepository.cs — BCrypt 인증
public async Task<User?> AuthenticateAsync(string username, string password)
{
    using var db = CreateContext();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
    if (user != null && BC.Verify(password, user.Password))
        return user;
    return null;
}
```

| 역할 | 접근 가능 기능 |
|------|--------------|
| **Admin** | 전체 기능 (TCP 제어 명령 · 설정 · 로그 조회 · 데이터 내보내기(Excel) · PDF 리포트 생성) |
| **User** | 대시보드 · 통계 분석 · 장비 관리 · 알림 센터 (조회 전용) |

---

### ⚙️ 6. 장비별 개별 임계값 (`MachineThresholds`)

전역 `AlertTemperature`(기본 70℃) 외에, `AppSettings.MachineThresholds` 딕셔너리로 장비마다 별도 임계값을 설정할 수 있습니다.
`GetThreshold(machineId)` 메서드가 장비 키를 먼저 조회하고, 없으면 전역값으로 폴백합니다.
현재 `appsettings.json`에는 기본값만 저장되어 있으며, `FormSettings`에서 저장 시 자동으로 키가 추가됩니다.

```json
// appsettings.json에 추가하면 장비별 독립 운용 가능
{
  "AlertTemperature": 70.0,
  "MachineThresholds": {
    "M-004": 95.0
  }
}
```

---

## ⚠️ 문제 & 해결 (트러블슈팅)

### 문제 1. WinForms와 ASP.NET Core의 DI 컨테이너 공유

**상황:** WinForms와 ASP.NET Core가 각자 다른 DI 컨테이너를 가지면 `IMachineDataService`가 두 개 생성됩니다. `SignalRBroadcaster`와 `FormMain`이 다른 인스턴스를 바라보면 브라우저와 데스크톱이 서로 다른 데이터를 표시하게 됩니다.

**해결:** `WebApplication.CreateBuilder()`의 `builder.Services`에 모든 서비스를 한 번에 등록한 뒤, `app.Build()` 이후의 `app.Services`를 WinForms 폼 생성에도 그대로 사용합니다. 두 레이어가 **동일한 싱글턴 인스턴스**를 공유합니다.

---

### 문제 2. 멀티스레드 UI 갱신 — DataReceived 콜백의 스레드 충돌

**상황:** `System.Timers.Timer`는 **ThreadPool 스레드**에서 이벤트를 발생시킵니다. UI 컨트롤을 UI 스레드 외부에서 접근하면 `InvalidOperationException`이 발생합니다.

**해결:** `InvokeRequired` 확인 후 `BeginInvoke`로 비동기 포스트합니다. `Invoke` 대신 `BeginInvoke`를 사용한 이유는, 폼 소멸 도중 콜백이 들어와도 `ObjectDisposedException`을 흡수하여 크래시를 방지하기 위해서입니다.

```csharp
private void OnDataReceived(object? sender, EventArgs e)
{
    if (IsDisposed || Disposing) return;
    if (InvokeRequired)
    {
        try { BeginInvoke(new EventHandler(OnDataReceived), sender, e); }
        catch (ObjectDisposedException) { }
        return;
    }
    UpdateGrid(_dataService.GetLatestData());
}
```

---

### 문제 3. DataGridView 깜빡임 (GDI 화이트 플래시)

**상황:** 주기적으로 행을 갱신하자 헤더가 흰색으로 번쩍이는 현상이 발생했습니다. `EnableHeadersVisualStyles = true`(기본값)이면 시스템 테마가 헤더에 강제 적용되어 커스텀 스타일이 무시됩니다.

**해결:** `EnableHeadersVisualStyles = false`로 커스텀 스타일을 살리고, `DoubleBuffered` 프로퍼티가 `protected`이므로 리플렉션으로 강제 활성화합니다.

```csharp
_dgv.EnableHeadersVisualStyles = false;
typeof(DataGridView)
    .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(_dgv, true);
```

---

### 문제 4. SplitContainer 생성 시 InvalidOperationException

**상황:** 폼이 화면에 표시되기 전, 크기가 0인 상태에서 `SplitContainer.SplitterDistance`를 설정하면 예외가 발생했습니다.

**해결:** `SplitContainer`를 제거하고 `TableLayoutPanel`로 대체했습니다. `SizeType.Percent`로 비율을 선언하면 생성 시점 크기와 무관하게 동작합니다.

```csharp
var table = new TableLayoutPanel { Dock = DockStyle.Fill };
table.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));  // 차트 영역
table.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));  // 그리드 영역
```

---

### 문제 5. MQTT 종료 시 재연결 무한 루프

**상황:** `Stop()` 호출 후에도 이미 예약된 재연결 Task가 계속 실행되어 `ObjectDisposedException`이 발생했습니다.

**해결:** `_isIntentionalStop` 플래그로 의도적 종료와 비정상 연결 끊김을 구분합니다.

```csharp
public void Stop()
{
    _isIntentionalStop = true;   // 플래그 먼저 설정 후 연결 해제
    if (_mqttClient.IsConnected)
        _mqttClient.DisconnectAsync().GetAwaiter().GetResult();
}

private async Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
{
    if (_isIntentionalStop) return;   // 의도적 종료면 재연결 생략

    await Task.Delay(TimeSpan.FromSeconds(5));
    if (!_mqttClient.IsConnected && !_isIntentionalStop)
        Start();
}
```

---

## 🧪 단위 테스트

| 테스트 클래스 | 검증 내용 |
|---------------|-----------|
| `DataServiceBrokerTests` | `SwitchMode()` 호출 시 활성 서비스 전환 및 `DataReceived` 이벤트 전파 확인 |
| `EfDataLogRepositoryTests` | BCrypt 인증 성공/실패, `SaveBatchAsync` + `QueryAsync` 저장-조회 일관성, 임계값 초과 판별 (임시 DB 파일로 격리) |
| `UserContextTests` | `IsAuthenticated` / `IsAdmin` 상태, `Logout()` / `Reset()` 흐름 |

```bash
cd FactoryMind.Tests
dotnet test
```

---

## 🏃 실행 방법

```bash
git clone https://github.com/your-username/FactoryMind.git
cd FactoryMind
dotnet restore
dotnet run --project FactoryMind.csproj
```

### 로그인

| 계정 | ID | PW | 권한 |
|------|----|----|------|
| 관리자 | `admin` | `admin123` | 전체 기능 |
| 일반 | `user` | `user123` | 조회 전용 |

### 웹 대시보드 접속

```
http://localhost:5050
```

---

## 🔌 실제 데이터 연결 방법

앱 실행 후 상단 콤보박스에서 모드를 선택합니다. 앱 재시작 없이 런타임 전환이 가능합니다.

### Mock 모드 (기본값 · 즉시 시작)

별도 설정 없이 앱을 실행하면 난수 데이터가 자동 생성됩니다 (기본 3초 간격, `appsettings.json`의 `RefreshIntervalSeconds`로 조정 가능).
기능 확인이나 UI 시연에 적합합니다.

---

### TCP 모드

포트 5000으로 **줄 단위 JSON**을 전송합니다. 포트는 `appsettings.json`의 `TcpPort`에서 변경 가능합니다.

**전송 포맷**
```json
{"MachineId":"M-001","MachineName":"압출기","Temperature":72.3,"Humidity":55.1,"Vibration":2.31}
```

**테스트 스크립트 실행** (표준 라이브러리만 사용 · pip 설치 불필요)
```bash
python scripts/tcp_sender.py
```

실제 PLC·센서 장비가 동일한 JSON 포맷으로 데이터를 송신하면 코드 변경 없이 연결됩니다.

---

### MQTT 모드

`broker.hivemq.com` 공개 브로커를 사용합니다. 토픽 형식은 `factorymind/{MachineId}/telemetry`입니다.

**테스트 스크립트 실행**
```bash
pip install paho-mqtt
python scripts/mqtt_sender.py
```

실제 IoT 장비가 MQTT를 지원한다면 브로커 주소와 토픽 접두사를 `appsettings.json`에서만 변경하면 됩니다.

---

### Manual 모드

앱 내 수동 입력 폼에서 장비 ID · 온도 · 습도 · 진동값을 직접 입력합니다.
위험 알림 발생 흐름을 시연할 때 유용합니다 (온도 80℃ 입력 → 위험 행 하이라이트 + 알림 팝업).

---

### appsettings.json

```json
{
  "TcpPort": 5000,
  "AlertTemperature": 70.0,
  "KeepLogsDays": 7,
  "DataSourceMode": "Mock",
  "MqttBroker": "broker.hivemq.com",
  "MqttTopicPrefix": "factorymind"
}
```

> `RefreshIntervalSeconds`(Mock 갱신 주기, 기본 3초)와 `MachineThresholds`(장비별 임계값)는 `AppSettings` 모델에 정의되어 있으며, 앱 내 설정 화면에서 변경 시 파일에 자동 추가됩니다.

| 키 | 설명 |
|----|------|
| `TcpPort` | TCP 수신 포트 (기본 5000) |
| `AlertTemperature` | 전역 위험 판정 온도 임계값 (기본 70℃) |
| `KeepLogsDays` | DB 로그 보관 일수 (앱 시작 시 자동 정리) |
| `DataSourceMode` | 초기 데이터 소스 모드 (`Mock` / `TCP` / `MQTT` / `Manual`) |
| `MqttBroker` | MQTT 브로커 주소 |
| `MqttTopicPrefix` | MQTT 토픽 접두사 |
| `RefreshIntervalSeconds` | Mock 갱신 주기 (기본 3, 최솟값 1) |
| `MachineThresholds` | 장비별 개별 임계값 딕셔너리 (키 없으면 `AlertTemperature` 사용) |

---

## 📁 프로젝트 구조

```
FactoryMind/
├── Program.cs                      # DI 구성 + Kestrel 부트스트랩 + 로그인 루프
├── appsettings.json                # 포트, 임계값, 데이터 소스 설정
│
├── Models/
│   ├── MachineData.cs              # 실시간 스냅샷 (sealed record, 센서값 in-place 업데이트)
│   ├── AppSettings.cs              # 설정 모델 + GetThreshold() 장비별 임계값
│   ├── User.cs                     # 사용자 엔티티
│   └── UserContext.cs              # 전역 인증 상태 (Singleton)
│
├── Services/
│   ├── IMachineDataService.cs      # 데이터 소스 추상화 인터페이스
│   ├── DataServiceBroker.cs        # 전략 브로커 (런타임 소스 전환)
│   ├── MockMachineDataService.cs   # 난수 Mock 데이터
│   ├── TcpMachineDataService.cs    # TCP 수신 + 양방향 제어
│   ├── MqttMachineDataService.cs   # MQTT 구독 + 자동 재연결
│   ├── ManualMachineDataService.cs # 수동 입력
│   ├── IDataLogRepository.cs       # DB 저장소 인터페이스 + 필터/엔티티 정의
│   ├── EfDataLogRepository.cs      # EF Core SQLite 구현체 (현재 등록된 구현)
│   ├── SQLiteDataLogRepository.cs  # raw ADO.NET SQLite 구현체 (미사용, 참고용)
│   ├── SettingsManager.cs          # JSON 설정 파일 로드/저장
│   └── PdfReportService.cs         # QuestPDF 보고서 생성
│
├── Data/
│   └── AppDbContext.cs             # EF Core DbContext
│
├── UI/Forms/                       # WinForms 화면 8개
├── UI/Controls/                    # 재사용 KPI 카드 컨트롤
│
├── Web/
│   ├── DashboardHub.cs             # SignalR 허브
│   └── SignalRBroadcaster.cs       # 백그라운드 브로드캐스터
│
├── scripts/
│   ├── tcp_sender.py               # TCP 모드 테스트용 데이터 송신
│   └── mqtt_sender.py              # MQTT 모드 테스트용 publish
│
└── FactoryMind.Tests/
    ├── DataServiceBrokerTests.cs
    ├── EfDataLogRepositoryTests.cs
    └── UserContextTests.cs
```

---

// ## 🔍 코드 리뷰 노트

//> 코드와 문서 간 불일치 및 개선 여지 — 향후 리팩토링 참고용

//| 위치 | 분류 | 내용 |
//|------|------|------|
//| `IDataLogRepository.cs` 주석 | ⚠️ 오탈자 | `"SQLiteDataLogRepository가 기본 구현체"` → 실제 DI 등록은 `EfDataLogRepository` |
//| `SQLiteDataLogRepository.cs` | 📝 Dead code | DI에 등록되지 않은 raw ADO.NET 구현체. 이전 구현 버전으로 보이며 현재는 미사용 상태 |
//| `EfDataLogRepository.Dispose()` | ⚠️ 미구현 | `// No-op for now` 상태. DbContext는 `using` 블록으로 관리되어 기능 문제는 없으나 명시적 정리 권장 |
//| `FactoryMind.Tests/UnitTest1.cs` | 📝 빈 테스트 | `Test1()` 메서드가 비어있음. 스캐폴딩 잔재로 삭제 또는 실제 테스트 추가 권장 |
//| `DataServiceBroker.Stop()` | ⚠️ 잠재적 버그 | `_activeService`가 MQTT가 아닌 상태에서도 `_mqttService.Dispose()`를 무조건 호출함. 현재는 `IDisposable`이 //`_mqttClient` 해제만 하므로 기능 문제는 없으나, 이후 MQTT 서비스 재사용 시 문제 소지 있음 |
//| `SignalRBroadcaster` | 📝 설계 메모 | `DataReceived` 이벤트 기반이 아닌 **1초 고정 폴링** 방식으로 웹 클라이언트에 브로드캐스트. 데이터 소스 갱신 주기와 무관하게 항상 1초마다 전송함 |
//| `PurgeOldRecordsAsync` 중복 호출 | ⚠️ 설계 메모 | 앱 시작 시 `Program.cs`에서 1회 + `FormMain` 생성 시 즉시 1회, 총 2회 연속 실행됨. 기능 문제는 없으나 중복임 |
//| `StartNetworkService()` 로그 | 📝 오탈자 | 모드에 무관하게 항상 `"TCP 네트워크 서비스가 시작되었습니다"` 로 고정 출력됨. 실제 활성 모드를 반영하지 않음 |
//| 사이드바 버전 표기 | 📝 하드코딩 | `FormMain` 사이드바 하단에 `"v1.1.0  SQLite"` 가 하드코딩됨. EF Core 구현으로 전환됐으나 레이블은 미갱신 |
//| `User.Password` 주석 | ⚠️ 오탈자 | `// Plaintext for simplicity in this demo` 주석이 남아있음. 실제로는 BCrypt 해시 저장이므로 주석 삭제 필요 |
//| `KpiCard` "위험 장비 수" 단위 | 📝 하드코딩 | `Unit = "대  (70℃ 초과)"` 로 하드코딩됨. `AlertTemperature`가 변경돼도 카드 단위 표기는 갱신되지 않음 |
//| 알림 센터 심각도 분류 | 📝 README 누락 | `FormAlertCenter`는 온도 기준으로 3단계 분류함: 정보(≥70℃) / 경고(≥75℃) / 위험(≥90℃). README에 미언급 |
//| `FormAlertCenter` 읽음 상태 | 📝 설계 메모 | 읽음 상태는 메모리에만 유지됨. 앱 재시작 또는 알림 센터 폼을 닫고 다시 열면 전체 미읽음으로 초기화됨 |
//| `FormManualInput` DI | 📝 추상화 누락 | `IMachineDataService`가 아닌 구체 타입 `DataServiceBroker`를 직접 주입받음. 인터페이스 원칙에서 벗어남 |
//| TCP 제어 명령 | 📝 누락 | `FormMachineManager`에 `RESET` 명령이 존재함. README에는 `STOP`/`COOL` 두 가지만 언급됨 |
//| 데이터 내보내기 | 📝 누락 | `FormLog`에 CSV 내보내기 기능이 별도로 존재함. README에는 `FormMain`의 Excel(`.xlsx`) 내보내기만 언급됨 |
//| `MachineData` 설계 | 📝 의도 설명 필요 | `sealed record`지만 센서값(`Temperature` 등)은 `set` 허용 — in-place 업데이트로 GC 부하를 줄이는 의도적 설계 (코드 주석에 명시됨) |

---

<div align="center">
  <sub>Built with .NET 8 · WinForms · ASP.NET Core · SignalR · EF Core · MQTT · QuestPDF · BCrypt</sub>
</div>
