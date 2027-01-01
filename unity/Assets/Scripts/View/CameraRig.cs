using UnityEngine;
using UnityEngine.InputSystem;

namespace Sam11.View
{
    /// <summary>
    /// 지도를 끌어 옮기고, 휠이나 두 손가락으로 가까이 가고, 오른쪽 단추나 Q·E로 돌린다. 가까울수록 눈높이가 낮아진다.
    /// 끌거나 확대할 때는 마우스가 가리키던 땅을 붙잡아, 그 땅이 늘 마우스 끝에 있게 한다 (DC-36).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private const float Nearest = 16, Farthest = 300;

        public Ground Ground;
        public Rect Limit;

        private Camera _camera;
        private Vector3 _focus, _goal;
        private float _height, _yaw, _goalYaw, _distance = 110, _goalDistance = 110;

        /// <summary>붙잡은 땅과 그 땅이 있어야 할 화면 자리</summary>
        private Vector3? _held;
        private Vector2 _heldAt;
        private Vector3? _pressedGround;
        private Vector2 _pressed;
        private bool _pressing, _dragging;

        /// <summary>단추를 누른 뒤 끌지 않고 뗐으면 참. 고르기에 쓴다.</summary>
        public bool Clicked { get; private set; }

        /// <summary>화면 표시 위에 마우스가 있으면 조작을 받지 않는다.</summary>
        public bool Blocked;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ZoomInput.Start();
        }

        public void Look(Vector3 focus)
        {
            _goal = focus;
            _held = null;
        }

        public void Look(Vector3 focus, float yaw, float distance, bool now = false)
        {
            Look(focus);
            _goalYaw = yaw;
            _goalDistance = distance;
            if (!now) return;
            _focus = _goal;
            _yaw = _goalYaw;
            _distance = _goalDistance;
            _height = HeightAt(_focus);
            Place();
        }

        /// <summary>그곳이 화면 가장자리나 밖에 있을 때만 그리로 옮긴다. 보는 방향과 거리는 그대로 둔다.</summary>
        public void Reveal(Vector3 place, Camera camera)
        {
            Vector3 v = camera.WorldToViewportPoint(place);
            if (v.z < 0 || v.x < .2f || v.x > .8f || v.y < .28f || v.y > .82f) Look(place);
        }

        /// <summary>그 자리들이 화면의 빈 곳에 모두 보이지 않으면, 가운데가 빈 곳의 가운데에 오게 나란히 옮긴다.</summary>
        /// <param name="free">가리는 것이 없는 곳 (화면 비율)</param>
        public void Uncover(Vector3 a, Vector3 b, Rect free)
        {
            bool Seen(Vector3 p) => _camera.WorldToViewportPoint(p) is Vector3 v && v.z > 0 && free.Contains(v);
            if (Seen(a) && Seen(b)) return;
            Vector3? now = GroundAt(new Vector2(free.center.x * Screen.width, free.center.y * Screen.height));
            if (now.HasValue) Look(_focus + (a + b) / 2 - now.Value);
        }

        /// <param name="amount">양수면 가까이 간다.</param>
        /// <param name="at">붙잡을 화면 자리. 없으면 화면 가운데를 본다.</param>
        public void Zoom(float amount, Vector2? at = null)
        {
            _goalDistance = Mathf.Clamp(_goalDistance * Mathf.Exp(-amount), Nearest, Farthest);
            if (_dragging || !at.HasValue || _held.HasValue && at == _heldAt) return;
            _held = GroundAt(at.Value);
            _heldAt = at.Value;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ReadInput(dt);
            float k = 1 - Mathf.Exp(-9 * dt);
            _yaw = Mathf.LerpAngle(_yaw, _goalYaw, k);
            _distance = Mathf.Lerp(_distance, _goalDistance, _dragging ? 1 : k);
            if (!_held.HasValue) _focus = Vector3.Lerp(_focus, _goal = Inside(_goal), k);
            _height = Mathf.Lerp(_height, HeightAt(_focus), k);
            Place();
            if (!_held.HasValue) return;
            Hold(_held.Value, _heldAt);
            _goal = _focus;
            if (!_dragging && Mathf.Abs(Mathf.Log(_distance / _goalDistance)) < .002f) _held = null;
        }

        private void ReadInput(float dt)
        {
            Clicked = false;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null)
            {
                var move = new Vector3(
                    (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0), 0,
                    (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
                if (move != Vector3.zero && !_dragging) Look(_goal + Quaternion.Euler(0, _goalYaw, 0) * move * (_goalDistance * .75f * dt));
                _goalYaw += ((keys.eKey.isPressed ? 1 : 0) - (keys.qKey.isPressed ? 1 : 0)) * 90 * dt;
                float near = (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed ? 1 : 0) - (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed ? 1 : 0);
                if (near != 0) Zoom(near * 1.6f * dt);
            }
            if (mouse == null) return;
            Vector2 at = mouse.position.ReadValue();
            float zoom = ZoomInput.Take(mouse);
            if (zoom != 0 && !Blocked) Zoom(zoom, new Rect(0, 0, Screen.width, Screen.height).Contains(at) ? at : (Vector2?)null);
            if (mouse.rightButton.isPressed) _goalYaw += mouse.delta.ReadValue().x * .22f;
            ReadDrag(mouse, at);
        }

        private void ReadDrag(Mouse mouse, Vector2 at)
        {
            bool down = mouse.leftButton.isPressed || mouse.middleButton.isPressed;
            if (!Blocked && (mouse.leftButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
            {
                _pressing = true;
                _pressed = at;
                _pressedGround = GroundAt(at);
            }
            // 손이 조금 떨린 것은 누르기로 본다.
            if (_pressing && !_dragging && down && _pressedGround.HasValue && (at - _pressed).magnitude > Mathf.Max(5, Screen.height * .005f))
            {
                _dragging = true;
                _held = _pressedGround;
                _goalDistance = _distance;
            }
            if (_dragging) _heldAt = at;
            if (down) return;
            Clicked = _pressing && !_dragging && mouse.leftButton.wasReleasedThisFrame;
            if (_dragging) _held = null;
            _pressing = _dragging = false;
        }

        /// <summary>화면의 그 자리에 보이는 땅. 하늘이나 아주 먼 곳이면 null</summary>
        private Vector3? GroundAt(Vector2 at)
        {
            Ray ray = _camera.ScreenPointToRay(at);
            if (Ground != null && Ground.Raycast(ray, out Vector3 hit)) return hit;
            return null;
        }

        /// <summary>그 땅이 화면의 그 자리에 오게 시점을 옮긴다. 눈이 산을 피해 오르내리므로 몇 번 되풀이해 맞춘다.</summary>
        private void Hold(Vector3 ground, Vector2 at)
        {
            for (int i = 0; i < 4; i++)
            {
                Ray ray = _camera.ScreenPointToRay(at);
                if (ray.direction.y > -.02f) return;
                Vector3 off = ground - ray.GetPoint((ground.y - ray.origin.y) / ray.direction.y);
                off.y = 0;
                _focus = Inside(_focus + Vector3.ClampMagnitude(off, _distance * 2));
                Place();
                if (off.sqrMagnitude < 1e-4f) return;
            }
        }

        private Vector3 Inside(Vector3 p) => new Vector3(Mathf.Clamp(p.x, Limit.xMin, Limit.xMax), p.y, Mathf.Clamp(p.z, Limit.yMin, Limit.yMax));

        private float HeightAt(Vector3 p) => Ground == null ? 0 : Mathf.Max(Ground.Height(p.x, p.z), Ground.WaterLevel) + 1.5f;

        private void Place()
        {
            float zoom = Mathf.InverseLerp(Mathf.Log(Nearest), Mathf.Log(Farthest), Mathf.Log(_distance));
            float pitch = Mathf.Lerp(9, 50, Mathf.Pow(zoom, 1.15f));
            var focus = new Vector3(_focus.x, _height, _focus.z);
            Vector3 eye = focus - Quaternion.Euler(pitch, _yaw, 0) * Vector3.forward * _distance;
            if (Ground != null) eye.y = Mathf.Max(eye.y, Ground.Height(eye.x, eye.z) + 2.5f);
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
        }
    }
}
