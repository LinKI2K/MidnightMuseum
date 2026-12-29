namespace MidnightMuseum
{
    /// <summary>
    /// 统一交互接口：玩家相机中心射线命中后，屏幕显示 Prompt，按 E 执行 Interact()。
    /// </summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract();
        void Interact();
    }
}
