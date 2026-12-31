#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 快速测试工具（仅编辑器 / Development Build 生效，上线前可直接删本文件）：
    ///   在 GameScene 运行时按 F10 → 调用 MuseumGameState.AddTime(-60)。
    ///   120s 一局按两次即 120 → 60 → 0，下一帧触发超时结算（黑幕 → 纸条 → 盖章）。
    /// 运行时自举，不改场景/资源；Console 会打印每次调用前后的剩余秒数。
    /// </summary>
    public class TimeDebugTool : MonoBehaviour
    {
        public const KeyCode QuickMinusSecondsKey = KeyCode.F10;
        public const float SecondsPerPress = 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || scene.name != "GameScene") return;
            if (FindObjectOfType<TimeDebugTool>() != null) return;
            GameObject go = new GameObject("[TimeDebugTool]");
            go.AddComponent<TimeDebugTool>();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(QuickMinusSecondsKey)) return;

            MuseumGameState gs = MuseumGameState.Instance != null ? MuseumGameState.Instance : FindObjectOfType<MuseumGameState>();
            if (gs == null)
            {
                Debug.LogWarning("[TimeDebugTool] 当前场景没有 MuseumGameState，无法调用 AddTime。");
                return;
            }
            if (gs.HasEnded || gs.TimerExpired)
            {
                Debug.Log("[TimeDebugTool] 本局已结算/已超时，忽略本次按键。");
                return;
            }

            float before = gs.TimeRemaining;
            gs.AddTime(-SecondsPerPress);
            Debug.Log(string.Format("[TimeDebugTool] AddTime(-{0:0})：剩余 {1:0.0}s → {2:0.0}s（按两次即可触发超时结算）",
                SecondsPerPress, before, gs.TimeRemaining));
        }
    }
}
#endif
