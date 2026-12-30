using System.Collections;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 主馆大门（双扇左右对开滑门）：全程无 E 交互。
    /// 开场敞开（门板藏在门洞两侧墙体暗槽内）→ 玩家进馆触发 EntranceEntryTrigger 后延迟 0.6s
    /// 自动关合锁死（关门瞬间若玩家已退回门外则取消并重新武装触发器）→
    /// 总闸拉下断电后延迟 1s 自动滑开，开门完成后激活保安室结束触发器。ResetAll 复位。
    /// </summary>
    [DisallowMultipleComponent]
    public class MainEntranceDoor : MonoBehaviour
    {
        public static MainEntranceDoor Instance { get; private set; }

        public enum DoorState { OpenAtStart, Closing, Locked, Reopening, OpenForEscape }

        [Header("Panels (留空自动查找 Panel_L / Panel_R)")]
        public Transform panelL;
        public Transform panelR;

        [Header("Linked Triggers")]
        public EntranceEntryTrigger entryTrigger;
        public EscapeExitTrigger exitTrigger;

        [Header("Motion")]
        public float slideDistance = 2.08f;
        public float moveDuration = 0.9f;
        public float closeDelay = 0.6f;
        public float reopenDelay = 1.0f;

        public DoorState State { get; private set; } = DoorState.OpenAtStart;

        private Vector3 _closedL, _closedR;
        private bool _cached;
        private Coroutine _closeRoutine;
        private Coroutine _anim;

        private void Awake()
        {
            Instance = this;
            CachePanels();
            SnapPanels(false); // 开场敞开：门板直接置于开门位
        }

        public void CachePanels()
        {
            if (_cached) return;
            Transform l = panelL != null ? panelL : transform.Find("Panel_L");
            Transform r = panelR != null ? panelR : transform.Find("Panel_R");
            if (l != null) { panelL = l; _closedL = l.localPosition; }
            if (r != null) { panelR = r; _closedR = r.localPosition; }
            _cached = panelL != null && panelR != null;
        }

        /// <summary>玩家进馆：延迟 closeDelay 秒后关门锁死（防夹人 + 防误锁门外玩家）。</summary>
        public void CloseAndLock()
        {
            if (State != DoorState.OpenAtStart) return;
            State = DoorState.Closing;
            if (_closeRoutine != null) StopCoroutine(_closeRoutine);
            _closeRoutine = StartCoroutine(CloseRoutine());
        }

        private IEnumerator CloseRoutine()
        {
            yield return new WaitForSeconds(closeDelay);

            // 关门瞬间玩家若已退回门外：取消本次关门，重新武装进门触发器
            if (!IsPlayerInside())
            {
                State = DoorState.OpenAtStart;
                if (entryTrigger != null) entryTrigger.ResetTrigger();
                _closeRoutine = null;
                yield break;
            }

            FeedbackUtil.PlaySlide();
            _anim = StartCoroutine(MovePanels(true));
            yield return _anim;
            State = DoorState.Locked;
            MuseumGameState.RaiseGuidance("身后的大门轰然关闭并上锁——先去找分电闸！");
            _closeRoutine = null;
        }

        private static bool IsPlayerInside()
        {
            FirstPersonController fpc = FindObjectOfType<FirstPersonController>();
            return fpc != null && fpc.transform.position.z > -14.6f;
        }

        /// <summary>总闸拉下：断电过渡 reopenDelay 秒后自动滑开，完成后激活保安室结束触发器。</summary>
        public void OpenForEscape()
        {
            if (State == DoorState.Reopening || State == DoorState.OpenForEscape) return;
            if (_closeRoutine != null) { StopCoroutine(_closeRoutine); _closeRoutine = null; }
            State = DoorState.Reopening;
            StartCoroutine(ReopenRoutine());
        }

        private IEnumerator ReopenRoutine()
        {
            yield return new WaitForSeconds(reopenDelay);
            FeedbackUtil.PlaySlide();
            _anim = StartCoroutine(MovePanels(false));
            yield return _anim;
            State = DoorState.OpenForEscape;
            if (exitTrigger != null) exitTrigger.Activate();
            MuseumGameState.RaiseGuidance("大门重新打开！快回到保安室结束今晚的行动");
        }

        private IEnumerator MovePanels(bool toClosed)
        {
            CachePanels();
            if (!_cached) yield break;
            Vector3 fromL = panelL.localPosition;
            Vector3 fromR = panelR.localPosition;
            Vector3 toL = toClosed ? _closedL : _closedL + Vector3.left * slideDistance;
            Vector3 toR = toClosed ? _closedR : _closedR + Vector3.right * slideDistance;
            float t = 0f;
            while (t < moveDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / moveDuration);
                k = k * k * (3f - 2f * k); // smoothstep 缓动
                panelL.localPosition = Vector3.Lerp(fromL, toL, k);
                panelR.localPosition = Vector3.Lerp(fromR, toR, k);
                yield return null;
            }
            panelL.localPosition = toL;
            panelR.localPosition = toR;
        }

        private void SnapPanels(bool closed)
        {
            CachePanels();
            if (!_cached) return;
            panelL.localPosition = closed ? _closedL : _closedL + Vector3.left * slideDistance;
            panelR.localPosition = closed ? _closedR : _closedR + Vector3.right * slideDistance;
        }

        /// <summary>重开一局：门板回开场敞开位、触发器全部复位。</summary>
        public void ResetDoor()
        {
            if (_closeRoutine != null) { StopCoroutine(_closeRoutine); _closeRoutine = null; }
            if (_anim != null) { StopCoroutine(_anim); _anim = null; }
            State = DoorState.OpenAtStart;
            SnapPanels(false);
            if (entryTrigger != null) entryTrigger.ResetTrigger();
            if (exitTrigger != null) exitTrigger.Deactivate();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
