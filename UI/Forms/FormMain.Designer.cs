namespace FactoryMind;

partial class FormMain
{
    private System.ComponentModel.IContainer components = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>
    /// 디자이너 최소 초기화.
    /// 실제 컨트롤 배치는 BuildUi()에서 코드로 수행하므로
    /// 여기서는 컴포넌트 컨테이너만 생성합니다.
    /// </summary>
    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
    }
}
