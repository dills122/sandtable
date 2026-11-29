import { type Meta, type StoryObj } from '@storybook/angular-vite';
import { SeatMap } from './seat-map';
import { wellsLayout } from '../hex-map/wells-fixture';
const unit = wellsLayout.units[0];
const meta: Meta<SeatMap> = {
  title: 'Workspace/Seat map',
  component: SeatMap,
  tags: ['autodocs'],
  args: {
    layout: { ...wellsLayout, units: [unit] },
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
