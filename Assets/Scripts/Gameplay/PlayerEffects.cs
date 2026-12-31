using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMuseum
{
    /// <summary>
    /// 核心展品拾取效果状态机（《午夜跑路博物馆》）。
    /// 6 件核心展品拾取后永久叠加 6 个「打工人症状」，本局结束前一直生效：
    ///   01 咸鱼王   → 咸鱼跃：移速 ×0.6，跳跃高度 ×2.5（1.2m → 3.0m）
    ///   02 仙人掌   → 逆骨：WASD 前后左右全反（鼠标不反）
    ///   03 路由器   → 断网：全屏阴间滤镜 + 断裂花屏（不改任何数值）
    ///   04 白羽鸡   → 鸡叫：循环播放鸡叫音效（占位合成音，可放素材覆盖）
    ///   05 鸡块     → 打鸡血：移速 ×1.7，起步加速 0.45s / 松手滑行 0.9s
    ///   06 奶蛋     → 补钙：时间 +8 秒（前厅 3 个假奶蛋由 FakeNaiDanSpawner 放置：拾取只播占位音效 -5 秒，无文字提示）
    /// 全运行时自举：无需改场景、无需挂组件，进入 GameScene 场景自动生效。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class PlayerEffects : MonoBehaviour
    {
        public static PlayerEffects Instance { get; private set; }

        // —— 可调参数 ——
        public const float XianYuSlowMul = 0.6f;
        public const float XianYuJumpHeightMul = 2.5f;   // 基础 jumpHeight 1.2m → 3.0m
        public const float NuggetSpeedMul = 1.7f;
        public const float NuggetAccelTime = 0.45f;
        public const float NuggetDecelTime = 0.90f;
        public const float BaseAccelTime = 0.06f;
        public const float BaseDecelTime = 0.08f;
        public const float RealNaiDanBonusSeconds = 8f;

        public bool HasXianYuYue { get; private set; }
        public bool HasNiGu { get; private set; }
        public bool HasDuanWang { get; private set; }
        public bool HasJiJiao { get; private set; }
        public bool HasDaJiXue { get; private set; }
        public bool HasZhenJiaNaiDan { get; private set; }

        /// <summary>乘算移速倍率（0.6 / 1.7 可叠乘：0.6 × 1.7 ≈ 1.02）。</summary>
        public float MoveMul { get; private set; }
        /// <summary>乘算跳跃高度倍率（只乘高度，控制器内部换算成初速 √(2gh)）。</summary>
        public float JumpHeightMul { get; private set; }
        public float AccelTime { get; private set; }
        public float DecelTime { get; private set; }

        public bool InvertMove { get { return HasNiGu; } }
        public bool FilterActive { get { return HasDuanWang; } }
        public bool SlipActive { get { return HasDaJiXue; } }
        public bool ChickenSfxActive { get { return HasJiJiao; } }

        /// <summary>本局拾取顺序（展品序号 1..6），供结算页展示「获得的症状（按顺序）」。</summary>
        public readonly List<int> PickupOrder = new List<int>();

        private void Awake()
        {
            Instance = this;
            ResetAllEffects();
        }

        private void OnEnable()
        {
            ExhibitPickup.Picked += OnExhibitPicked;
        }

        private void OnDisable()
        {
            ExhibitPickup.Picked -= OnExhibitPicked;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnExhibitPicked(ExhibitPickup pickup)
        {
            if (pickup == null) return;
            ApplyEffect(pickup.exhibitIndex);
        }

        public void ApplyEffect(int exhibitIndex)
        {
            if (PickupOrder.Contains(exhibitIndex)) return;
            PickupOrder.Add(exhibitIndex);

            switch (exhibitIndex)
            {
                case 1:
                    HasXianYuYue = true;
                    MoveMul *= XianYuSlowMul;
                    JumpHeightMul *= XianYuJumpHeightMul;
                    MemeSfx.Play(MemeSfx.Amagi, 0.85f);
                    MuseumGameState.RaiseToast("获得状态「咸鱼跃」：移速 ×0.6，但能跳 3 米高");
                    break;
                case 2:
                    HasNiGu = true;
                    MemeSfx.Play(MemeSfx.Mambo, 0.85f);
                    MuseumGameState.RaiseToast("获得状态「逆骨」：WASD 前后左右全部反转（鼠标正常）");
                    break;
                case 3:
                    HasDuanWang = true;
                    EerieOverlay.SetActive(true);
                    MemeSfx.Play(MemeSfx.DolphinZombie, 0.70f);
                    MuseumGameState.RaiseToast("获得状态「断网」：画面陷入阴间滤镜，还伴随断裂花屏");
                    break;
                case 4:
                    HasJiJiao = true;
                    ChickenCluckSfx.Ensure().PlayCrow();
                    ChickenCluckSfx.Ensure().StartLoop();
                    MuseumGameState.RaiseToast("获得状态「鸡叫」：耳边多了一只白羽鸡，它不打算停");
                    break;
                case 5:
                    HasDaJiXue = true;
                    MoveMul *= NuggetSpeedMul;
                    AccelTime = NuggetAccelTime;
                    DecelTime = NuggetDecelTime;
                    MemeSfx.Play(MemeSfx.Cheer, 0.85f);
                    MuseumGameState.RaiseToast("获得状态「打鸡血」：移速 ×1.7，但脚底抹油刹不住");
                    break;
                case 6:
                    HasZhenJiaNaiDan = true;
                    if (MuseumGameState.Instance != null)
                        MuseumGameState.Instance.AddTime(RealNaiDanBonusSeconds);
                    MuseumGameState.RaiseToast("获得状态「补钙」：时间 +8 秒（真奶蛋）");
                    break;
            }
        }

        public void ResetAllEffects()
        {
            HasXianYuYue = HasNiGu = HasDuanWang = HasJiJiao = HasDaJiXue = HasZhenJiaNaiDan = false;
            MoveMul = 1f;
            JumpHeightMul = 1f;
            AccelTime = BaseAccelTime;
            DecelTime = BaseDecelTime;
            PickupOrder.Clear();
            EerieOverlay.SetActive(false);
            ChickenCluckSfx.StopIfAny();
        }

        public static void ResetIfAny()
        {
            if (Instance != null) Instance.ResetAllEffects();
        }
    }

    /// <summary>场景自动引导：进入 GameScene 场景后自动挂上 PlayerEffects 并生成 3 个假奶蛋。</summary>
    public class EffectSystemStarter : MonoBehaviour
    {
        private void Start()
        {
            if (MuseumGameState.Instance == null) return;
            if (PlayerEffects.Instance == null)
            {
                PlayerEffects fx = gameObject.GetComponent<PlayerEffects>();
                if (fx == null) fx = gameObject.AddComponent<PlayerEffects>();
                fx.ResetAllEffects();
            }
            FakeNaiDanSpawner.SpawnAll();
            // 秒表计时器由 StopwatchTimerView 自带的自举（StopwatchBootstrap）独立创建，此处不再调用
        }
    }

    public static class EffectSystemBootstrap
    {
        /// <summary>主玩法场景名（原 Whitebox.unity 已重命名为 GameScene.unity）。</summary>
        public const string GameSceneName = "GameScene";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameSceneName) return;
            if (GameObject.Find("__EffectSystem") != null) return;
            GameObject go = new GameObject("__EffectSystem");
            go.AddComponent<EffectSystemStarter>();
        }
    }
}