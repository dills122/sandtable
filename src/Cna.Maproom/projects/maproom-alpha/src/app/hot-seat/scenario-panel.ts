import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ScenarioTally, TurnCard } from './layout-provider';

@Component({
  selector: 'mr-scenario-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section aria-label="Race to the Wells" class="scenario">
      <h2>Race to the Wells</h2>
      @if (fixture()) {
        <p>Mock scenario data · Preview result, not an official outcome</p>
      }
      <p>
        Hold more wells after Turn 3. Ties go to the side with less strength lost; otherwise draw.
      </p>
      @if (card(); as card) {
        <h3>Turn {{ card.turn }} of {{ card.totalTurns }}</h3>
        <dl>
          <dt>Initiative</dt>
          <dd>{{ card.initiative }}</dd>
          <dt>Weather</dt>
          <dd>{{ card.weather }}</dd>
        </dl>
      }
      @if (tally(); as tally) {
        <h3>Running tally</h3>
        <p>
          {{ tally.current.turn === 0 ? 'Initial tally' : 'Through turn ' + tally.current.turn }}
        </p>
        <div role="status" aria-atomic="true">
          <p>
            <strong>Axis: {{ tally.current.axis.wellsHeld }}/3 wells</strong> · losses
            {{ tally.current.axis.cumulativeLosses }}
          </p>
          <p>
            <strong>Commonwealth: {{ tally.current.commonwealth.wellsHeld }}/3 wells</strong> ·
            losses
            {{ tally.current.commonwealth.cumulativeLosses }}
          </p>
        </div>
        <details>
          <summary>Completed turns</summary>
          <table>
            <caption>
              Wells held and cumulative strength lost
            </caption>
            <thead>
              <tr>
                <th scope="col">Turn</th>
                <th scope="col">Axis</th>
                <th scope="col">Commonwealth</th>
              </tr>
            </thead>
            <tbody>
              @for (row of tally.history; track row.turn) {
                <tr>
                  <th scope="row">{{ row.turn }}</th>
                  <td>{{ row.axis.wellsHeld }}/3 · {{ row.axis.cumulativeLosses }} lost</td>
                  <td>
                    {{ row.commonwealth.wellsHeld }}/3 ·
                    {{ row.commonwealth.cumulativeLosses }} lost
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="3">No completed turns</td>
                </tr>
              }
            </tbody>
          </table>
        </details>
        @if (tally.endSummary) {
          <h3>Scenario complete</h3>
          <p>{{ tally.endSummary }}</p>
        }
      }
    </section>
  `,
  styles: [
    `
      .scenario {
        background: var(--color-panel);
        border: 1px solid var(--color-rule-strong);
        padding: var(--space-md);
        overflow-wrap: anywhere;
      }
      h2,
      h3,
      dl,
      p {
        margin: 0 0 var(--space-sm);
      }
      dl {
        display: grid;
        grid-template-columns: auto 1fr;
        column-gap: var(--space-sm);
      }
      [role='status'] {
        border-block: 1px solid var(--color-rule);
        padding-top: var(--space-sm);
        margin-bottom: var(--space-sm);
      }
      dt {
        font-weight: 600;
      }
      dd {
        margin: 0 0 var(--space-sm);
      }
      caption {
        padding-block: var(--space-sm);
      }
      summary {
        cursor: pointer;
        font-weight: 600;
      }
      table {
        overflow-wrap: anywhere;
        table-layout: fixed;
        width: 100%;
        border-collapse: collapse;
      }
      th,
      td {
        border-bottom: 1px solid var(--color-rule);
        padding: var(--space-xs);
        text-align: left;
      }
    `,
  ],
})
export class ScenarioPanel {
  readonly fixture = input(true);
  readonly tally = input<ScenarioTally>();
  readonly card = input<TurnCard>();
}
