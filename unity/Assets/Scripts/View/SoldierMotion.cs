using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;

namespace Sam11.View
{
    public enum Act { Idle, Guard, March, Attack, Fall }

    public struct Clip
    {
        public int Start, Frames;
        public float Rate;
    }

    /// <summary>
    /// 병사와 말의 동작을 계산해 텍스처 한 장으로 굽는다. 한 줄이 한 순간이고, 뼈 하나가 점 세 개(3×4 행렬)다.
    /// 발과 손이 닿을 곳만 정하면 무릎과 팔꿈치는 길이에 맞춰 풀린다. 쉬는 자세는 art/soldier.py의 RIG와 같다.
    /// </summary>
    public sealed class SoldierMotion
    {
        private const int Bones = 27;

        private const int Pelvis = 0, Chest = 1, Head = 2, RightArm = 3, LeftArm = 5, RightLeg = 7, LeftLeg = 9,
            Weapon = 11, Offhand = 12, HorseBody = 13, HorseNeck = 14, HorseHead = 15, FrontRight = 16, FrontLeft = 18,
            HindRight = 20, HindLeft = 23, Tail = 26;

        private readonly Vector3 _pelvis, _chest, _head, _saddle, _neck, _horseHead, _tail;
        private readonly Vector3[] _arm, _leg, _front, _hind;
        private readonly List<Color> _pixels = new List<Color>();
        private readonly Dictionary<(Branch, Act), Clip> _clips = new Dictionary<(Branch, Act), Clip>();
        private readonly Matrix4x4[] _pose = new Matrix4x4[Bones];

        public Texture2D Texture { get; }

        public Clip this[Branch branch, Act act] => _clips[(branch, act)];

        public SoldierMotion()
        {
            JsonValue rig = JsonValue.Parse(Resources.Load<TextAsset>("rig").text);
            // Blender의 (앞, 왼쪽, 위)를 Unity의 (오른쪽, 위, 앞)으로 바꾼다.
            Vector3 Point(JsonValue v)
            {
                float[] p = v.Items.Select(i => (float)i.AsDouble).ToArray();
                return new Vector3(-p[1], p[2], p[0]);
            }
            Vector3[] Chain(string name) => rig[name].Items.Select(Point).ToArray();
            _pelvis = Point(rig["pelvis"]);
            _chest = Point(rig["chest"]);
            _head = Point(rig["head"]);
            _saddle = Point(rig["saddle"]);
            _neck = Point(rig["neck"]);
            _horseHead = Point(rig["horseHead"]);
            _tail = Point(rig["tail"]);
            _arm = Chain("arm");
            _leg = Chain("leg");
            _front = Chain("front");
            _hind = Chain("hind");

            foreach (Branch branch in new[] { Branch.Spear, Branch.Halberd, Branch.Sword, Branch.Bow })
            {
                Bake(branch, Act.Idle, 60, 20, t => Stand(branch, t, false));
                Bake(branch, Act.Guard, 48, 24, t => Stand(branch, t, true));
                Bake(branch, Act.March, 32, 30, t => Walk(branch, t));
                Bake(branch, Act.Attack, branch == Branch.Bow ? 120 : 44, 30, t => Strike(branch, t));
                Bake(branch, Act.Fall, 24, 30, t => Fall(branch, t * 24 / 23));
            }
            Bake(Branch.Cavalry, Act.Idle, 90, 20, t => Ride(t, 0, 0));
            Bake(Branch.Cavalry, Act.Guard, 90, 20, t => Ride(t, 0, .6f));
            Bake(Branch.Cavalry, Act.March, 20, 30, t => Ride(t, 1, 0));
            Bake(Branch.Cavalry, Act.Attack, 20, 30, t => Ride(t, 1, 1));
            Bake(Branch.Cavalry, Act.Fall, 24, 30, t => Topple(t * 24 / 23));

            Texture = new Texture2D(Bones * 3, _pixels.Count / (Bones * 3), TextureFormat.RGBAFloat, false, true)
                { filterMode = FilterMode.Point, name = "병사 동작" };
            Texture.SetPixels(_pixels.ToArray());
            Texture.Apply(false, true);
        }

