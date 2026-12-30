using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 主馆大门内侧一次性触发区：玩家完全越过后通知大门延迟关合锁死。
    /// 只对带 FirstPersonController 的玩家生效；关门时若玩家已退回门外，由大门回调重新武装。
    /// </summary>
    public class EntranceEntryTrigger : MonoBehaviour
    {
        private bool _fired;

        private void OnTriggerEnter(Collider other)
        {
            if (_fired) return;
            if (other.GetComponentInParent<FirstPersonController>() == null) return;
            _fired = true;
            if (MainEntranceDoor.Instance != null) MainEntranceDoor.Instance.CloseAndLock();
        }

        public void ResetTrigger()
        {
            _fired = false;
        }
    }
}
