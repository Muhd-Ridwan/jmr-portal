import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { groupLines } from '../../../core/payments/bill';
import { MyPaymentLine } from '../../../core/payments/payment.model';

@Component({
  selector: 'app-payment-lines',
  imports: [CurrencyPipe, DatePipe],
  template: `
    @for (group of grouped().groups; track group.name) {
      <div class="flex justify-between gap-3 py-1">
        <p class="text-lg">
          <strong>{{ group.name }}</strong
          ><br />
          {{ group.months }} {{ group.months === 1 ? 'month' : 'months' }}:
          {{ group.first | date: 'MMMM y' }} to {{ group.last | date: 'MMMM y' }}
        </p>
        <p class="text-lg font-bold">{{ group.amount | currency: 'MYR' : 'RM ' : '1.2-2' }}</p>
      </div>
    }

    @for (reg of grouped().registrations; track reg.name) {
      <div class="flex justify-between gap-3 py-1">
        <p class="text-lg">Registration: {{ reg.name }}</p>
        <p class="text-lg font-bold">{{ reg.amount | currency: 'MYR' : 'RM ' : '1.2-2' }}</p>
      </div>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentLines {
  readonly lines = input.required<MyPaymentLine[]>();

  protected readonly grouped = computed(() => groupLines(this.lines()));
}
