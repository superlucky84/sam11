import type { OfficerState } from '../../core';

interface PortraitProps {
  officer: Pick<OfficerState, 'name' | 'hanja' | 'portraitKey'>;
  factionColor?: string;
  size?: number;
}

export function Portrait({ officer, factionColor = '#7d1f18', size = 56 }: PortraitProps) {
  const src = officer.portraitKey ? `/assets/portraits/${officer.portraitKey}.jpg` : null;

  return (
    <div
      className="portrait-frame"
      style={{
        width: size,
        height: size,
        borderColor: factionColor,
      }}
      title={`${officer.name} (${officer.hanja})`}
    >
      {src ? (
        <img
          src={src}
          alt={officer.name}
          className="portrait-img"
          loading="lazy"
        />
      ) : (
        <div className="portrait-seal">
          <span
            className="portrait-seal-stamp serif-title"
            style={{
              fontSize: Math.max(12, Math.round(size * 0.28)),
              borderColor: factionColor,
              color: factionColor,
            }}
          >
            {officer.hanja.slice(0, 2)}
          </span>
        </div>
      )}
    </div>
  );
}
