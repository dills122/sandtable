import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  ElementRef,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { AtlasUnitCounter } from '@sandtable/field-atlas';
import { MapCameraState } from '../map-camera';
import {
  AllowedDestination,
  HexLayout,
  HexUnit,
  PlacedHex,
  SVG_HEX_LIMIT,
  hitHex,
  layoutGeometry,
} from './hex-layout';

@Component({
  selector: 'mr-hex-map',
  imports: [AtlasUnitCounter],
  templateUrl: './hex-map.html',
  styleUrl: './hex-map.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HexMap {
  readonly layout = input.required<HexLayout>();
  readonly ridgeLabel = input('Ridge');
  readonly ownSide = input.required<string>();
  readonly selectedUnitId = input<string | null>(null);
  readonly allowedDestinations = input<readonly AllowedDestination[]>([]);
  readonly unitSelected = output<string>();
  readonly destinationChosen = output<string>();

  protected readonly camera = new MapCameraState();
  protected readonly geometry = computed(() => layoutGeometry(this.layout()));
  protected readonly large = computed(() => this.geometry().cells.length > SVG_HEX_LIMIT);
  protected readonly units = computed(() =>
    this.layout().units.flatMap((unit) => {
      const cell = this.geometry().byId.get(unit.hexId);
      return cell ? [{ unit, cell }] : [];
    }),
  );
  protected readonly markers = computed(() =>
    this.layout().markers.flatMap((marker) => {
      const cell = this.geometry().byId.get(marker.hexId);
      return cell ? [{ marker, cell }] : [];
    }),
  );
  protected readonly contacts = computed(() => {
    const groups = new Map<string, Set<string>>();
    for (const contact of this.layout().contacts ?? []) {
      if (!this.geometry().byId.has(contact.hexId)) continue;
      const labels = groups.get(contact.hexId) ?? new Set<string>();
      labels.add(
        `${contact.isCurrent ? 'Apparent' : 'Last known'} contact ${contact.handle}, ${contact.identification}`,
      );
      groups.set(contact.hexId, labels);
    }
    return [...groups].map(([hexId, labels]) => ({
      cell: this.geometry().byId.get(hexId)!,
      label: [...labels].join(' · '),
    }));
  });
  protected readonly selection = computed(() =>
    this.units().find(
      ({ unit }) => unit.id === this.selectedUnitId() && unit.side === this.ownSide(),
    ),
  );
  protected readonly destinations = computed(() => {
    if (!this.selection()) return [];
    return this.allowedDestinations().flatMap((offer) => {
      const cell = this.geometry().byId.get(offer.hexId);
      return cell ? [{ offer, cell }] : [];
    });
  });
  protected readonly hoveredId = signal<string | null>(null);
  protected readonly activeId = signal<string | null>(null);
  protected readonly active = computed(
    () => this.geometry().byId.get(this.activeId() ?? '') ?? this.geometry().cells[0],
  );
  protected readonly hovered = computed(() => this.geometry().byId.get(this.hoveredId() ?? ''));
  protected readonly status = computed(() => {
    const cell = this.active();
    return cell ? this.cellSummary(cell) : 'No visible hexes.';
  });

  protected cellSummary(cell: PlacedHex): string {
    const unit = this.units().find((entry) => entry.cell.id === cell.id)?.unit;
    const marker = this.markers().find((entry) => entry.cell.id === cell.id)?.marker;
    const destination = this.destinations().find((entry) => entry.cell.id === cell.id)?.offer;
    return [
      cell.id,
      `column ${cell.col}, row ${cell.row}`,
      cell.terrain,
      ...this.geometry()
        .edges.filter((e) => e.from === cell.id || e.to === cell.id)
        .map((e) => `${e.kind} to ${e.from === cell.id ? e.to : e.from}`),
      this.contacts().find((entry) => entry.cell.id === cell.id)?.label,
      marker?.label,
      unit && this.unitLabel(unit),
      destination && this.destinationLabel(destination),
    ]
      .filter(Boolean)
      .join(' · ');
  }
  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('terrainCanvas');
  private readonly scene = viewChild.required<ElementRef<HTMLElement>>('scene');
  private drag: { x: number; y: number; id: number; moved: boolean } | null = null;
  private suppressClick = false;

  constructor() {
    effect(() => {
      const canvas = this.canvas()?.nativeElement;
      const geometry = this.geometry();
      if (!canvas || !this.large()) return;
      // Bound backing-store size independently of cell count and camera zoom.
      const scale = 2048 / Math.max(geometry.width, geometry.height);
      canvas.width = Math.ceil(geometry.width * scale);
      canvas.height = Math.ceil(geometry.height * scale);
      const ctx = canvas.getContext('2d');
      if (!ctx) return;
      ctx.scale(scale, scale);
      for (const cell of geometry.cells) {
        ctx.beginPath();
        for (const [index, p] of cell.vertices.entries()) {
          if (index === 0) ctx.moveTo(p.x, p.y);
          else ctx.lineTo(p.x, p.y);
        }
        ctx.closePath();
        ctx.fillStyle = cell.terrain === 'clear' ? '#ddd5b9' : '#f2dfb4';
        ctx.fill();
        ctx.strokeStyle = '#85734f';
        ctx.lineWidth = 1;
        ctx.stroke();
      }
      for (const edge of geometry.edges) {
        ctx.beginPath();
        ctx.moveTo(edge.a.x, edge.a.y);
        ctx.lineTo(edge.b.x, edge.b.y);
        ctx.strokeStyle =
          edge.kind === 'ridge' ? '#754127' : edge.kind === 'track' ? '#476a38' : '#536579';
        ctx.lineWidth = edge.kind === 'ridge' ? 5 : 3;
        ctx.setLineDash(edge.kind === 'track' ? [6, 4] : []);
        ctx.stroke();
      }
    });
  }

  protected left(cell: PlacedHex): number {
    return (cell.x / this.geometry().width) * 100;
  }

  protected top(cell: PlacedHex): number {
    return (cell.y / this.geometry().height) * 100;
  }

  protected unitLabel(unit: HexUnit): string {
    return [
      unit.label,
      unit.side === this.ownSide() ? 'own unit' : 'other visible unit',
      unit.hexId,
      unit.label !== unit.id ? unit.id : undefined,
      unit.formationId && `formation ${unit.formationId}`,
      unit.strength === undefined ? undefined : `strength ${unit.strength}`,
    ]
      .filter(Boolean)
      .join(', ');
  }

  protected destinationLabel(offer: AllowedDestination): string {
    return [offer.hexId, this.offerText(offer), ...offer.costBreakdown].join(', ');
  }

  protected offerText(offer: AllowedDestination): string {
    if (offer.cpCost !== undefined) return `${offer.cpCost} CP`;
    return offer.target ? 'Target' : 'Destination';
  }

  protected select(unit: HexUnit): void {
    if (unit.side === this.ownSide() && this.units().some((entry) => entry.unit.id === unit.id)) {
      this.activeId.set(unit.hexId);
      this.unitSelected.emit(unit.id);
    }
  }

  protected choose(hexId: string): void {
    if (this.destinations().some(({ cell }) => cell.id === hexId))
      this.destinationChosen.emit(hexId);
  }

  protected reveal(cell: PlacedHex): void {
    this.activeId.set(cell.id);
    if (this.camera.zoom() > 1) this.camera.locate(this.left(cell), this.top(cell));
  }

  private atPointer(event: MouseEvent): PlacedHex | undefined {
    const rect = this.scene().nativeElement.getBoundingClientRect();
    if (!rect.width || !rect.height) return undefined;
    return hitHex(
      this.geometry(),
      ((event.clientX - rect.left) / rect.width) * this.geometry().width,
      ((event.clientY - rect.top) / rect.height) * this.geometry().height,
    );
  }

  private activate(cell: PlacedHex): void {
    this.activeId.set(cell.id);
    if (this.destinations().some((entry) => entry.cell.id === cell.id)) {
      this.choose(cell.id);
      return;
    }
    const unit = this.units().find(
      (entry) => entry.cell.id === cell.id && entry.unit.side === this.ownSide(),
    )?.unit;
    if (unit) this.select(unit);
  }

  protected clickBoard(event: MouseEvent): void {
    if (this.suppressClick || (event.target as Element).closest('button, fa-unit-counter')) return;
    const cell = this.atPointer(event);
    if (cell) this.activate(cell);
  }

  protected keyBoard(event: KeyboardEvent): void {
    if (event.target !== event.currentTarget || event.altKey || event.ctrlKey || event.metaKey)
      return;
    const cell = this.active();
    if (!cell) return;
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.activate(cell);
      return;
    }
    const offsets: Record<string, readonly [number, number]> = {
      ArrowLeft: [-1, 0],
      ArrowRight: [1, 0],
      ArrowUp: [0, -1],
      ArrowDown: [0, 1],
    };
    const offset = offsets[event.key];
    if (!offset) return;
    event.preventDefault();
    const next = this.geometry().byOffset.get(`${cell.col + offset[0]},${cell.row + offset[1]}`);
    if (next) this.reveal(next);
  }

  protected pointerDown(event: PointerEvent): void {
    this.suppressClick = false;
    if (
      event.button !== 0 ||
      this.camera.zoom() <= 1 ||
      (event.target as Element).closest('button, fa-unit-counter')
    )
      return;
    this.drag = { x: event.clientX, y: event.clientY, id: event.pointerId, moved: false };
  }

  protected pointerMove(event: PointerEvent): void {
    const frame = event.currentTarget as HTMLElement;
    if (this.drag?.id === event.pointerId) {
      const x = event.clientX - this.drag.x;
      const y = event.clientY - this.drag.y;
      if (this.drag.moved || Math.hypot(x, y) >= 6) {
        frame.setPointerCapture(event.pointerId);
        this.suppressClick = true;
        this.drag = { x: event.clientX, y: event.clientY, id: event.pointerId, moved: true };
        this.camera.panByPixels(x, y, frame.clientWidth, frame.clientHeight);
        this.hoveredId.set(null);
        return;
      }
    }
    this.hoveredId.set(this.atPointer(event)?.id ?? null);
  }

  protected pointerEnd(): void {
    this.drag = null;
  }
}
