import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideChevronDown, LucideDynamicIcon } from '@lucide/angular';
import { MyPaymentService } from '../../../core/payments/my-payment.service';
import { MyPayment } from '../../../core/payments/payment.model';
import { Button } from '../../../shared/ui/button/button';
import { PaymentLines } from '../../../shared/ui/payment-lines/payment-lines';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

const TONES = {
  good: 'bg-accent/20 text-accent border-accent/60',
  wait: 'bg-amber-900/40 text-amber-200 border-amber-400/60',
  bad: 'bg-red-900/60 text-red-100 border-red-400/60',
};

const METHODS: Record<string, string> = {
  Cash: 'Cash',
  BankTransfer: 'Online banking',
  Qr: 'QR payment',
};

// The API never returns more than this many payments.
const API_LIMIT = 50;

@Component({
  selector: 'app-my-payments',
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    LucideDynamicIcon,
    Button,
    PaymentLines,
    SkeletonCards,
  ],
  templateUrl: './payments.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Payments {
  private readonly service = inject(MyPaymentService);

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly payments = signal<MyPayment[]>([]);

  protected readonly limit = API_LIMIT;
  protected readonly iconOpen = LucideChevronDown;

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.failed.set(false);
    try {
      this.payments.set(await this.service.getHistory());
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected badge(p: MyPayment): { label: string; classes: string } {
    switch (p.status) {
      case 'Paid':
        return { label: 'Paid', classes: TONES.good };
      case 'Pending':
        return {
          label: p.paymentUrl ? 'Waiting for payment' : 'Being checked',
          classes: TONES.wait,
        };
      case 'AwaitingReview':
        return { label: 'Being reviewed', classes: TONES.wait };
      case 'Expired':
        return { label: 'Expired', classes: TONES.bad };
      case 'Failed':
        return { label: 'Failed', classes: TONES.bad };
      default:
        return { label: 'Not completed', classes: TONES.bad };
    }
  }

  protected methodName(p: MyPayment): string {
    return METHODS[p.method] ?? p.method;
  }
}
