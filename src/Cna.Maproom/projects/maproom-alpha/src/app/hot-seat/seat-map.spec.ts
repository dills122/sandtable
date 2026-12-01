import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { SeatMap } from './seat-map';
import { HexLayout } from '../hex-map/hex-layout';
import { FoundOpening } from './hot-seat.session';

const layout: HexLayout = {
  version: 1,
  hexes: [
    { id: 'A', col: 1, row: 1, terrain: 'clear' },
    { id: 'B', col: 2, row: 1, terrain: 'clear' },
  ],
  hexsides: [],
  markers: [],
  units: [{ id: 'own', hexId: 'A', side: 'axis', label: 'Own' }],
};
const found: FoundOpening = {
  entry: { title: 'Movement', actionStage: 'movement' },
  opening: {
    stage: 'movement',
    campaignId: 'sample',
    audience: 'axis',
    actingElementId: 'own',
    revision: 1,
    publicActionRefs: ['one', 'two', 'hidden', 'wrong-unit'],
    visibleCut: {
      movementOffers: ['B', 'B', 'C', 'B'].map((destinationLocationId, i) => ({
        elementId: i === 3 ? 'other' : 'own',
        destinationLocationId,
        originLocationId: 'A',
        totalCostNumerator: i + 1,
        totalCostDenominator: 2,
      })),
    },
  },
};
function mount() {
  const fixture = TestBed.createComponent(SeatMap);
  fixture.componentRef.setInput('layout', layout);
  fixture.componentRef.setInput('audience', 'axis');
  fixture.componentRef.setInput('openings', [found]);
  fixture.detectChanges();
  const element = fixture.nativeElement as HTMLElement;
  const click = (text: string) => {
    const button = [...element.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === text,
    );
    expect(button).toBeDefined();
    button!.click();
    fixture.detectChanges();
  };
  element.querySelector<HTMLButtonElement>('fa-unit-counter button')!.click();
  fixture.detectChanges();
  return { fixture, element, click };
}
describe('SeatMap', () => {
  it('reviews distinct refs, filters hidden and wrong-unit offers, and confirms only chosen alternative', () => {
    const { fixture, element, click } = mount();
    const offers = element.querySelectorAll<HTMLButtonElement>('.destination');
    expect(offers).toHaveLength(1);
    expect(offers[0].textContent).toContain('1/2 or 2/2');
    const refs: string[] = [];
    fixture.componentInstance.confirmed.subscribe((intent) => refs.push(intent.ref));
    offers[0].click();
    fixture.detectChanges();
    click('Confirm choice');
    expect(refs).toEqual([]);
    click('Choose alternative 2');
    expect(refs).toEqual([]);
    click('Confirm choice');
    expect(refs).toEqual(['two']);
  });
  it('maps only visible explicit combat targets and confirms their original ref', () => {
    const { fixture, element, click } = mount();
    const opening = {
      ...found.opening,
      stage: 'combat-selection',
      publicActionRefs: ['hidden', 'contact', 'wrong', 'finish'],
      visibleCut: {
        assaultOffers: ['C', 'B', 'B'].map((apparentLocationId, i) => ({
          kind: 'select-contact-assault',
          actingElementId: i === 2 ? 'other' : 'own',
          contactHandle: 'report-' + i,
          apparentLocationId,
        })),
        finishOffer: { kind: 'finish-combat-without-attack', actingElementId: 'own' },
      },
    };
    fixture.componentRef.setInput('openings', [{ ...found, opening }]);
    fixture.detectChanges();
    element.querySelector<HTMLButtonElement>('fa-unit-counter button')!.click();
    fixture.detectChanges();
    const refs: string[] = [];
    fixture.componentInstance.confirmed.subscribe(({ ref }) => refs.push(ref));
    expect(element.querySelectorAll('.destination')).toHaveLength(1);
    click('Target');
    expect(element.textContent).toContain('Select contact report-1 at B');
    expect(refs).toEqual([]);
    click('Confirm choice');
    expect(refs).toEqual(['contact']);
  });
  it('clears review on a replacement opening revision', () => {
    const { fixture, element } = mount();
    element.querySelector<HTMLButtonElement>('.destination')!.click();
    fixture.detectChanges();
    expect(element.textContent).toContain('Review before submitting');
    fixture.componentRef.setInput('openings', [
      { ...found, opening: { ...found.opening, revision: 2 } },
    ]);
    fixture.detectChanges();
    expect(element.textContent).not.toContain('Review before submitting');
    expect(element.querySelectorAll('.destination')).toHaveLength(0);
  });
});
