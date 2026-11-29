import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { HexMap } from './hex-map';
import { wellsLayout } from './wells-fixture';

function mount() {
  const fixture = TestBed.createComponent(HexMap);
  fixture.componentRef.setInput('layout', wellsLayout);
  fixture.componentRef.setInput('ownSide', 'axis');
  fixture.componentRef.setInput('selectedUnitId', wellsLayout.units[0].id);
  fixture.componentRef.setInput('allowedDestinations', [
    { hexId: 'c02-r04', cpCost: 2, costBreakdown: ['Fixture offer: 2 CP'] },
    { hexId: 'missing', cpCost: 99, costBreakdown: ['Not visible'] },
  ]);
  fixture.detectChanges();
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

describe('HexMap', () => {
  it('renders fixture cells, markers, own counters and only supplied visible destination offers', () => {
    const { fixture, element } = mount();
    expect(element.querySelectorAll('polygon.hex')).toHaveLength(180);
    expect(element.querySelectorAll('.marker')).toHaveLength(3);
    expect(element.querySelectorAll('fa-unit-counter')).toHaveLength(14);
    const targets = element.querySelectorAll<HTMLButtonElement>('.destination');
    expect(targets).toHaveLength(1);
    expect(targets[0].textContent).toContain('2 CP');
    expect(targets[0].getAttribute('aria-label')).toContain('Fixture offer');
    const chosen: string[] = [];
    fixture.componentInstance.destinationChosen.subscribe((id) => chosen.push(id));
    targets[0].click();
    expect(chosen).toEqual(['c02-r04']);
  });

  it('removes units, markers, edges and offers outside a replacement visible cut', () => {
    const { fixture, element } = mount();
    fixture.componentRef.setInput('layout', {
      ...wellsLayout,
      hexes: [wellsLayout.hexes[0]],
      units: [],
    });
    fixture.detectChanges();
    expect(element.querySelectorAll('polygon.hex')).toHaveLength(1);
    expect(element.querySelectorAll('fa-unit-counter, .marker, .destination, line')).toHaveLength(
      0,
    );
    expect(element.textContent).not.toContain(wellsLayout.units[0].label);
    expect(element.innerHTML).not.toContain('c02-r04');
  });

  it('selects a visible own counter and never emits selection for a different side', () => {
    const { fixture, element } = mount();
    fixture.componentRef.setInput('layout', {
      ...wellsLayout,
      units: [wellsLayout.units[0], { ...wellsLayout.units[1], side: 'other' }],
    });
    fixture.detectChanges();
    const selected: string[] = [];
    fixture.componentInstance.unitSelected.subscribe((id) => selected.push(id));
    const buttons = element.querySelectorAll<HTMLButtonElement>('fa-unit-counter button');
    buttons[0].click();
    buttons[1].click();
    expect(selected).toEqual([wellsLayout.units[0].id]);
    expect(buttons[1].disabled).toBe(true);
  });
});
