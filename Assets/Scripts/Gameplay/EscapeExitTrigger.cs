using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 保安室结束触发器：只有主大门断电重开后才武装激活，防止玩家出生原地秒通关。
    /// 激活后玩家踏入保安室即结算本局（Toast + 展品统计）。
    /// </summary>
    public class EscapeExitTrigger : MonoBehaviour
    {
        private bool _armed;
        private bool _ended;

        private void OnTriggerEnter(Collider other)
        {
            if (!_armed || _ended) return;
            if (other.GetComponentInParent<FirstPersonController>() == null) return;
            _ended = true;
            if (MuseumGameState.Instance != null) MuseumGameState.Instance.EndGame();
        }

        public void Activate()
        {
            _armed = true;
            _ended = false;
        }

        public void Deactivate()
        {
            _armed = false;
            _ended = false;
        }
    }
}
