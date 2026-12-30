using System.Collections;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 可滑动门交互组件：挂在 BackDoor_Lock / EscapeDoor 根物体上。
    /// BackDoor_Lock 需左右分闸都拉下解锁；EscapeDoor 由后台总闸解锁。开启时 Panel 上移 2.8m。
    /// </summary>
    public class SlidingDoor : MonoBehaviour, IInteractable
    {
        public bool isBackDoor = true;
        public float slideDistance = 2.8f;
        public bool isUnlocked;
        public bool isOpen;

        private Transform _panel;
        private Vector3 _closedLocalPos;
        private bool _cached;
        private Coroutine _anim;

        public string DoorTitle { get { return isBackDoor ? "后台门" : "员工逃生门"; } }

        public string Prompt
        {
            get
            {
                if (isOpen) return DoorTitle + "已开启";
                if (isUnlocked) return "按 E 推开「" + DoorTitle + "」";
                return isBackDoor ? "后台门锁着（按 E 查看条件）" : "逃生门未通电（按 E 查看条件）";
            }
        }

        private void Awake()
        {
            CachePanel();
        }

        private void CachePanel()
        {
            if (_cached) return;
            Transform t = transform.Find("Panel");
            if (t != null)
            {
                _panel = t;
                _closedLocalPos = t.localPosition;
                _cached = true;
            }
        }

        public bool CanInteract()
        {
            return !isOpen;
        }

        public void Interact()
        {
            if (isOpen) return;
            CachePanel();

            // 允许玩家手动对准门再确认开启（若已满足条件但尚未自动开）
            if (!isUnlocked)
            {
                if (isBackDoor)
                {
                    PowerSwitch left = FindSwitch("SubSwitch_Left");
                    PowerSwitch right = FindSwitch("SubSwitch_Right");
                    if (left != null && right != null && left.pulled && right.pulled)
                        isUnlocked = true;
                }
                else
                {
                    PowerSwitch main = FindSwitch("MainSwitch");
                    if (main != null && main.pulled) isUnlocked = true;
                }
            }

            if (!isUnlocked)
            {
                FeedbackUtil.PlayLockedClick();
                MuseumGameState.RaiseGuidance(isBackDoor
                    ? "后台门锁着：请先拉下左分闸和右分闸（不用收集展品也能拉闸）"
                    : "逃生门未开启：请先到后台拉下总电闸");
                return;
            }

            OpenDoor();
        }

        public void UnlockAndOpen()
        {
            isUnlocked = true;
            OpenDoor();
        }

        public void OpenDoor()
        {
            if (isOpen) return;
            CachePanel();
            isOpen = true;
            if (isActiveAndEnabled) _anim = StartCoroutine(AnimatePanel(true));
            FeedbackUtil.PlaySlide();
        }

        private IEnumerator AnimatePanel(bool open)
        {
            if (_panel == null) yield break;
            Vector3 from = _panel.localPosition;
            Vector3 to = _closedLocalPos + (open ? new Vector3(0f, slideDistance, 0f) : Vector3.zero);
            float dur = 0.9f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                k = k * k * (3f - 2f * k);
                _panel.localPosition = Vector3.Lerp(from, to, k);
                yield return null;
            }
            _panel.localPosition = to;
        }

        public void ResetDoor()
        {
            CachePanel();
            isUnlocked = false;
            isOpen = false;
            if (_anim != null && isActiveAndEnabled) StopCoroutine(_anim);
            if (_panel != null) _panel.localPosition = _closedLocalPos;
        }

        private static PowerSwitch FindSwitch(string objName)
        {
            GameObject go = GameObject.Find(objName);
            return go != null ? go.GetComponent<PowerSwitch>() : null;
        }
    }
}
