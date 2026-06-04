using Microsoft.AspNetCore.SignalR;

namespace FactoryMind.Web;

public class DashboardHub : Hub
{
    // 클라이언트가 서버로 메시지를 보낼 일이 있다면 여기에 메서드를 추가합니다.
    // 현재는 서버 -> 클라이언트 단방향 브로드캐스트 위주로 작동합니다.
}
