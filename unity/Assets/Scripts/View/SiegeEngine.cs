using UnityEngine;

namespace Sam11.View
{
    /// <summary>
    /// 부대가 밀고 다니는 충차나 정란 한 대 (규칙서 RL-420, RL-421, DC-52). 바퀴는 간 거리만큼 구르고, 통나무는 밧줄에 매달려 흔들린다.
    /// 모델과 길이는 art/engine.py와 같다.
    /// </summary>
    public sealed class SiegeEngine
    {
        /// <summary>한 번 들이받고 다음에 들이받을 때까지의 시간과, 그 가운데 부딪치는 때</summary>
        private const float Beat = 1.5f, Impact = 1f;
        private const float Rope = 1.55f, Floor = 9.0f, Crash = 1.6f;
        /// <summary>충차의 가운데에서, 끝까지 내지른 통나무의 머리까지</summary>
        public const float RamReach = 5.6f;

        private readonly Ground _ground;
        private readonly Mesh _body, _axle, _log;
        private readonly bool _ram;
        private readonly float _wheel, _axleAt;
        private Vector2 _at;
        private float _yaw, _rolled, _swing, _striking = -1, _broken = -1;
        private Matrix4x4 _place;

        /// <summary>부대 안에서 선 자리 (x는 오른쪽, y는 앞)</summary>
        public Vector2 Slot { get; set; }
        public bool Rolling { get; private set; }
        public bool Broken => _broken >= 0;
        /// <summary>다 무너져 사라졌는지</summary>
        public bool Gone => _broken >= Crash;
        /// <summary>움직이는 것이 있어 다음 순간에 또 그려야 하는지</summary>
        public bool Busy => Rolling || Broken || _striking >= 0 || Mathf.Abs(_swing) > .002f;
        public float Yaw => _yaw;

        public SiegeEngine(bool ram, Ground ground, Art art)
        {
            string name = ram ? "engine_ram" : "engine_belfry";
            _ground = ground;
            _ram = ram;
            _body = art.Mesh(name);
            _axle = art.Mesh(name + "_axle");
            if (ram) _log = art.Mesh(name + "_log");
            _wheel = ram ? .62f : .80f;
            _axleAt = ram ? 2.0f : 1.6f;
        }

        /// <summary>병기에 딸린 병사들의 자리. 충차는 지붕 밑에서 밀고, 정란은 마루에서 쏜다.</summary>
        public static Vector3[] Crew(bool ram)
        {
            var crew = new Vector3[ram ? 6 : 12];
            for (int i = 0; i < crew.Length; i++)
                crew[i] = ram ? new Vector3(i % 2 == 0 ? -.62f : .62f, 0, -2 + i / 2 * 2f) : new Vector3((i % 4 - 1.5f) * 1.0f, Floor, 1.35f - i / 4 * 1.15f);
            return crew;
        }

        public Vector3 On(Vector3 crew) => _place.MultiplyPoint3x4(crew);

        /// <summary>바로 그 자리에 놓는다.</summary>
        public void Put(Vector2 at, float yaw)
        {
            _at = at;
            _yaw = yaw;
            Settle();
        }

        /// <summary>통나무로 들이받기 시작하거나 멈춘다.</summary>
        public void Strike(bool on)
        {
            if (!_ram || on == _striking >= 0) return;
            _striking = on ? 0 : -1;
        }

        public void Break() => _broken = Mathf.Max(0, _broken);

        public void Update(float dt, Vector2 to, float yaw, float speed)
        {
            if (Broken) _broken += dt;
            else
            {
                Vector2 before = _at, way = to - _at;
                _at = Vector2.MoveTowards(_at, to, speed * dt);
                Rolling = (_at - before).sqrMagnitude > 1e-8f;
                if (way.magnitude > 4) yaw = Mathf.Atan2(way.x, way.y);
                float turn = Mathf.DeltaAngle(_yaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                _yaw += Mathf.Clamp(turn, -2.6f * dt, 2.6f * dt);
                Rolling |= Mathf.Abs(turn) > .01f;
                _rolled += Vector2.Dot(_at - before, new Vector2(Mathf.Sin(_yaw), Mathf.Cos(_yaw))) / _wheel;
            }
            if (_striking >= 0) _striking += dt;
            _swing = _striking >= 0 ? Blow(_striking % Beat) : Mathf.MoveTowards(_swing, 0, dt * 1.8f);
            Settle();
        }

        /// <summary>천천히 뒤로 당겼다가 놓고, 부딪치면 되튄다.</summary>
        private static float Blow(float t)
        {
            const float let = .72f;
            if (t < let) return -1.05f * Mathf.SmoothStep(0, 1, t / let);
            if (t < Impact) return Mathf.Lerp(-1.05f, 1.0f, Mathf.Pow((t - let) / (Impact - let), 1.7f));
            return Mathf.SmoothStep(1.0f, 0, (t - Impact) / (Beat - Impact));
        }

        /// <summary>땅의 기울기에 맞춰 세운다. 부서지면 옆으로 기울며 주저앉는다.</summary>
        private void Settle()
        {
            Vector2 ahead = new Vector2(Mathf.Sin(_yaw), Mathf.Cos(_yaw)), side = new Vector2(ahead.y, -ahead.x);
            Vector3 On(Vector2 p) => _ground.On(p.x, p.y);
            Vector3 front = On(_at + ahead * 2), back = On(_at - ahead * 2), right = On(_at + side * 1.8f), left = On(_at - side * 1.8f);
            Vector3 forward = front - back, up = Vector3.Cross(forward, right - left).normalized;
            Vector3 at = (front + back + right + left) / 4;
            Quaternion turn = Quaternion.LookRotation(forward, up);
            if (Broken)
            {
                float fall = Mathf.Clamp01(_broken / Crash);
                fall *= fall;
                turn *= Quaternion.Euler(0, 0, fall * (_ram ? 22 : 64));
                at.y -= fall * fall * (_ram ? 4.2f : 5.5f);
            }
            _place = Matrix4x4.TRS(at, turn, Vector3.one);
        }

        public void Draw(RenderParams parameters)
        {
            Graphics.RenderMesh(parameters, _body, 0, _place);
            if (_log != null)
            {
                float angle = Mathf.Asin(Mathf.Clamp(_swing / Rope, -1, 1));
                Graphics.RenderMesh(parameters, _log, 0, _place * Matrix4x4.Translate(new Vector3(0, Rope * (1 - Mathf.Cos(angle)), _swing)));
            }
            for (int k = -1; k <= 1; k += 2)
                Graphics.RenderMesh(parameters, _axle, 0, _place * Matrix4x4.TRS(new Vector3(0, _wheel, k * _axleAt), Quaternion.Euler(_rolled * Mathf.Rad2Deg, 0, 0), Vector3.one));
        }
    }
}
