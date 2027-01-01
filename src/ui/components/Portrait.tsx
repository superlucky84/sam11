import { useEffect, useId, useState } from 'react';
import type { OfficerDefinition } from '../../core';

interface PortraitProps {
  officer: Pick<OfficerDefinition, 'name' | 'hanja' | 'portraitKey'> & {
    stats?: OfficerDefinition['stats'];
    aptitudes?: OfficerDefinition['aptitudes'];
  };
  factionColor?: string;
  size?: number;
}

function getArchetype(
  officer: PortraitProps['officer'],
): 'scholar' | 'cavalry' | 'general' {
  const s = officer.stats;
  if (!s) return 'general';
  if (s.intel >= 76 && s.might < 65) return 'scholar';
  if (s.politics >= 76 && s.might < 65) return 'scholar';
  if (officer.aptitudes?.cavalry === 'S' || s.might >= 84) return 'cavalry';
  return 'general';
}

export function Portrait({ officer, factionColor = '#7d1f18', size = 56 }: PortraitProps) {
  const src = officer.portraitKey ? `/assets/portraits/${officer.portraitKey}.jpg` : null;
  const archetype = getArchetype(officer);
  const gradId = useId();
  const [imgFailed, setImgFailed] = useState(false);

  useEffect(() => {
    setImgFailed(false);
  }, [src]);

  const showRaster = Boolean(src) && !imgFailed;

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
      {showRaster && src ? (
        <img
          src={src}
          alt={officer.name}
          className="portrait-img"
          onError={() => setImgFailed(true)}
        />
      ) : (
        <svg
          viewBox="0 0 100 100"
          width={size}
          height={size}
          className="portrait-img"
          aria-label={officer.name}
        >
          <defs>
            <radialGradient id={gradId} cx="40%" cy="30%" r="75%">
              <stop offset="0%" stopColor="#faf3e3" />
              <stop offset="100%" stopColor="#dfd0b2" />
            </radialGradient>
          </defs>
          <rect width="100" height="100" fill={`url(#${gradId})`} />
          {/* Subtle ink wash halo */}
          <circle cx="50" cy="48" r="34" fill={factionColor} opacity="0.1" />

          {/* Archetype silhouette bust */}
          {archetype === 'scholar' ? (
            <g>
              {/* Scholar robes */}
              <path d="M16 100 Q22 72 50 68 Q78 72 84 100 Z" fill={factionColor} opacity="0.82" />
              <path d="M38 70 L50 86 L62 70" fill="none" stroke="#f7eed9" strokeWidth="3.5" />
              {/* Head & Han scholar cap */}
              <ellipse cx="50" cy="47" rx="13" ry="15" fill="#e8cfa8" stroke="#362c22" strokeWidth="2" />
              <path d="M36 37 Q50 30 64 37 L61 20 Q50 15 39 20 Z" fill="#2c2620" stroke="#1b1713" strokeWidth="1.5" />
              <path d="M44 59 Q50 68 56 59" fill="#2d251d" />
            </g>
          ) : archetype === 'cavalry' ? (
            <g>
              {/* Heavy armored shoulders */}
              <path d="M12 100 Q16 70 50 66 Q84 70 88 100 Z" fill="#3a3632" stroke="#1e1b18" strokeWidth="2" />
              <path d="M18 76 Q32 66 42 74 L38 92 L16 94 Z" fill={factionColor} opacity="0.86" />
              <path d="M82 76 Q68 66 58 74 L62 92 L84 94 Z" fill={factionColor} opacity="0.86" />
              {/* Helmet & plume */}
              <ellipse cx="50" cy="48" rx="13.5" ry="15" fill="#e5c79e" stroke="#32281e" strokeWidth="2" />
              <path d="M35 42 Q50 22 65 42 Z" fill="#3c3732" stroke="#b99345" strokeWidth="1.6" />
              <path d="M50 25 Q64 8 74 18" fill="none" stroke={factionColor} strokeWidth="3.2" strokeLinecap="round" />
            </g>
          ) : (
            <g>
              {/* General lamellar armor & collar */}
              <path d="M14 100 Q20 71 50 67 Q80 71 86 100 Z" fill={factionColor} opacity="0.84" />
              <path d="M24 76 L76 76 L72 96 L28 96 Z" fill="#443d35" opacity="0.6" />
              <ellipse cx="50" cy="48" rx="13" ry="14.5" fill="#e6ca9f" stroke="#33291f" strokeWidth="2" />
              {/* Martial topknot & coronet */}
              <circle cx="50" cy="27" r="7" fill="#2a241e" />
              <rect x="42" y="30" width="16" height="5" rx="1" fill="#c79b44" />
              <line x1="36" y1="32" x2="64" y2="32" stroke="#c79b44" strokeWidth="1.8" />
            </g>
          )}

          {/* Crisp traditional cinnabar hanja seal stamp in top-right */}
          <rect
            x="64"
            y="6"
            width="30"
            height="20"
            rx="2"
            fill="#f8f1e2"
            fillOpacity="0.92"
            stroke="#a62c22"
            strokeWidth="1.5"
          />
          <text
            x="79"
            y="20"
            textAnchor="middle"
            fontSize="11"
            fontWeight="700"
            fontFamily="serif"
            fill="#a62c22"
          >
            {officer.hanja.slice(0, 2)}
          </text>
        </svg>
      )}
    </div>
  );
}