        private void Bake(Branch branch, Act act, int frames, float rate, Action<float> pose)
        {
            _clips[(branch, act)] = new Clip { Start = _pixels.Count / (Bones * 3), Frames = frames, Rate = rate };
            for (int f = 0; f < frames; f++)
            {
                for (int i = 0; i < Bones; i++) _pose[i] = Matrix4x4.identity;
                pose((float)f / frames);
                foreach (Matrix4x4 m in _pose)
                    for (int row = 0; row < 3; row++) _pixels.Add(m.GetRow(row));
            }
        }

        // ── 몸을 놓는 도구 ─────────────────────────────

        private static Matrix4x4 Pivot(Vector3 rest, Vector3 at, Quaternion turn) =>
            Matrix4x4.TRS(at, turn, Vector3.one) * Matrix4x4.Translate(-rest);

        private static Vector3 Side(Vector3 v, bool right) => right ? new Vector3(-v.x, v.y, v.z) : v;

        /// <summary>뼈 하나를 a→b로 놓는다.</summary>
        private void Bone(int bone, Vector3 restA, Vector3 restB, Vector3 a, Vector3 b, Quaternion parent)
        {
            Quaternion turn = Quaternion.FromToRotation(parent * (restB - restA), b - a) * parent;
            _pose[bone] = Pivot(restA, a, turn);
        }

