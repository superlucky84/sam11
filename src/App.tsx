import { loadZhongyuanScenario, TRAITS } from './data';

const scenario = loadZhongyuanScenario();

export function App() {
  return (
    <main
      style={{
        minHeight: '100vh',
        padding: '32px',
        background: '#f5efe2',
        color: '#231f1b',
        fontFamily: 'system-ui, -apple-system, BlinkMacSystemFont, "Apple SD Gothic Neo", sans-serif',
      }}
    >
      <h1 style={{ margin: '0 0 8px', fontSize: '28px' }}>{scenario.name}</h1>
      <p style={{ margin: '0 0 24px', color: '#5c5346' }}>{scenario.description}</p>
      <section
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))',
          gap: '12px',
          maxWidth: '840px',
        }}
      >
        <div style={{ padding: '16px', background: '#fbf7ee', border: '1px solid #d5c7ad' }}>
          <strong>맵 규모</strong>
          <div>
            {scenario.mapWidth} × {scenario.mapHeight} ({scenario.tiles.length} 헥스)
          </div>
        </div>
        <div style={{ padding: '16px', background: '#fbf7ee', border: '1px solid #d5c7ad' }}>
          <strong>도시 / 관문</strong>
          <div>
            도시 {scenario.cities.length} · 관문 {scenario.gates.length}
          </div>
        </div>
        <div style={{ padding: '16px', background: '#fbf7ee', border: '1px solid #d5c7ad' }}>
          <strong>세력 / 장수</strong>
          <div>
            {scenario.factions.length}세력 · {scenario.officers.length}명
          </div>
        </div>
        <div style={{ padding: '16px', background: '#fbf7ee', border: '1px solid #d5c7ad' }}>
          <strong>오리지널 특기</strong>
          <div>{TRAITS.length}종 등록</div>
        </div>
      </section>
    </main>
  );
}
