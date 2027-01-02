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
        public const float Farthest = 15800;
        /// <summary>이보다 멀면 전투 화면 대신 전국 지도다.</summary>
        public const float Wide = 620;
        /// <summary>전장 밖은 땅이 거칠고 싸울 부대도 없으므로, 성 하나가 화면을 채울 만큼까지만 가까이 간다.</summary>
        public const float Outside = 320;
        private const float Nearest = 16;

        public Continent Ground;
        /// <summary>전장. 싸움이 없으면 null이고, 늘 전국을 본다.</summary>
        public Rect? Limit;
        /// <summary>전국 지도</summary>
        public Rect World;
        /// <summary>끝까지 물러났을 때 보는 자리</summary>
        public Vector3 Whole;
        /// <summary>전장을 처음 볼 때의 자리</summary>
        public Vector3 Home;

        public float Distance => _distance;

        /// <summary>지금 가고 있는 곳. 잠시 다른 곳을 보았다가 돌아올 때 쓴다.</summary>
        public (Vector3 Focus, float Yaw, float Distance) Goal => (_goal, _goalYaw, _goalDistance);

        /// <summary>전투가 아니라 전국을 보고 있는지. 멀리 물러났거나, 전장이 아닌 곳을 본다.</summary>
        public bool Away => _distance > Wide || !InField(_focus, 60 + _distance * .25f);

        private bool InField(Vector3 p, float margin) => Limit is Rect field
            && new Rect(field.x - margin, field.y - margin, field.width + margin * 2, field.height + margin * 2).Contains(new Vector2(p.x, p.z));

        private Camera _eye;
        /// <summary>다른 부품이 Awake에서 먼저 부를 수 있어 처음 쓸 때 찾는다.</summary>
        private Camera _camera => _eye != null ? _eye : _eye = GetComponent<Camera>();
        private Vector3 _focus, _goal;
        /// <summary>눈이 따라가는 빠르기. 먼 곳으로 날아갈 때만 느리다.</summary>
        private float _rate = 9;
        /// <summary>부딪칠 때 흔들리는 세기. 금세 잦아든다.</summary>
        private float _shake;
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
            ZoomInput.Start();
        }

        /// <summary>전장과 전국 지도 사이처럼 먼 곳을 천천히 오간다.</summary>
        public void Fly(Vector3 focus, float yaw, float distance)
        {
            Look(focus, yaw, distance);
            _rate = 3.2f;
        }

        public void Look(Vector3 focus)
        {
            _rate = 9;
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

        /// <summary>전법이 부딪치는 순간 화면을 조금 흔든다 (DC-57).</summary>
        public void Shake(float power) => _shake = Mathf.Max(_shake, power);

        /// <summary>그곳이 화면 가장자리나 밖에 있을 때만 그리로 옮긴다. 보는 방향과 거리는 그대로 둔다. 전국을 볼 때는 옮기지 않는다.</summary>
        public void Reveal(Vector3 place, Camera camera)
        {
            if (Away || _goalDistance > Wide) return;
            Vector3 v = camera.WorldToViewportPoint(place);
            if (v.z < 0 || v.x < .2f || v.x > .8f || v.y < .28f || v.y > .72f) Look(place); // 위쪽은 이름표와 떠오르는 글자의 자리를 남긴다.
        }

        /// <summary>그 자리들이 화면의 빈 곳에 모두 보이지 않으면, 가운데가 빈 곳의 가운데에 오게 나란히 옮긴다.</summary>
        /// <param name="free">가리는 것이 없는 곳 (화면 비율)</param>
        public void Uncover(Vector3 a, Vector3 b, Rect free)
        {
            bool Seen(Vector3 p) => _camera.WorldToViewportPoint(p) is Vector3 v && v.z > 0 && free.Contains(v);
            if (Away || _goalDistance > Wide || Seen(a) && Seen(b)) return;
            Vector3? now = GroundAt(new Vector2(free.center.x * Screen.width, free.center.y * Screen.height));
            if (now.HasValue) Look(_focus + (a + b) / 2 - now.Value);
        }

        /// <param name="amount">양수면 가까이 간다.</param>
        /// <param name="at">붙잡을 화면 자리. 없으면 화면 가운데를 본다.</param>
        public void Zoom(float amount, Vector2? at = null)
        {
            _rate = 9;
            if (!_dragging && at.HasValue && !(_held.HasValue && at == _heldAt))
            {
                _held = GroundAt(at.Value);
                _heldAt = at.Value;
            }
            Vector3 aim = _held ?? _goal;
            _goalDistance = Mathf.Clamp(_goalDistance * Mathf.Exp(-amount), InField(aim, 60) ? Nearest : Mathf.Min(Outside, _goalDistance), Farthest);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ReadInput(dt);
            Step(dt);
        }

        /// <summary>시점을 시간만큼 목적지로 옮긴다. 시험에서는 이것만 불러 시간을 흘린다.</summary>
        public void Step(float dt)
        {
            float k = 1 - Mathf.Exp(-_rate * dt);
            _shake *= Mathf.Exp(-7 * dt);
            _yaw = Mathf.LerpAngle(_yaw, _goalYaw, k);
            // 확대와 축소는 비율로 바뀌어야 고르게 느껴진다.
            _distance = _dragging ? _goalDistance : _distance * Mathf.Pow(_goalDistance / _distance, k);
            if (!_held.HasValue) _focus = Vector3.Lerp(_focus, _goal = Inside(_goal, _goalDistance), k);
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
                if (move != Vector3.zero && !_dragging) Look(_goal + Quaternion.Euler(0, Mathf.LerpAngle(_goalYaw, 0, North), 0) * move * (_goalDistance * .75f * dt));
                _goalYaw += ((keys.eKey.isPressed ? 1 : 0) - (keys.qKey.isPressed ? 1 : 0)) * 90 * dt * (1 - North);
                float near = (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed ? 1 : 0) - (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed ? 1 : 0);
                if (near != 0) Zoom(near * 1.6f * dt);
            }
            if (mouse == null) return;
            Vector2 at = mouse.position.ReadValue();
            float zoom = ZoomInput.Take(mouse);
            if (zoom != 0 && !Blocked) Zoom(zoom, new Rect(0, 0, Screen.width, Screen.height).Contains(at) ? at : (Vector2?)null);
            if (mouse.rightButton.isPressed) _goalYaw += mouse.delta.ReadValue().x * .22f * (1 - North);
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
                _focus = Inside(_focus + Vector3.ClampMagnitude(off, _distance * 2), _distance);
                Place();
                if (off.sqrMagnitude < 1e-4f) return;
            }
        }

        /// <summary>볼 수 있는 곳 안으로 당긴다. 가까이서는 전장을, 멀리서는 전국을 벗어나지 않고, 멀수록 지도의 가운데에 머문다.</summary>
        /// <param name="distance">보는 거리. 날아가는 중에 목적지를 잃지 않게, 목적지는 도착했을 때의 거리로 잰다.</param>
        private Vector3 Inside(Vector3 p, float distance)
        {
            float extra = Mathf.Max(0, distance - 120) * 2;
            Rect r;
            if (Limit is Rect field && distance < Outside * .98f) r = new Rect(field.x - extra, field.y - extra, field.width + extra * 2, field.height + extra * 2);
            else
            {
                float t = distance / Farthest;
                r = Rect.MinMaxRect(Mathf.Lerp(World.xMin, Whole.x, t), Mathf.Lerp(World.yMin, Whole.z, t), Mathf.Lerp(World.xMax, Whole.x, t), Mathf.Lerp(World.yMax, Whole.z, t));
            }
            return new Vector3(Mathf.Clamp(p.x, r.xMin, r.xMax), p.y, Mathf.Clamp(p.z, r.yMin, r.yMax));
        }

        private float HeightAt(Vector3 p) => Ground == null ? 0 : Mathf.Max(Ground.Height(p.x, p.z), View.Ground.WaterLevel) + 1.5f;

        private float Zoomed(float from, float to) => Mathf.InverseLerp(Mathf.Log(from), Mathf.Log(to), Mathf.Log(_distance));

        /// <summary>북쪽을 위로 세우는 정도. 전국을 볼 때는 1이라 돌리지 못한다.</summary>
        private float North => Mathf.SmoothStep(0, 1, Zoomed(300, Farthest) * 2);

        private void Place()
        {
            float pitch = Mathf.Lerp(9, 50, Mathf.Pow(Zoomed(Nearest, 300), 1.15f)) + 19 * Zoomed(300, Farthest);
            float yaw = Mathf.LerpAngle(_yaw, 0, North);
            _camera.nearClipPlane = Mathf.Max(.5f, _distance * .012f);
            _camera.farClipPlane = Mathf.Max(1600, _distance * 3.2f);
            var focus = new Vector3(_focus.x, _height, _focus.z);
            Vector3 eye = focus - Quaternion.Euler(pitch, yaw, 0) * Vector3.forward * _distance;
            if (Ground != null) eye.y = Mathf.Max(eye.y, Ground.Height(eye.x, eye.z) + 2.5f);
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
            if (_shake < .01f || Away) return;
            float now = Time.unscaledTime * 31;
            transform.position += (transform.right * Mathf.Sin(now) + transform.up * Mathf.Sin(now * 1.37f + 1)) * (_shake * _distance * .006f);
        }
    }
}
