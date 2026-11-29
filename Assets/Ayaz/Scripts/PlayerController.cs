using UnityEngine;

namespace Ayaz
{
    // Left half of the screen: virtual stick that runs Ayaz 360 degrees. Right half: drag to turn the camera.
    // Desktop: WASD + mouse drag.
    public class PlayerController : MonoBehaviour
    {
        public FollowCamera cam;
        CharacterController cc;
        int moveId = -1, lookId = -1;
        Vector2 moveStart, move, lookLast;
        float yVel;

        void Awake() { cc = GetComponent<CharacterController>(); }

        void Update()
        {
            ReadTouches();
            Vector2 input = move;
            if (input.sqrMagnitude < 0.0001f)
                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (Input.GetMouseButton(0) && Input.touchCount == 0)
                cam.yaw += Input.GetAxis("Mouse X") * 3f;
            input = Vector2.ClampMagnitude(input, 1f);

            Vector3 fwd = Quaternion.Euler(0, cam.yaw, 0) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0, cam.yaw, 0) * Vector3.right;
            Vector3 dir = fwd * input.y + right * input.x;
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, Time.deltaTime * 10f);
                cam.yaw = Mathf.LerpAngle(cam.yaw, transform.eulerAngles.y, Time.deltaTime * 2f);
            }
            yVel = cc.isGrounded ? -1f : yVel - 20f * Time.deltaTime;
            cc.Move((dir * 4.8f + Vector3.up * yVel) * Time.deltaTime);
        }

        void ReadTouches()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool left = t.position.x < Screen.width * 0.5f;
                if (t.phase == TouchPhase.Began)
                {
                    if (left && moveId < 0) { moveId = t.fingerId; moveStart = t.position; }
                    else if (!left && lookId < 0) { lookId = t.fingerId; lookLast = t.position; }
                }
                if (t.fingerId == moveId)
                {
                    move = Vector2.ClampMagnitude((t.position - moveStart) / (Screen.height * 0.08f), 1f);
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { moveId = -1; move = Vector2.zero; }
                }
                if (t.fingerId == lookId)
                {
                    cam.yaw += (t.position.x - lookLast.x) * 180f / Screen.width;
                    lookLast = t.position;
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookId = -1;
                }
            }
        }
    }
}
