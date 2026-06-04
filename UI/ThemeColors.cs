namespace FactoryMind.UI;

/// <summary>
/// 앱 전체 공통 색상 팔레트.
/// 모든 폼에서 중복 선언하던 색상을 단일 위치에서 관리합니다.
/// </summary>
internal static class ThemeColors
{
    public static readonly Color Bg       = Color.FromArgb(0x20, 0x20, 0x20);
    public static readonly Color Panel    = Color.FromArgb(0x1A, 0x1A, 0x1E);
    public static readonly Color Card     = Color.FromArgb(0x2A, 0x2A, 0x30);
    public static readonly Color Accent   = Color.FromArgb(0x00, 0xC8, 0x96);
    public static readonly Color Danger   = Color.FromArgb(0xFF, 0x3B, 0x5A);
    public static readonly Color Warning  = Color.FromArgb(0xFF, 0xC1, 0x07);
    public static readonly Color Info     = Color.FromArgb(0x17, 0xA2, 0xF8);
    public static readonly Color Text     = Color.FromArgb(0xE8, 0xE8, 0xF0);
    public static readonly Color Muted    = Color.FromArgb(0x88, 0x88, 0x98);
    public static readonly Color GridHead = Color.FromArgb(0x30, 0x30, 0x38);
    public static readonly Color GridRow  = Color.FromArgb(0x26, 0x26, 0x2C);
    public static readonly Color GridAlt  = Color.FromArgb(0x2C, 0x2C, 0x34);
}

/// <summary>
/// 앱 전체 공통 상수.
/// 장비 ID/이름 목록 등 여러 폼에서 중복 선언하던 값을 단일 위치에서 관리합니다.
/// </summary>
internal static class AppConstants
{
    public static readonly string[] MachineIds   = ["M-001", "M-002", "M-003", "M-004", "M-005"];
    public static readonly string[] MachineNames = ["압출기 #1", "사출기 #2", "컨베이어 #3", "용접기 #4", "CNC #5"];
    public static readonly string[] MachineTypes = ["압출 성형기", "플라스틱 사출기", "벨트 컨베이어", "아크 용접기", "CNC 머시닝센터"];
    public static readonly string[] Locations    = ["A동 1라인", "A동 2라인", "B동 1라인", "B동 2라인", "C동 1라인"];

    // 필터용 (전체 포함)
    public static readonly string[] FilterMachineIds   = ["ALL", .. MachineIds];
    public static readonly string[] FilterMachineNames = ["전체", .. MachineNames];
}
