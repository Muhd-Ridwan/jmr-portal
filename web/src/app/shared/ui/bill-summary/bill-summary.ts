import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { billRowsOf } from '../../../core/payments/bill';
import { Quote } from '../../../core/payments/payment.model';

@Component({
  selector: 'app-bill-summary',
  imports: [CurrencyPipe, DatePipe],
  template: `
    @for (row of rows(); track row.childServiceId) {
      <div class="flex justify-between gap-3 py-1">
        <p class="text-lg">
          <strong>{{ row.name }}</strong
          ><br />
          {{ row.months }} {{ row.months === 1 ? 'month' : 'months' }}:
          {{ row.first | date: 'MMMM y' }} to {{ row.last | date: 'MMMM y' }}
        </p>
        <p class="text-lg font-bold">{{ row.amount | currency: 'MYR' : 'RM ' : '1.2-2' }}</p>
      </div>
    }

    @for (reg of quote().registrations; track reg.childServiceId) {
      <div class="flex justify-between gap-3 py-1">
        <p class="text-lg">Registration: {{ reg.childName }}, {{ reg.serviceName }}</p>
        <p class="text-lg font-bold">{{ reg.amount | currency: 'MYR' : 'RM ' : '1.2-2' }}</p>
      </div>
    }

    <div class="flex justify-between gap-3 border-t border-white/30 mt-3 pt-3">
      <p class="text-xl font-bold">{{ totalLabel() }}</p>
      <p class="text-xl font-bold">{{ quote().total | currency: 'MYR' : 'RM ' : '1.2-2' }}</p>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BillSummary {
  readonly quote = input.required<Quote>();
  readonly totalLabel = input('Total');

  protected readonly rows = computed(() => billRowsOf(this.quote()));
}
