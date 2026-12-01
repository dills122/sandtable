export interface HexCell {
  readonly id: string;
  readonly col: number;
  readonly row: number;
  readonly terrain: 'clear' | 'desert';
}

export interface HexSide {
  readonly from: string;
  readonly to: string;
  readonly kind: 'ridge' | 'track' | 'road';
}

export interface HexMarker {
  readonly hexId: string;
  readonly kind: 'well';
  readonly label: string;
}

export interface HexUnit {
  readonly id: string;
  readonly hexId: string;
  readonly side: string;
  readonly label: string;
  readonly formationId?: string;
  readonly strength?: number;
}

export interface HexLayout {
  readonly version: 1;
  readonly hexes: readonly HexCell[];
  readonly hexsides: readonly HexSide[];
  readonly markers: readonly HexMarker[];
  readonly units: readonly HexUnit[];
  readonly contacts?: readonly {
    readonly hexId: string;
    readonly handle: string;
    readonly identification: string;
    readonly isCurrent: boolean;
  }[];
}

export interface AllowedDestination {
  readonly hexId: string;
  readonly target?: boolean;
  readonly cpCost?: number | string;
  readonly costBreakdown: readonly string[];
}

export const SVG_HEX_LIMIT = 2000;
const radius = 40;
const stepX = Math.sqrt(3) * radius;
const stepY = 1.5 * radius;
export interface Point {
  readonly x: number;
  readonly y: number;
}
export interface PlacedHex extends HexCell, Point {
  readonly vertices: readonly Point[];
  readonly points: string;
}

export function placeHex(cell: HexCell): PlacedHex {
  const x = stepX * (cell.col - 0.5 + (cell.row % 2) / 2);
  const y = radius + stepY * (cell.row - 1);
  const vertices = Array.from({ length: 6 }, (_, i) => {
    const angle = ((60 * i - 90) * Math.PI) / 180;
    return { x: x + radius * Math.cos(angle), y: y + radius * Math.sin(angle) };
  });
  return { ...cell, x, y, vertices, points: vertices.map((p) => `${p.x},${p.y}`).join(' ') };
}

export function layoutGeometry(layout: HexLayout) {
  const cells = layout.hexes.map(placeHex);
  const byId = new Map(cells.map((cell) => [cell.id, cell]));
  const byOffset = new Map(cells.map((cell) => [`${cell.col},${cell.row}`, cell]));
  let width = 1;
  let height = 1;
  for (const cell of cells) {
    width = Math.max(width, cell.x + stepX / 2);
    height = Math.max(height, cell.y + radius);
  }
  const edges = layout.hexsides.flatMap((edge) => {
    const a = byId.get(edge.from);
    const b = byId.get(edge.to);
    if (!a || !b || Math.abs(Math.hypot(a.x - b.x, a.y - b.y) - stepX) > 0.01) return [];
    // Ridge marks the common side; road and track connect centers.
    const midpoint = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
    const dx = (((b.y - a.y) / stepX) * radius) / 2;
    const dy = (((a.x - b.x) / stepX) * radius) / 2;
    return [
      {
        ...edge,
        a: edge.kind === 'ridge' ? { x: midpoint.x - dx, y: midpoint.y - dy } : a,
        b: edge.kind === 'ridge' ? { x: midpoint.x + dx, y: midpoint.y + dy } : b,
      },
    ];
  });
  return { cells, byId, byOffset, width, height, edges };
}

export type HexGeometry = ReturnType<typeof layoutGeometry>;

/** Constant-size candidate lookup also works for sparse/visible-only layouts. */
export function hitHex(geometry: HexGeometry, x: number, y: number): PlacedHex | undefined {
  const row = Math.round((y - radius) / stepY) + 1;
  for (let r = row - 1; r <= row + 1; r++) {
    const col = Math.round(x / stepX + 0.5 - (r % 2) / 2);
    for (let c = col - 1; c <= col + 1; c++) {
      const cell = geometry.byOffset.get(`${c},${r}`);
      if (!cell) continue;
      const dx = Math.abs(x - cell.x);
      const dy = Math.abs(y - cell.y);
      if (dx <= stepX / 2 && dy <= radius - dx / Math.sqrt(3)) return cell;
    }
  }
  return undefined;
}
