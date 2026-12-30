using System;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 轻量游戏状态：追踪找回展品数、240 秒闭馆倒计时、全局提示 Toast，以及重置入口。
    /// v_effects：新增 AddTime(±秒) 供「补钙 +15s / 假奶蛋 -5s」调用；ResetAll 同步复位拾取效果与假奶蛋。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MuseumGameState : MonoBehaviour
    {
        public static MuseumGameState Instance { get; private set; }

        [Header("Rule Config")]
        public int totalExhibits = 6;
        public float durationSeconds = 240f;

        public int CollectedCount { get; private set; }
        public float TimeRemaining { get; private set; }
        public bool TimerExpired { get; private set; }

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

            if (!TimerExpired)
            {
                TimeRemaining -= Time.deltaTime;
                if (TimeRemaining <= 0f)
                {
                    TimeRemaining = 0f;
                    TimerExpired = true;
                    ShowToast("闭馆警报响起！240 秒时间到（结算面板下一步接入）");
                }
            }
        }

        /// <summary>增减倒计时（「补钙」+15s / 假奶蛋 -5s）。正向最多加到 durationSeconds+15；归零后由 Update 正常触发超时。</summary>
        public void AddTime(float deltaSeconds)
        {
            if (TimerExpired) return;
            TimeRemaining = Mathf.Clamp(TimeRemaining + deltaSeconds, 0f, durationSeconds + 15f);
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

        public void ShowToast(string message, float seconds = 3.2f)
        {
            ToastMessage = message;
            _toastTimer = seconds;
        }

        /// <summary>重置展品、电闸、门、灯光、拾取效果、假奶蛋与计时（供后续暂停/结算重开按钮调用）。</summary>
        public void ResetAll()
        {
            foreach (ExhibitPickup p in FindObjectsOfType<ExhibitPickup>(true)) p.ResetPickup();
            foreach (PowerSwitch sw in FindObjectsOfType<PowerSwitch>(true)) sw.ResetSwitch();
            foreach (SlidingDoor d in FindObjectsOfType<SlidingDoor>(true)) d.ResetDoor();
            PlayerEffects.ResetIfAny();
            FakeNaiDanSpawner.ResetAll();
            TimeRemaining = durationSeconds;
            TimerExpired = false;
            RecountExhibits();
            PowerSwitch.ApplyEmergencyLighting(false, true);
            ShowToast("本局已重置：展品、电闸、门锁与倒计时全部归位");
        }
    }
}