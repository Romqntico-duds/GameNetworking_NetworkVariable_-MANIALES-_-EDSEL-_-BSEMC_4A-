using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    public Transform Target;

    private void LateUpdate()
    {
        Vector3 focus = Target != null ? Target.position : Vector3.zero;
        Vector3 desired = focus + new Vector3(0f, 9f, -11f);
        transform.position = Vector3.Lerp(transform.position, desired, 6f * Time.deltaTime);
        transform.LookAt(focus + Vector3.up * 0.9f);
    }
}
