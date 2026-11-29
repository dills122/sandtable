import { type Meta, type StoryObj } from '@storybook/angular-vite';
import { ScenarioPanel } from './scenario-panel';
import { ScenarioTally, TurnCard } from './layout-provider';

const binding = {
  version: 1 as const,
  campaignId: 'campaign-wells-fixture',
  audience: 'axis' as const,
  observationRevision: 'sample',
};
const row = (turn: number) => ({
  turn,
  axis: { wellsHeld: turn - 1, cumulativeLosses: 1 },
  commonwealth: { wellsHeld: 1, cumulativeLosses: 2 },
});
const tally: ScenarioTally = {
  ...binding,
  wells: [],
  current: row(2),
  history: [row(1)],
  endSummary: null,
};
const card: TurnCard = {
  ...binding,
  turn: 2,
  totalTurns: 3,
  initiative: 'Sample: South first',
  weather: 'Sample: sandstorm',
};
const meta: Meta<ScenarioPanel> = {
  title: 'Workspace/Scenario preview',
  component: ScenarioPanel,
  tags: ['autodocs'],
  args: { tally, card },
};
export default meta;
type Story = StoryObj<ScenarioPanel>;
export const TurnTwo: Story = {};
export const Complete: Story = {
  args: {
    card: { ...card, turn: 3 },
    tally: {
      ...tally,
      current: row(3),
      history: [row(1), row(2), row(3)],
      endSummary: 'Sample result: North holds two wells; South holds one.',
    },
  },
};
