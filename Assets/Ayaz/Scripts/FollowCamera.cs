using UnityEngine;

namespace Ayaz
{
    // Over-the-shoulder follow camera with wall avoidance.
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public float yaw, pitch = 12f, distance = 3.1f, height = 1.65f, side = 0.25f;
        float curDist = 3.1f;

        void LateUpdate()
        {
            if (target == null) return;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = target.position + Vector3.up * height + rot * Vector3.right * side;
            Vector3 back = rot * Vector3.back;
            float want = distance;
            if (Physics.SphereCast(pivot, 0.25f, back, out RaycastHit hit, distance))
                want = Mathf.Max(0.6f, hit.distance - 0.1f);
            curDist = want < curDist ? want : Mathf.Lerp(curDist, want, Time.deltaTime * 3f);
            transform.position = pivot + back * curDist;
            transform.rotation = rot;
        }
    }
}
