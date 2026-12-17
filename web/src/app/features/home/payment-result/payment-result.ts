import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  LucideCircleAlert,
  LucideCircleCheck,
  LucideClock,
  LucideDynamicIcon,
} from '@lucide/angular';
import { MyPaymentService } from '../../../core/payments/my-payment.service';
import { MyPayment } from '../../../core/payments/payment.model';
import { Button } from '../../../shared/ui/button/button';
import { PaymentLines } from '../../../shared/ui/payment-lines/payment-lines';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

const POLL_MS = 4000;
const MAX_POLLS = 30; // 2 MINUTES

const sleep = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms));

@Component({
  selector: 'app-payment-result',
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    LucideDynamicIcon,
    Button,
    PaymentLines,
    SkeletonCards,
  ],
  templateUrl: './payment-result.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentResult {
  private readonly payments = inject(MyPaymentService);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;

  // Only order_id is used to find the payment. What our database says is what is shown.
  private readonly reference = this.query.get('order_id') ?? '';
  // status_id only changes the wording. It never decides whether a payment is paid.
  protected readonly bankSaysFailed = this.query.get('status_id') === '3';

  protected readonly loading = signal(true);
  protected readonly checking = signal(false);
  protected readonly failed = signal(false);
  protected readonly payment = signal<MyPayment | null>(null);

  protected readonly iconPaid = LucideCircleCheck;
  protected readonly iconWaiting = LucideClock;
  protected readonly iconProblem = LucideCircleAlert;

  private stopped = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => (this.stopped = true));
    void this.recheck();
  }

  // Looks once, then keeps looking every few seconds while the payment is still Pending.
  protected async recheck(): Promise<void> {
    if (this.checking()) return;
    if (!this.reference) {
      this.loading.set(false);
      return;
    }

    this.checking.set(true);
    try {
      await this.fetch();
      this.loading.set(false);

      for (let i = 0; i < MAX_POLLS && this.waitingForBank() && !this.stopped; i++) {
        await sleep(POLL_MS);
        if (this.stopped) return;
        await this.fetch();
      }
    } finally {
      this.checking.set(false);
    }
  }

  private waitingForBank(): boolean {
    return this.payment()?.status === 'Pending' && !this.bankSaysFailed;
  }

  private async fetch(): Promise<void> {
    try {
      this.payment.set(await this.payments.check(this.reference));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }
}
