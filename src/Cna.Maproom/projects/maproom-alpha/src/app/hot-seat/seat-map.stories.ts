import { type Meta, type StoryObj } from '@storybook/angular-vite';
import { SeatMap } from './seat-map';
import geography from '../hex-map/wells-v2.development.json';
import { HexLayout } from '../hex-map/hex-layout';
const unit = { id: 'foot-01', hexId: 'c02-r03', side: 'axis', label: 'Foot-01' };
const layout: HexLayout = {
  version: 1,
  ...(geography as Pick<HexLayout, 'hexes' | 'hexsides' | 'markers'>),
  units: [unit],
};
const meta: Meta<SeatMap> = {
  title: 'Workspace/Seat map',
  component: SeatMap,
  tags: ['autodocs'],
  args: {
    layout,
    audience: 'axis',
    openings: [
      {
        entry: { title: 'Movement', actionStage: 'movement' },
        opening: {
          campaignId: 'campaign-wells-fixture',
          audience: 'axis',
          stage: 'movement',
          actingElementId: unit.id,
          revision: 1,
          visibleCut: {
            movementOffers: [
              {
                elementId: unit.id,
                originLocationId: unit.hexId,
                destinationLocationId: 'c02-r04',
                totalCostNumerator: 3,
                totalCostDenominator: 2,
              },
            ],
          },
          publicActionRefs: ['fixture-ref'],
        },
      },
    ],
  },
};
export default meta;
type Story = StoryObj<SeatMap>;
export const ReviewMovement: Story = {};
