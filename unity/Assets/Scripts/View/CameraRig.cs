using UnityEngine;
using UnityEngine.InputSystem;

namespace Sam11.View
{
    /// <summary>
    /// 끌거나 WASD로 옮기고, 휠로 가까이 가고, 오른쪽 단추나 Q·E로 돌린다. 가까울수록 눈높이가 낮아진다.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private const float Nearest = 16, Farthest = 300;

        public Ground Ground;
        public Rect Limit;

        private Vector3 _focus, _goal;
        private float _yaw, _goalYaw, _distance = 110, _goalDistance = 110;
        private Vector2 _pressed;
        private bool _dragging;

        /// <summary>단추를 누른 뒤 끌지 않고 뗐으면 참. 고르기에 쓴다.</summary>
        public bool Clicked { get; private set; }

        /// <summary>화면 표시 위에 마우스가 있으면 조작을 받지 않는다.</summary>
        public bool Blocked;

        public void Look(Vector3 focus) => _goal = focus;

        public void Look(Vector3 focus, float yaw, float distance, bool now = false)
        {
            _goal = focus;
            _goalYaw = yaw;
            _goalDistance = distance;
            if (!now) return;
            _focus = _goal;
            _yaw = _goalYaw;
            _distance = _goalDistance;
            Place();
        }

        /// <summary>그곳이 화면 가장자리나 밖에 있을 때만 그리로 옮긴다. 보는 방향과 거리는 그대로 둔다.</summary>
        public void Reveal(Vector3 place, Camera camera)
        {
            Vector3 v = camera.WorldToViewportPoint(place);
            if (v.z < 0 || v.x < .2f || v.x > .8f || v.y < .28f || v.y > .82f) _goal = place;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ReadInput(dt);
            _goal.x = Mathf.Clamp(_goal.x, Limit.xMin, Limit.xMax);
            _goal.z = Mathf.Clamp(_goal.z, Limit.yMin, Limit.yMax);
            float k = 1 - Mathf.Exp(-9 * dt);
            _focus = Vector3.Lerp(_focus, _goal, k);
            _yaw = Mathf.LerpAngle(_yaw, _goalYaw, k);
            _distance = Mathf.Lerp(_distance, _goalDistance, k);
            Place();
        }

        private void ReadInput(float dt)
        {
            Clicked = false;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            Quaternion turn = Quaternion.Euler(0, _goalYaw, 0);
            if (keys != null)
            {
                var move = new Vector3(
                    (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0), 0,
                    (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
                _goal += turn * move * (_goalDistance * .75f * dt);
                _goalYaw += ((keys.eKey.isPressed ? 1 : 0) - (keys.qKey.isPressed ? 1 : 0)) * 90 * dt;
            }
            if (mouse == null) return;
            Vector2 delta = mouse.delta.ReadValue();
            if (!Blocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0) _goalDistance = Mathf.Clamp(_goalDistance * Mathf.Exp(-Mathf.Clamp(scroll, -4, 4) * .07f), Nearest, Farthest);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    _pressed = mouse.position.ReadValue();
                    _dragging = true;
                }
            }
            if (mouse.rightButton.isPressed) _goalYaw += delta.x * .22f;
            bool pan = mouse.middleButton.isPressed
                       || _dragging && mouse.leftButton.isPressed && (mouse.position.ReadValue() - _pressed).magnitude > 6;
            if (pan) _goal -= turn * new Vector3(delta.x, 0, delta.y) * (_goalDistance * .9f / Screen.height);
            if (_dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                Clicked = (mouse.position.ReadValue() - _pressed).magnitude <= 6;
                _dragging = false;
            }
        }

        private void Place()
        {
            float zoom = Mathf.InverseLerp(Mathf.Log(Nearest), Mathf.Log(Farthest), Mathf.Log(_distance));
            float pitch = Mathf.Lerp(9, 50, Mathf.Pow(zoom, 1.15f));
            Vector3 focus = _focus;
            if (Ground != null) focus.y = Mathf.Max(Ground.Height(focus.x, focus.z), Ground.WaterLevel) + 1.5f;
            Quaternion look = Quaternion.Euler(pitch, _yaw, 0);
            Vector3 eye = focus - look * Vector3.forward * _distance;
            if (Ground != null) eye.y = Mathf.Max(eye.y, Ground.Height(eye.x, eye.z) + 2.5f);
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
        }
    }
}
