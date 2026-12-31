using System;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 轻量游戏状态：追踪找回展品数、120 秒闭馆倒计时、全局提示 Toast，以及重置入口。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MuseumGameState : MonoBehaviour
    {
        public static MuseumGameState Instance { get; private set; }

        [Header("Rule Config")]
        public int totalExhibits = 6;
        public float durationSeconds = 120f;

        public int CollectedCount { get; private set; }
        public float TimeRemaining { get; private set; }
        public bool TimerExpired { get; private set; }
        public bool HasEnded { get; private set; }

        public string ToastMessage { get; private set; }
        private float _toastTimer;

        public static event Action<string> ToastRequested;

        private void Awake()
        {
            Instance = this;
            TimeRemaining = durationSeconds;
            ExhibitPickup.Picked += OnExhibitPicked;
            ToastRequested += OnToastRequested;
            RecountExhibits();
        }

        private void OnDestroy()
        {
            ExhibitPickup.Picked -= OnExhibitPicked;
            ToastRequested -= OnToastRequested;
            if (Instance == this) Instance = null;
        }

        private void OnToastRequested(string message)
        {
            ShowToast(message);
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f) ToastMessage = null;
            }

            if (!TimerExpired && !HasEnded)
            {
                TimeRemaining -= Time.deltaTime;
                if (TimeRemaining <= 0f)
                {
                    TimeRemaining = 0f;
                    TimerExpired = true;
                    ShowToast(string.Format("闭馆警报响起！{0} 秒时间到（结算面板下一步接入）", Mathf.RoundToInt(durationSeconds)));
                }
            }
        }

        /// <summary>增减倒计时（「补钙」+8s / 假奶蛋 -5s）。正向最多加到 durationSeconds+8；归零后由 Update 正常触发超时。</summary>
        public void AddTime(float deltaSeconds)
        {
            if (TimerExpired || HasEnded) return;
            TimeRemaining = Mathf.Clamp(TimeRemaining + deltaSeconds, 0f, durationSeconds + 8f);
        }

        private void OnExhibitPicked(ExhibitPickup pickup)
        {
            CollectedCount = Mathf.Min(totalExhibits, CollectedCount + 1);
            ShowToast(string.Format("已找回「{0}」（{1}/{2}）", pickup.displayName, CollectedCount, totalExhibits));
        }

        public void RecountExhibits()
        {
            int n = 0;
            foreach (ExhibitPickup p in FindObjectsOfType<ExhibitPickup>(true))
                if (p.collected) n++;
            CollectedCount = Mathf.Min(totalExhibits, n);
        }

        public static void RaiseToast(string message)
        {
            if (ToastRequested != null) ToastRequested.Invoke(message);
        }

        /// <summary>
        /// 引导类 Toast 总开关（门锁/电闸等玩法指引文案）。
        /// 当前关闭：引导文案影响游玩感，待正式引导设计完成后改为 true 即可整批恢复，无需逐个脚本翻找。
        /// </summary>
        public static bool GuidanceToastsEnabled = false;

        /// <summary>引导类提示专用入口：受 GuidanceToastsEnabled 控制；反馈类提示（获得状态/已找回/结算等）请继续用 RaiseToast。</summary>
        public static void RaiseGuidance(string message)
        {
            if (GuidanceToastsEnabled) RaiseToast(message);
        }

        public void ShowToast(string message, float seconds = 3.2f)
        {
            ToastMessage = message;
            _toastTimer = seconds;
        }

        /// <summary>玩家逃回保安室，结束本局（简单提示版：Toast + 展品统计，结算面板后续接入）。</summary>
        public void EndGame()
        {
            if (HasEnded) return;
            HasEnded = true;
            ShowToast(string.Format("你逃出来了！本局找回展品 {0}/{1}——今晚到此为止（游戏结束）", CollectedCount, totalExhibits), 10f);
        }

        /// <summary>重置展品、电闸、门、灯光、拾取效果、假奶蛋与计时（供后续暂停/结算重开按钮调用）。</summary>
        [ContextMenu("ResetAll（调试）")]
        public void ResetAll()
        {
            foreach (ExhibitPickup p in FindObjectsOfType<ExhibitPickup>(true)) p.ResetPickup();
            foreach (PowerSwitch sw in FindObjectsOfType<PowerSwitch>(true)) sw.ResetSwitch();
            foreach (SlidingDoor d in FindObjectsOfType<SlidingDoor>(true)) d.ResetDoor();
            foreach (MainEntranceDoor d in FindObjectsOfType<MainEntranceDoor>(true)) d.ResetDoor();
            PlayerEffects.ResetIfAny();
            FakeNaiDanSpawner.ResetAll();
            HasEnded = false;
            TimeRemaining = durationSeconds;
            TimerExpired = false;
            RecountExhibits();
            PowerSwitch.ApplyEmergencyLighting(false, true);
            ShowToast("本局已重置：展品、电闸、门锁与倒计时全部归位");
        }
    }
}
