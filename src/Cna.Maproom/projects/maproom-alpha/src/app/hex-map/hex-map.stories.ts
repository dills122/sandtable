import { type Meta, type StoryObj } from '@storybook/angular-vite';
import { HexMap } from './hex-map';
import { wellsLayout } from './wells-fixture';

const meta: Meta<HexMap> = {
  title: 'Workspace/Hex map',
  component: HexMap,
  tags: ['autodocs'],
  args: {
    layout: wellsLayout,
    ownSide: 'axis',
    selectedUnitId: 'north-rifle-01',
    allowedDestinations: [
      { hexId: 'c02-r04', cpCost: 1, costBreakdown: ['Fixture offer: 1 CP'] },
      { hexId: 'c03-r04', cpCost: 2, costBreakdown: ['Fixture terrain: 2 CP'] },
    ],
  },
};
export default meta;
type Story = StoryObj<HexMap>;
export const RaceToTheWells: Story = {};
export const VisibleLocationsOnly: Story = {
  args: {
    layout: { ...wellsLayout, hexes: wellsLayout.hexes.filter((cell) => cell.row <= 4) },
  },
};
