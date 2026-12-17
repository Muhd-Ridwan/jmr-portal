import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  LucideBanknote,
  LucideClock,
  LucideCircleAlert,
  LucideCircleCheck,
  LucideDynamicIcon,
  LucideFileText,
  LucideUsers,
} from '@lucide/angular';
import { AuthService } from '../../../core/auth/auth.service';
import { MyPaymentService } from '../../../core/payments/my-payment.service';
import { MyPayment, PayableService } from '../../../core/payments/payment.model';
import { Button } from '../../../shared/ui/button/button';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

type CardState = 'paid' | 'due' | 'waiting';

interface ChildCard {
  id: number;
  name: string;
  service: string;
  state: CardState;
  title: string;
  messages: string[];
}

const key = (childName: string, serviceName: string) => `${childName}|${serviceName}`;

function dueMessages(p: PayableService): string[] {
  const messages: string[] = [];
  if (p.owedMonths > 0) {
    messages.push(
      p.owedMonths === 1 ? '1 month is not paid' : `${p.owedMonths} months are not paid`,
    );
  }
  if (p.registrationOwed > 0) {
    messages.push(`Registration fee of RM ${p.registrationOwed} is not paid`);
  }
  return messages;
}

@Component({
  selector: 'app-home-dashboard',
  imports: [RouterLink, CurrencyPipe, DatePipe, LucideDynamicIcon, Button, SkeletonCards],
  templateUrl: './dashboard.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard {
  private readonly auth = inject(AuthService);
  private readonly payments = inject(MyPaymentService);

  protected readonly parentName = computed(() => this.auth.user()?.name ?? 'Parent');

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  private readonly payable = signal<PayableService[]>([]);
  // The newest payment that is started but not finished
  protected readonly unfinished = signal<MyPayment | null>(null);

  protected readonly cards = computed(() => {
    const inUnfinishedBill = new Set(
      (this.unfinished()?.lines ?? []).map((l) => key(l.childName, l.serviceName)),
    );

    return this.payable().map((p): ChildCard => {
      const base = { id: p.childServiceId, name: p.childName, service: p.serviceName };

      if (p.owedMonths > 0 || p.registrationOwed > 0) {
        return { ...base, state: 'due', title: 'Payment due', messages: dueMessages(p) };
      }
      if (inUnfinishedBill.has(key(p.childName, p.serviceName))) {
        return {
          ...base,
          state: 'waiting',
          title: 'Waiting for payment',
          messages: ['Your payment for this child is not finished'],
        };
      }
      return { ...base, state: 'paid', title: 'Paid', messages: ['Nothing to pay right now'] };
    });
  });

  protected readonly anythingDue = computed(() => this.cards().some((c) => c.state === 'due'));

  protected readonly iconPaid = LucideCircleCheck;
  protected readonly iconDue = LucideCircleAlert;
  protected readonly iconWaiting = LucideClock;

  protected readonly tasks = [
    {
      label: 'Payment history',
      hint: 'See every payment you have made',
      icon: LucideBanknote,
      route: '/home/my/payments',
    },
    {
      label: 'My children',
      hint: 'See your children and their classes',
      icon: LucideUsers,
      route: '/home/my/children',
    },
    {
      label: 'My report',
      hint: 'See a summary of your payments',
      icon: LucideFileText,
      route: '/home/my/reports',
    },
  ];

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.failed.set(false);

    try {
      const [payable, history] = await Promise.all([
        this.payments.getPayable(),
        this.payments.getHistory(),
      ]);
      this.payable.set(payable);
      this.unfinished.set(await this.settle(history.find((p) => p.status === 'Pending') ?? null));
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  // Asks the server to check an unfinished payment with the bank, so "Check again" really checks.
  private async settle(pending: MyPayment | null): Promise<MyPayment | null> {
    if (!pending) return null;
    try {
      const checked = await this.payments.check(pending.reference);
      return checked?.status === 'Pending' ? checked : null;
    } catch {
      return pending; // could not check just now, keep showing what we know
    }
  }
}
