using System.Collections;
using UnityEngine;

namespace MidnightMuseum
{
    /// <summary>
    /// 电闸交互组件：挂在 SubSwitch_Left / SubSwitch_Right / MainSwitch 根物体上。
    /// 只能拉一次；左右分闸都拉下自动解锁开启后台门；总闸开启逃生门并切换应急照明。
    /// </summary>
    public class PowerSwitch : MonoBehaviour, IInteractable
    {
        [Header("Switch Type")]
        public bool isMainBreaker;
        public bool pulled;

        [Header("FX")]
        public Material sparkMaterial;

        private Transform _handle;
        private Vector3 _handleInitPos;
        private Quaternion _handleInitRot;
        private bool _handleCached;
        private Coroutine _anim;

        public string Prompt
        {
            get
            {
                if (pulled) return isMainBreaker ? "总电闸已拉下（应急供电中）" : "分闸已拉下（已接通）";
                return isMainBreaker ? "按 E 拉下总电闸" : "按 E 拉下分闸";
            }
        }

        private void Awake()
        {
            CacheHandle();
        }

        private void CacheHandle()
        {
            if (_handleCached) return;
            Transform t = transform.Find("SwitchHandle");
            if (t != null)
            {
                _handle = t;
                _handleInitPos = t.localPosition;
                _handleInitRot = t.localRotation;
                _handleCached = true;
            }
        }

        public bool CanInteract()
        {
            return !pulled;
        }

        public void Interact()
        {
            if (pulled) return;
            CacheHandle();
            pulled = true;

            if (_anim != null) StopCoroutine(_anim);
            if (isActiveAndEnabled) _anim = StartCoroutine(AnimateHandle(false));

            Vector3 fxPos = transform.TransformPoint(0f, 0.15f, 0.25f);
            FeedbackUtil.SpawnBurst(fxPos, sparkMaterial, 28, 2.5f, false);
            FeedbackUtil.PlayBuzz();

            PowerSwitch left = FindSwitch("SubSwitch_Left");
            PowerSwitch right = FindSwitch("SubSwitch_Right");
            bool bothSubOn = left != null && right != null && left.pulled && right.pulled;

            SlidingDoor backDoor = FindDoor("BackDoor_Lock");
            SlidingDoor escapeDoor = FindDoor("EscapeDoor");

            if (isMainBreaker)
            {
                if (escapeDoor != null) escapeDoor.UnlockAndOpen();
                ApplyEmergencyLighting(true);
                MuseumGameState.RaiseToast("总闸已拉下：员工逃生门开启，馆内转入应急照明！");
            }
            else if (bothSubOn)
            {
                if (backDoor != null) backDoor.UnlockAndOpen();
                MuseumGameState.RaiseToast("左、右分闸均已拉下：后台门锁解除，通道打开！");
            }
            else
            {
                MuseumGameState.RaiseToast("分闸已接通（还需拉下另一侧分闸才能解锁后台门）");
            }
        }

        private IEnumerator AnimateHandle(bool instantReset)
        {
            if (_handle == null) yield break;
            Vector3 fromP = _handle.localPosition;
            Quaternion fromR = _handle.localRotation;
            // 把手从朝上翻转到朝下并下移，直观表现“拉下”
            Vector3 toP = new Vector3(_handleInitPos.x, _handleInitPos.y - 0.14f, _handleInitPos.z);
            Quaternion toR = Quaternion.Euler(180f, 0f, 0f) * _handleInitRot;

            float dur = 0.18f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                k = k * k * (3f - 2f * k);
                _handle.localPosition = Vector3.Lerp(fromP, toP, k);
                _handle.localRotation = Quaternion.Slerp(fromR, toR, k);
                yield return null;
            }
            _handle.localPosition = toP;
            _handle.localRotation = toR;
        }

        public void ResetSwitch()
        {
            pulled = false;
            if (_anim != null && isActiveAndEnabled) StopCoroutine(_anim);
            CacheHandle();
            if (_handle != null)
            {
                _handle.localPosition = _handleInitPos;
                _handle.localRotation = _handleInitRot;
            }
            bool anyPulled = false;
            foreach (PowerSwitch sw in FindObjectsOfType<PowerSwitch>(true))
                if (sw != null && sw.pulled) { anyPulled = true; break; }
            if (!anyPulled) ApplyEmergencyLighting(false, true);
        }

        /// <summary>总闸拉下后关闭馆内装饰照明（保留广场微光与应急灯），主月光压暗，1 秒内平滑过渡。</summary>
        public static void ApplyEmergencyLighting(bool blackout)
        {
            ApplyEmergencyLighting(blackout, false);
        }

        public static void ApplyEmergencyLighting(bool blackout, bool instant)
        {
            NightLightingController ctrl = NightLightingController.EnsureInstance();
            if (ctrl != null) ctrl.SetBlackout(blackout, instant);
        }

        private static PowerSwitch FindSwitch(string objName)
        {
            GameObject go = GameObject.Find(objName);
            return go != null ? go.GetComponent<PowerSwitch>() : null;
        }

        private static SlidingDoor FindDoor(string objName)
        {
            GameObject go = GameObject.Find(objName);
            return go != null ? go.GetComponent<SlidingDoor>() : null;
        }
    }
}
