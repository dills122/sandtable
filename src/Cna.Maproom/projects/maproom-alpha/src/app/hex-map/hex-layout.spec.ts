import { describe, expect, it } from 'vitest';
import { hitHex, layoutGeometry, placeHex } from './hex-layout';
import { wellsLayout } from './wells-fixture';

describe('hex layout geometry', () => {
  it('matches every feature edge in the committed odd-row layout', () => {
    const geometry = layoutGeometry(wellsLayout);
    expect(geometry.cells).toHaveLength(180);
    expect(geometry.edges).toHaveLength(wellsLayout.hexsides.length);
    expect(wellsLayout.markers).toHaveLength(3);
    for (const cell of geometry.cells) {
      expect(hitHex(geometry, cell.x, cell.y)?.id).toBe(cell.id);
    }
  });

  it('does not invent a cell in a sparse layout', () => {
    const geometry = layoutGeometry({ ...wellsLayout, hexes: [wellsLayout.hexes[0]] });
    const missing = placeHex(wellsLayout.hexes[1]);
    expect(hitHex(geometry, missing.x, missing.y)).toBeUndefined();
    expect(geometry.edges).toHaveLength(0);
  });
});