        /// <summary>두 마디 팔다리. 끝이 target에 닿게 하고 pole 쪽으로 굽힌다.</summary>
        private void Limb(int bone, Vector3[] rest, bool right, Vector3 root, Vector3 target, Vector3 pole, Quaternion parent, int from = 0)
        {
            Vector3 a = Side(rest[from], right), b = Side(rest[from + 1], right), c = Side(rest[from + 2], right);
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            Vector3 d = target - root;
            float length = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + .01f, l1 + l2 - .002f);
            Vector3 axis = d.normalized;
            target = root + axis * length;
            float along = (l1 * l1 - l2 * l2 + length * length) / (2 * length);
            Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            Vector3 joint = root + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along));
            Bone(bone, a, b, root, joint, parent);
            Bone(bone + 1, b, c, joint, target, parent);
        }

        private struct Body
        {
            public Vector3 Hips;
            public Quaternion HipTurn, ChestTurn, HeadTurn;
            public Vector3 RightFoot, LeftFoot;
            public Vector3 Weapon;
            public Quaternion WeaponTurn;
            public Vector3 RightHand, LeftHand;
            public Vector3 KneePole;
        }

        private static Body Upright() => new Body
        {
            Hips = new Vector3(0, .935f, 0), HipTurn = Quaternion.identity, ChestTurn = Quaternion.identity,
            HeadTurn = Quaternion.identity, RightFoot = new Vector3(.13f, .08f, -.05f), LeftFoot = new Vector3(-.13f, .08f, .07f),
            WeaponTurn = Quaternion.identity, KneePole = Vector3.forward,
        };

        private void Apply(Body b)
        {
            _pose[Pelvis] = Pivot(_pelvis, b.Hips, b.HipTurn);
            Vector3 chest = _pose[Pelvis].MultiplyPoint3x4(_chest);
            _pose[Chest] = Pivot(_chest, chest, b.ChestTurn);
            _pose[Head] = Pivot(_head, _pose[Chest].MultiplyPoint3x4(_head), b.HeadTurn);
            _pose[Weapon] = Matrix4x4.TRS(b.Weapon, b.WeaponTurn, Vector3.one);
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 0;
                Vector3 shoulder = _pose[Chest].MultiplyPoint3x4(Side(_arm[0], right));
                Limb(right ? RightArm : LeftArm, _arm, right, shoulder, right ? b.RightHand : b.LeftHand,
                    b.ChestTurn * new Vector3(right ? .55f : -.55f, -.8f, -.45f), b.ChestTurn);
                Vector3 hip = _pose[Pelvis].MultiplyPoint3x4(Side(_leg[0], right));
                Limb(right ? RightLeg : LeftLeg, _leg, right, hip, right ? b.RightFoot : b.LeftFoot,
                    b.KneePole + new Vector3(right ? .15f : -.15f, 0, 0), b.HipTurn);
            }
        }

        private static float Wave(float t, float phase = 0) => Mathf.Sin((t + phase) * Mathf.PI * 2);

        private static float Ease(float a, float b, float t)
        {
            t = Mathf.Clamp01((t - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        /// <summary>a에서 b까지 오르고 c에서 d까지 내려온다.</summary>
        private static float Pulse(float a, float b, float c, float d, float t) => Ease(a, b, t) * (1 - Ease(c, d, t));

        private static void Hold(ref Body b, Vector3 at, Quaternion turn, float right, float left)
        {
            b.Weapon = at;
            b.WeaponTurn = turn;
            b.RightHand = at + turn * new Vector3(0, 0, right);
            b.LeftHand = at + turn * new Vector3(0, 0, left);
        }

        private void Shield(ref Body b, Vector3 at, Quaternion turn)
        {
            _pose[Offhand] = Matrix4x4.TRS(at, turn, Vector3.one);
            b.LeftHand = at - turn * new Vector3(0, .02f, .06f);
        }

        // ── 보병 ─────────────────────────────

        private void Stand(Branch branch, float t, bool ready)
        {
            Body b = Upright();
            float breath = Wave(t) * .006f;
            b.Hips.y += breath;
            b.HeadTurn = Quaternion.Euler(0, Wave(t, .3f) * (ready ? 3 : 9), 0);
            if (ready) Brace(ref b, breath);
            switch (branch)
            {
                case Branch.Spear:
                case Branch.Halberd:
                    if (ready) Hold(ref b, new Vector3(.20f, 1.02f + breath, .10f), Quaternion.Euler(branch == Branch.Spear ? -7 : -32, -7, 0), -.38f, .34f);
                    else
                    {
                        Hold(ref b, new Vector3(.33f, .97f, .14f), Quaternion.Euler(-88 + Wave(t, .2f), 0, 0), .18f, 0);
                        b.LeftHand = new Vector3(-.27f, .84f, .08f);
                    }
                    break;
                case Branch.Sword:
                    b.Weapon = ready ? new Vector3(.34f, 1.08f + breath, .20f) : new Vector3(.30f, .84f, .10f);
                    b.WeaponTurn = Quaternion.Euler(ready ? -48 : 28, ready ? -12 : 4, 0);
                    b.RightHand = b.Weapon;
                    Shield(ref b, ready ? new Vector3(-.12f, 1.10f + breath, .40f) : new Vector3(-.32f, .92f, .18f), Quaternion.Euler(0, ready ? 4 : -34, 0));
                    break;
                case Branch.Bow:
                    Hold(ref b, ready ? new Vector3(.10f, 1.30f + breath, .26f) : new Vector3(.12f, 1.02f, .22f),
                        Quaternion.Euler(ready ? -6 : 26, ready ? -4 : -24, 0), -.06f, .22f);
                    break;
            }
            Apply(b);
        }

        private static void Brace(ref Body b, float breath)
        {
            b.Hips = new Vector3(0, .87f + breath, -.02f);
            b.HipTurn = Quaternion.Euler(3, 16, 0);
            b.ChestTurn = Quaternion.Euler(9, 24, 0);
            b.LeftFoot = new Vector3(-.14f, .08f, .30f);
            b.RightFoot = new Vector3(.17f, .08f, -.27f);
        }

        private void Walk(Branch branch, float t)
        {
            Body b = Upright();
            Vector3 Foot(float phase, float side)
            {
                float p = Mathf.Repeat(t + phase, 1);
                float z = p < .58f ? Mathf.Lerp(.34f, -.34f, p / .58f) : Mathf.Lerp(-.34f, .34f, Ease(.58f, 1, p));
                float y = p < .58f ? 0 : Mathf.Sin((p - .58f) / .42f * Mathf.PI) * .15f;
                return new Vector3(side, .08f + y, z);
            }
            b.LeftFoot = Foot(0, -.10f);
            b.RightFoot = Foot(.5f, .10f);
            b.Hips.y = .905f + Mathf.Cos(t * Mathf.PI * 4) * .018f;
            b.HipTurn = Quaternion.Euler(3, Wave(t, .2f) * 7, 0);
            b.ChestTurn = Quaternion.Euler(6, -Wave(t, .2f) * 6, 0);
            b.LeftHand = new Vector3(-.28f, .92f, .05f - Wave(t, .25f) * .20f);
            float sway = Wave(t * 2) * .012f;
            switch (branch)
            {
                case Branch.Spear:
                case Branch.Halberd:
                    Vector3 free = b.LeftHand;
                    Hold(ref b, new Vector3(.24f, 1.12f + sway, .16f), Quaternion.Euler(-74, -5, 0), .02f, 0);
                    b.LeftHand = free;
                    break;
                case Branch.Sword:
                    b.Weapon = new Vector3(.30f, .90f + sway, .14f);
                    b.WeaponTurn = Quaternion.Euler(-16, 0, 0);
                    b.RightHand = b.Weapon;
                    Shield(ref b, new Vector3(-.26f, 1.04f + sway, .28f), Quaternion.Euler(0, -18, 0));
                    break;
                case Branch.Bow:
                    Hold(ref b, new Vector3(.10f, 1.04f + sway, .24f), Quaternion.Euler(-34, -36, 0), -.06f, .20f);
                    break;
            }
            Apply(b);
        }

        private void Strike(Branch branch, float t)
        {
            Body b = Upright();
            Brace(ref b, 0);
            switch (branch)
            {
                case Branch.Spear:
                {
                    float back = Pulse(0, .22f, .24f, .36f, t), thrust = Pulse(.24f, .36f, .46f, .82f, t);
                    b.Hips += new Vector3(0, -.03f * thrust, .13f * thrust - .06f * back);
                    b.ChestTurn = Quaternion.Euler(9 + 9 * thrust, 24 - 30 * thrust + 10 * back, 0);
                    Hold(ref b, new Vector3(.19f, 1.04f + .10f * thrust, .10f - .24f * back + .46f * thrust), Quaternion.Euler(-5 + 3 * thrust, -6, 0), -.38f, .34f);
                    break;
                }
                case Branch.Halberd:
                {
                    float lift = Pulse(0, .30f, .32f, .46f, t), chop = Pulse(.32f, .46f, .56f, .92f, t);
                    b.Hips += new Vector3(0, .02f * lift - .05f * chop, .12f * chop);
                    b.ChestTurn = Quaternion.Euler(6 - 8 * lift + 20 * chop, 24 - 30 * chop, 0);
                    Hold(ref b, new Vector3(.20f, 1.06f + .32f * lift, .08f + .30f * chop), Quaternion.Euler(-32 - 46 * lift + 40 * chop, -7, 0), -.34f, .30f);
                    break;
                }
                case Branch.Sword:
                {
                    float lift = Pulse(0, .28f, .30f, .44f, t), cut = Pulse(.30f, .44f, .54f, .90f, t);
                    b.Hips += new Vector3(0, -.03f * cut, .13f * cut);
                    b.ChestTurn = Quaternion.Euler(9 + 9 * cut, 24 + 12 * lift - 46 * cut, 0);
                    b.Weapon = new Vector3(.34f - .22f * cut, 1.08f + .46f * lift + .04f * cut, .20f - .12f * lift + .40f * cut);
                    b.WeaponTurn = Quaternion.Euler(-48 - 62 * lift + 62 * cut, -12 - 34 * cut, 0);
                    b.RightHand = b.Weapon;
                    Shield(ref b, new Vector3(-.16f - .10f * cut, 1.10f, .40f - .12f * cut), Quaternion.Euler(0, 4 - 24 * cut, 0));
                    break;
                }
                default:        // 쇠뇌: 겨누고, 쏘고, 내려 시위를 당긴 뒤 다시 든다.
                {
                    float kick = Pulse(.25f, .26f, .27f, .33f, t), down = Pulse(.38f, .50f, .76f, .90f, t), pull = Pulse(.54f, .66f, .67f, .72f, t);
                    b.Hips += new Vector3(0, -.12f * down, 0);
                    b.ChestTurn = Quaternion.Euler(5 + 26 * down - 12 * pull, 20, 0);
                    b.HeadTurn = Quaternion.Euler(22 * down, 6, 0);
                    Hold(ref b, Vector3.Lerp(new Vector3(.08f, 1.43f + .02f * kick, .26f - .05f * kick), new Vector3(.02f, .74f, .36f), down),
                        Quaternion.Euler(Mathf.Lerp(-15 - 5 * kick, 74, down), -4 * (1 - down), 0), -.06f, .22f);
                    b.RightHand += new Vector3(0, .26f * pull, -.04f * pull);
                    break;
                }
            }
            Apply(b);
        }

        /// <summary>무릎이 꺾이며 뒤로 쓰러진다.</summary>
        private void Fall(Branch branch, float t)
        {
            float drop = Mathf.Clamp01(t) * Mathf.Clamp01(t);
            Body b = Upright();
            Brace(ref b, 0);
            b.Hips.y -= .30f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * .5f);
            b.ChestTurn = Quaternion.Euler(-14 * t, 20, 8 * t);
            b.HeadTurn = Quaternion.Euler(-20 * t, 0, 0);
            b.LeftHand = new Vector3(-.45f, 1.0f, .15f);
            Hold(ref b, new Vector3(.36f, .95f, .10f), Quaternion.Euler(branch == Branch.Bow ? -10 : -50, 10, 0), 0, 0);
            b.LeftHand = new Vector3(-.50f, 1.05f, .10f);
            if (branch == Branch.Sword) Shield(ref b, new Vector3(-.42f, 1.0f, .20f), Quaternion.Euler(0, -50, 0));
            Apply(b);
            Tip(new Vector3(0, 0, -.25f), Quaternion.Euler(-84 * drop, 0, 0), .16f * drop);
        }

        private void Topple(float t)
        {
            t = Mathf.Clamp01(t);
            Ride(0, 0, .3f * t);
            Tip(new Vector3(.34f, 0, 0), Quaternion.Euler(0, 0, -80 * t * t), .10f * t);
        }

        /// <summary>몸 전체를 땅의 한 점을 축으로 기울인다.</summary>
        private void Tip(Vector3 pivot, Quaternion turn, float lift)
        {
            Matrix4x4 all = Matrix4x4.TRS(pivot + Vector3.up * lift, turn, Vector3.one) * Matrix4x4.Translate(-pivot);
            for (int i = 0; i < Bones; i++) _pose[i] = all * _pose[i];
        }

        // ── 기병 ─────────────────────────────

        /// <summary>speed 0은 서 있기, .5는 속보, 1은 질주. level이 1이면 창을 앞으로 겨눈다.</summary>
        private void Ride(float t, float speed, float level)
        {
            bool gallop = speed > .7f;
            float bob = speed == 0 ? Wave(t) * .004f : gallop ? Wave(t) * .075f : Wave(t * 2) * .025f;
            float pitch = gallop ? Wave(t, .22f) * 5.5f : speed > 0 ? Wave(t * 2, .2f) * .8f : 0;
            var centre = new Vector3(0, 1.13f, 0);
            Quaternion turn = Quaternion.Euler(pitch, 0, 0);
            _pose[HorseBody] = Pivot(centre, centre + Vector3.up * bob, turn);
            Quaternion neck = turn * Quaternion.Euler(speed == 0 ? 4 + Wave(t, .1f) * 4 : gallop ? 17 - Wave(t, .15f) * 7 : 6 + Wave(t * 2) * 2, 0, 0);
            _pose[HorseNeck] = Pivot(_neck, _pose[HorseBody].MultiplyPoint3x4(_neck), neck);
            _pose[HorseHead] = Pivot(_horseHead, _pose[HorseNeck].MultiplyPoint3x4(_horseHead), neck * Quaternion.Euler(speed == 0 ? Wave(t, .4f) * 4 : gallop ? -12 : -3, 0, 0));
            _pose[Tail] = Pivot(_tail, _pose[HorseBody].MultiplyPoint3x4(_tail),
                turn * Quaternion.Euler(gallop ? 34 + Wave(t, .5f) * 9 : speed > 0 ? 10 : 0, Wave(t * 2) * (speed == 0 ? 7 : 4), 0));

            float stance = gallop ? .30f : .55f, reach = gallop ? .56f : .27f, lift = gallop ? .36f : .16f;
            // 속보는 대각선 발이 함께, 질주는 뒷발이 먼저 땅을 찬다.
            float[] phase = gallop ? new[] { .46f, .58f, .0f, .12f } : new[] { 0, .5f, .5f, 0 };
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 0, front = i < 2;
                Vector3[] chain = front ? _front : _hind;
                Vector3 rest = Side(chain[chain.Length - 1], right), hoof = rest;
                float fold = 0;
                if (speed > 0)
                {
                    float p = Mathf.Repeat(t + phase[i], 1);
                    float swing = Mathf.Clamp01((p - stance) / (1 - stance));
                    hoof.z += p < stance ? Mathf.Lerp(reach, -reach, p / stance) : Mathf.Lerp(-reach, reach, Ease(0, 1, swing));
                    fold = p < stance ? 0 : Mathf.Sin(swing * Mathf.PI);
                    hoof.y += fold * lift;
                }
                Vector3 root = _pose[HorseBody].MultiplyPoint3x4(Side(chain[0], right));
                if (front) Limb(right ? FrontRight : FrontLeft, _front, right, root, hoof, Vector3.forward, turn);
                else
                {
                    int bone = right ? HindRight : HindLeft;
                    Vector3 hock = Side(_hind[2], right), shin = Quaternion.Euler(fold * 52 - (hoof.z - rest.z) * 26, 0, 0) * (hock - rest);
                    Limb(bone, _hind, right, root, hoof + shin, Vector3.forward, turn);
                    Vector3 joint = _pose[bone + 1].MultiplyPoint3x4(hock);
                    Bone(bone + 2, hock, rest, joint, joint - shin, turn);
                }
            }

            Body b = Upright();
            float seat = bob * .9f;
            b.Hips = _saddle + new Vector3(0, .17f + seat, 0);
            b.HipTurn = turn;
            b.ChestTurn = Quaternion.Euler(3 + 15 * Mathf.Max(0, level) * speed + pitch * .4f, 10 * level, 0);
            b.HeadTurn = Quaternion.Euler(0, speed == 0 ? Wave(t, .3f) * 9 : 0, 0);
            b.RightFoot = new Vector3(.37f, .78f + seat, .12f);
            b.LeftFoot = new Vector3(-.37f, .78f + seat, .12f);
            b.KneePole = new Vector3(0, .5f, 1);
            float thrust = gallop ? Wave(t) * .05f : 0;
            Vector3 up = new Vector3(.34f, 1.62f + seat, .20f), aim = new Vector3(.30f, 1.72f + seat, .22f + thrust);
            Hold(ref b, Vector3.Lerp(up, aim, level), Quaternion.Euler(Mathf.Lerp(-80 + Wave(t) * 1.5f, 3, level), Mathf.Lerp(0, -3, level), 0), -.05f, 0);
            b.LeftHand = new Vector3(-.08f, 1.60f + seat, .36f);
            Apply(b);
        }
    }
}
