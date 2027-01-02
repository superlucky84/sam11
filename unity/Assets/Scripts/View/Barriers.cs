using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View
{
    /// <summary>
    /// 전장에 지은 화살탑과 쇠사슬의 모습 (규칙서 RL-416~419, DC-51). 모델은 art/works.py로 만든다.
    /// 짓는 동안의 탑은 뼈대만, 쇠사슬은 말뚝과 통나무만 보인다.
    /// </summary>
    public sealed class Barriers
    {
        private sealed class Barrier
        {
            public KnownWork Work;
            public Transform Root;
            /// <summary>짓는 동안에만 보이는 것과 다 지으면 보이는 것</summary>
            public readonly List<GameObject> Raw = new List<GameObject>(), Whole = new List<GameObject>();
            public Plate Plate;
            /// <summary>솟거나 무너지는 중이면 0~1, 다 섰으면 1</summary>
            public float Risen;
            /// <summary>맞아서 흔들리는 시간</summary>
            public float Shaken;
        }

        /// <summary>화살탑에서 병사가 선 높이와, 이름표의 높이</summary>
        private const float Floor = 7.3f, TowerPlate = 15.5f, ChainPlate = 7.5f;
        private static readonly int TeamId = Shader.PropertyToID("_Team");

        private readonly Ground _ground;
        private readonly Scenario _scenario;
        private readonly Art _art;
        private readonly Hud _hud;
        private readonly Transform _root = new GameObject("방어 시설").transform;
        private readonly Dictionary<string, Barrier> _standing = new Dictionary<string, Barrier>();
        private readonly List<Barrier> _falling = new List<Barrier>();

        public Barriers(Scenario scenario, Ground ground, Art art, Hud hud)
        {
            _scenario = scenario;
            _ground = ground;
            _art = art;
            _hud = hud;
        }

        /// <summary>쇠사슬은 가운데 칸이 대표한다.</summary>
        public static HexCoord Middle(KnownWork work) => work.Cells[work.Cells.Count / 2];

        /// <summary>글자를 띄우는 자리. 이름표를 가리지 않게 시설의 몸통에서 떠오른다.</summary>
        public Vector3 Heart(KnownWork work) => Base(work) + Vector3.up * (work.Kind == WorkKind.Tower ? 5 : 0);

        private Vector3 Base(KnownWork work)
        {
            Vector3 at = Field.Center(Middle(work));
            return _ground.Surface(at.x, at.z);
        }

        /// <summary>화살탑에서 활을 쏘는 자리들</summary>
        public List<Vector3> Archers(KnownWork tower) => Enumerable.Range(0, 20)
            .Select(i => Base(tower) + Vector3.up * Floor + Quaternion.Euler(0, i * 18, 0) * Vector3.forward * (1 + i % 2)).ToList();

        /// <summary>탑을 쏜 화살이 꽂히는 땅. 탑이 무너진 뒤에도 화살이 허공에 남지 않는다.</summary>
        public List<Vector3> Foot(KnownWork tower) => Enumerable.Range(0, 24)
            .Select(i => Field.Center(tower.Cells[0]) + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * (2 + i % 3 * 1.3f)).Select(p => _ground.Surface(p.x, p.z)).ToList();

        /// <summary>시설을 지금 아는 모습으로 맞춘다. 처음 보는 시설이면 세운다.</summary>
        public void Show(KnownWork work)
        {
            if (!_standing.TryGetValue(work.Id, out Barrier barrier)) _standing[work.Id] = barrier = Raise(work);
            barrier.Work = work;
            foreach (GameObject part in barrier.Raw) part.SetActive(!work.Done);
            foreach (GameObject part in barrier.Whole) part.SetActive(work.Done);
            barrier.Plate.Show($"내구 {work.Defense:N0}", (float)work.Defense / work.MaxDefense, work.Done ? null : "짓는 중", Hud.Gold);
        }

        public void Shake(KnownWork work) => _standing[work.Id].Shaken = .5f;

        /// <summary>무너뜨린다.</summary>
        public void Fall(KnownWork work)
        {
            Barrier barrier = _standing[work.Id];
            _standing.Remove(work.Id);
            _hud.RemovePlate(work.Id);
            _falling.Add(barrier);
        }

        public void Update(float dt)
        {
            foreach (Barrier barrier in _standing.Values)
            {
                if (barrier.Risen >= 1 && barrier.Shaken <= 0) continue;
                barrier.Risen = Mathf.MoveTowards(barrier.Risen, 1, dt * 1.6f);
                barrier.Shaken = Mathf.Max(0, barrier.Shaken - dt);
                barrier.Root.localScale = new Vector3(1, Mathf.SmoothStep(.05f, 1, barrier.Risen), 1);
                barrier.Root.localRotation = Quaternion.Euler(Mathf.Sin(barrier.Shaken * 45) * barrier.Shaken * 4, 0, 0);
            }
            foreach (Barrier barrier in _falling)
            {
                barrier.Risen -= dt * .8f;
                float gone = 1 - Mathf.Clamp01(barrier.Risen);
                bool tower = barrier.Work.Kind == WorkKind.Tower;
                barrier.Root.localPosition = new Vector3(barrier.Root.localPosition.x, Base(barrier.Work).y - gone * gone * (tower ? 9 : 5), barrier.Root.localPosition.z);
                if (tower) barrier.Root.localRotation = Quaternion.Euler(gone * gone * 38, 0, gone * 12);
            }
            _falling.RemoveAll(barrier =>
            {
                if (barrier.Risen > 0) return false;
                Object.Destroy(barrier.Root.gameObject);
                return true;
            });
        }

        // ── 모델 ─────────────────────────────

        private Barrier Raise(KnownWork work)
        {
            Faction faction = _scenario.Factions.First(f => f.Id == work.FactionId);
            var team = new MaterialPropertyBlock();
            team.SetVector(TeamId, (Vector4)Field.Parse(faction.Color).linear * 1.7f);
            var barrier = new Barrier { Work = work, Root = new GameObject(Works.Name(work.Kind)).transform };
            barrier.Root.SetParent(_root, false);
            Vector3 origin = barrier.Root.localPosition = Base(work);

            GameObject Part(string model, Vector3 at, Quaternion turn, float length = 1)
            {
                var part = new GameObject(model);
                part.transform.SetParent(barrier.Root, false);
                part.transform.localPosition = at - origin;
                part.transform.localRotation = turn;
                part.transform.localScale = new Vector3(1, 1, length);
                part.AddComponent<MeshFilter>().sharedMesh = _art.Mesh("work_" + model);
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _art.Building;
                renderer.SetPropertyBlock(team);
                return part;
            }

            if (work.Kind == WorkKind.Tower)
            {
                // 앞이 거점의 바깥쪽을 본다.
                Vector3 home = Field.Center(_scenario.Strongholds.OrderBy(s => Hex.Distance(s.Coord, work.Cells[0])).First().Coord);
                Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(origin - home, Vector3.up));
                barrier.Raw.Add(Part("work", origin, turn));
                barrier.Whole.Add(Part("tower", origin, turn));
            }
            else
            {
                List<Vector3> posts = Posts(work.Cells, _scenario.Map, _ground);
                for (int i = 0; i < posts.Count; i++)
                {
                    Part("pile", posts[i], Quaternion.Euler(0, i * 67, 0));
                    if (i == 0) continue;
                    Vector3 from = posts[i - 1], to = posts[i];
                    from.y = to.y = Ground.WaterLevel;
                    Quaternion turn = Quaternion.LookRotation(to - from);
                    float length = Vector3.Distance(from, to) / Field.HexWidth;
                    // 강둑까지는 사슬만 걸고 통나무는 물 위에만 띄운다.
                    if (i > 1 && i < posts.Count - 1) Part("boom", from, turn, length);
                    barrier.Whole.Add(Part("chain", from, turn, length));
                }
            }
            float high = work.Kind == WorkKind.Tower ? TowerPlate : ChainPlate;
            barrier.Plate = _hud.AddPlate(work.Id, Works.Name(work.Kind), Field.Parse(faction.AccentColor), null, () => origin + Vector3.up * high);
            return barrier;
        }

        /// <summary>쇠사슬의 말뚝 자리. 물목의 칸마다 하나씩이고, 양 끝은 강둑에 박는다.</summary>
        public static List<Vector3> Posts(IReadOnlyList<HexCoord> cells, HexMap map, Ground ground)
        {
            Vector3 On(Vector3 p) => ground.Surface(p.x, p.z);
            var posts = cells.Select(c => On(Field.Center(c))).ToList();

            Vector3? Bank(HexCoord end, HexCoord? inner)
            {
                // 모래톱은 배가 닿는 곳이라 되도록 단단한 강둑에 박는다.
                HexCoord? land = Hex.Directions.Select(d => end + d).Where(c => map.TryGet(c, out Terrain t) && t != Terrain.River && t != Terrain.Port)
                    .OrderBy(c => map[c] == Terrain.Shore ? 1 : 0).ThenByDescending(c => inner.HasValue ? Hex.Distance(c, inner.Value) : 0).Cast<HexCoord?>().FirstOrDefault();
                if (!land.HasValue) return null;
                Vector3 a = Field.Center(end), b = Field.Center(land.Value);
                for (float t = .4f; t < 1; t += .05f)
                    if (ground.Height(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t)) > Ground.WaterLevel + .35f) return On(Vector3.Lerp(a, b, t));
                return On(b);
            }

            bool many = cells.Count > 1;
            if (Bank(cells[0], many ? cells[1] : (HexCoord?)null) is Vector3 first) posts.Insert(0, first);
            if (Bank(cells[cells.Count - 1], many ? cells[cells.Count - 2] : (HexCoord?)null) is Vector3 last) posts.Add(last);
            return posts;
        }
    }
}
