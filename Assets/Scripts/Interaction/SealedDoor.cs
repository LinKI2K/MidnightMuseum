using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 已焊死的门（员工逃生门封闭版）：钢板+封条+警示牌，只保留查看提示，无任何开启途径。
    /// </summary>
    public class SealedDoor : MonoBehaviour, IInteractable
    {
        [TextArea] public string sealPrompt = "钢板焊死＋黄色封条：此路不通";

        public string Prompt
        {
            get { return sealPrompt; }
        }

        public bool CanInteract()
        {
            return true;
        }

        public void Interact()
        {
            FeedbackUtil.PlayLockedClick();
            MuseumGameState.RaiseGuidance(sealPrompt);
        }
    }
}
