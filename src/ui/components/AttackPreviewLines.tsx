import {
  STANCE_EFFECT_LABELS,
  STANCE_LABELS,
  TACTIC_CATALOG,
  getTraitDefinition,
  type AttackPreview,
} from '../../core';

/**
 * 아는 정보로 본 공격 결과. 적장의 기질을 알면 예상 태세 하나, 모르면 세 가지 결과를 모두 보여 준다.
 */
export function AttackPreviewLines({ previews }: { previews: AttackPreview[] }) {
  const first = previews[0]!;
  const known = previews.length === 1;
  return (
    <div data-testid="attack-preview-lines">
      <div style={{ fontWeight: 700, marginBottom: 3, color: 'var(--cinnabar)' }}>
        {first.tacticId
          ? `전법 미리보기 · ${TACTIC_CATALOG[first.tacticId].name} (성공률 ${Math.round(first.successChance * 100)}%)`
          : '공격 미리보기'}
      </div>
      <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginBottom: 2 }}>
        {first.stance === null
          ? '혼란에 빠져 대응하지 못합니다'
          : known
            ? `기질로 본 예상 태세: ${STANCE_LABELS[first.stance]}`
            : '적장의 기질을 몰라 세 경우를 모두 보여 줍니다'}
      </div>
      {previews.map((p) => (
        <div key={p.stance ?? 'none'}>
          {!known && p.stance && <span>{STANCE_LABELS[p.stance]} → </span>}
          피해 <strong>{p.expectedDamage.toLocaleString()}</strong> · 반격{' '}
          <strong>{p.counterDamage.toLocaleString()}</strong>
          <span style={{ color: 'var(--ink-secondary)' }}>
            {' '}
            · {p.forcedMoveTo ? '밀려남, ' : ''}
            {STANCE_EFFECT_LABELS[p.stanceEffect]}
          </span>
        </div>
      ))}
      <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
        회심률 {Math.round(first.critChance * 100)}%
        {first.triggeredTraits.length > 0 &&
          ` · 발동 특기: ${first.triggeredTraits.map((id) => getTraitDefinition(id)?.name ?? id).join(', ')}`}
      </div>
    </div>
  );
}
