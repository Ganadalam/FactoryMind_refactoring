using System.Runtime.InteropServices;
using FactoryMind.Models;
using FactoryMind.Services;
using FactoryMind.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Builder;
using Serilog;

namespace FactoryMind;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        // ★ ScottPlot 한글 폰트 사전 등록 (앱 시작 즉시, UI 생성 전)
        ScottPlotFontHelper.Register();
        // ★ 한글 인코딩 지원: Windows-1252 기본 코드페이지 대신 전체 유니코드 활성화
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

        // 1. Serilog 초기화
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File("logs/factorymind_.txt", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        try
        {
            Log.Information("FactoryMind 애플리케이션 시작 중...");

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 2. WebApplication (ASP.NET Core) Builder 초기화 및 DI 컨테이너 구성
            var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
            
            // WinForms Services 연동
            ConfigureServices(builder.Services);
            
            // SignalR 및 백그라운드 브로드캐스터 추가
            builder.Services.AddSignalR();
            builder.Services.AddHostedService<FactoryMind.Web.SignalRBroadcaster>();
            
            var app = builder.Build();
            
            // 정적 파일 서빙 (wwwroot) 및 SignalR 라우팅
            app.UseStaticFiles();
            app.MapHub<FactoryMind.Web.DashboardHub>("/hub");
            
            // 백그라운드 스레드에서 Kestrel 서버 구동 (포트 5050)
            _ = app.RunAsync("http://localhost:5050");
            
            var serviceProvider = app.Services;

            // 3. 앱 구동: 먼저 DB 초기화 등 필수 서비스 준비
            var repo = serviceProvider.GetRequiredService<IDataLogRepository>();
            repo.InitializeAsync().GetAwaiter().GetResult();

            // ★ 시작 시 N일 이전 데이터 자동 정리
            int keepDays = FactoryMind.Services.SettingsManager.Current.KeepLogsDays;
            repo.PurgeOldRecordsAsync(keepDays).GetAwaiter().GetResult();
            Log.Information("시작 시 자동 정리 완료 (보존 기간: {Days}일)", keepDays);

            // 4. 로그인 → 메인 루프 (로그아웃 시 로그인 화면으로 복귀)
            var userContext = serviceProvider.GetRequiredService<UserContext>();
            while (true)
            {
                using var loginForm = serviceProvider.GetRequiredService<FormLogin>();
                if (loginForm.ShowDialog() != DialogResult.OK)
                    break; // 창 닫기 or 취소 → 앱 종료

                using var mainForm = serviceProvider.GetRequiredService<FormMain>();
                Application.Run(mainForm);

                // 로그아웃이면 루프 계속, 일반 종료면 탈출
                if (!userContext.IsLogoutRequested)
                    break;

                userContext.Reset();
                Log.Information("로그아웃 완료. 로그인 화면으로 복귀.");
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "애플리케이션 예기치 않은 종료");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Logging
        services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.ClearProviders();
            loggingBuilder.AddSerilog(dispose: true);
        });

        // Context (전역 유저 상태 등)
        services.AddSingleton<UserContext>();

        // Services
        services.AddSingleton<IDataLogRepository, EfDataLogRepository>();
        
        services.AddSingleton<TcpMachineDataService>();
        services.AddSingleton<MockMachineDataService>();
        services.AddSingleton<ManualMachineDataService>();
        services.AddSingleton<MqttMachineDataService>();
        services.AddSingleton<IMachineDataService, DataServiceBroker>();
        services.AddSingleton<PdfReportService>();

        // Forms
        services.AddTransient<FormLogin>();
        services.AddTransient<FormMain>();
        services.AddTransient<FormSettings>();
        services.AddTransient<FormManualInput>();
        services.AddTransient<FormStatistics>();
        services.AddTransient<FormMachineManager>();
        services.AddTransient<FormAlertCenter>();
        services.AddTransient<FormLog>();
    }
}
