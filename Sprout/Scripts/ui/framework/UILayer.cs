namespace Game.UI.Framework
{
    /// <summary>
    /// UI 层：决定面板放进哪个层容器，从而决定叠放顺序。
    /// 数值大的层盖在数值小的层上面（Canvas 下对应容器也按这个顺序排）。
    /// </summary>
    public enum UILayer
    {
        Hud,     // 常驻 HUD：血条、金币栏、经验条
        Normal,  // 普通面板：属性面板、背包
        Popup,   // 弹窗：海克斯三选一、设置
        Top,     // 最顶层：新手引导、全屏提示、断线重连
    }
}
