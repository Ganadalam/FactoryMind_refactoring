namespace FactoryMind.Models;

/// <summary>
/// 전역 사용자 상태 (DI 컨테이너 내 Singleton 수명 유지)
/// 로그인 성공 시 CurrentUser에 값이 할당되며, 앱 전역에서 참조 가능.
/// </summary>
public sealed class UserContext
{
    public User? CurrentUser { get; set; }

    public bool IsAuthenticated    => CurrentUser != null;
    public bool IsAdmin            => IsAuthenticated && CurrentUser!.Role == "Admin";

    /// <summary>로그아웃 요청 여부 — Program 루프가 로그인 화면 복귀 여부를 판단</summary>
    public bool IsLogoutRequested  { get; private set; }

    /// <summary>로그아웃: 사용자 정보를 지우고 복귀 플래그 설정</summary>
    public void Logout()
    {
        CurrentUser       = null;
        IsLogoutRequested = true;
    }

    /// <summary>다음 로그인 세션을 위해 상태 초기화</summary>
    public void Reset()
    {
        CurrentUser       = null;
        IsLogoutRequested = false;
    }
}
