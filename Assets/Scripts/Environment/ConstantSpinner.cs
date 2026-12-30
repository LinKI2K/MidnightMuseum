using UnityEngine;

/// <summary>
/// 让物体绕自身轴匀速旋转，且不改变位置。
/// </summary>
public class ConstantSpinner : MonoBehaviour
{
    [Tooltip("旋转轴（物体本地坐标），默认绕自身 Y 轴旋转")]
    public Vector3 localAxis = Vector3.up;

    [Tooltip("角速度（度/秒）")]
    public float degreesPerSecond = 180f;

    [Tooltip("勾选后不受 Time.timeScale 影响")]
    public bool useUnscaledTime = false;

    private void Update()
    {
        if (localAxis.sqrMagnitude < 1e-8f || Mathf.Approximately(degreesPerSecond, 0f))
        {
            return;
        }

        float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        transform.Rotate(localAxis.normalized, degreesPerSecond * deltaTime, Space.Self);
    }
}