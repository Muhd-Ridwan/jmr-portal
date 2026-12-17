import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { monthValue, SHORTCUTS } from '../../../core/payments/bill';
import { MyPaymentService } from '../../../core/payments/my-payment.service';
import {
  OnlineResult,
  PayableService,
  Quote,
  QuoteItem,
} from '../../../core/payments/payment.model';
import { BillSummary } from '../../../shared/ui/bill-summary/bill-summary';
import { Button } from '../../../shared/ui/button/button';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

type Step = 1 | 2;

const MESSAGES: Record<Exclude<OnlineResult['status'], 'success'>, string> = {
  nothing_to_pay: 'Everything you chose has already been paid. Please check your choice again.',
  total_changed: 'The amount has changed, so nothing was paid. Please check the new bill.',
  restart: 'Something changed, so nothing was paid. Please check your choice again.',
  still_preparing:
    'Your payment is still being prepared. Please press the button again in a moment.',
  gateway_unavailable:
    'The online payment service is not working just now. Nothing was charged. Please try again in a few minutes.',
  signed_out: 'You have been signed out. Please sign in again.',
  unavailable: 'We could not start the payment just now. Nothing was charged. Please try again.',
};

@Component({
  selector: 'app-pay',
  imports: [CurrencyPipe, DatePipe, RouterLink, Button, BillSummary, SkeletonCards],
  templateUrl: './pay.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // If the browser's Back button restores this page from its cache, the button must work again.
  host: { '(window:pageshow)': 'restored($event)' },
})
export class Pay {
  private readonly payments = inject(MyPaymentService);

  protected readonly step = signal<Step>(1);
  protected readonly loading = signal(true);
  protected readonly quoting = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  // Problems with the bill itself are shown inside the bill area.
  protected readonly billError = signal('');
  protected readonly services = signal<PayableService[]>([]);
  protected readonly chosen = signal<Record<number, string>>({});
  protected readonly quote = signal<Quote | null>(null);

  protected readonly shortcuts = SHORTCUTS.map((s) => ({ ...s, value: monthValue(s.months) }));
  protected readonly monthOptions = Array.from({ length: 13 }, (_, i) => monthValue(i));

  protected readonly tickedCount = computed(() => Object.keys(this.chosen()).length);

  protected readonly activeShortcut = computed(() => {
    const values = Object.values(this.chosen());
    return values.length > 0 && values.every((v) => v === values[0]) ? values[0] : '';
  });

  protected readonly canContinue = computed(() => {
    const quote = this.quote();
    return (
      !this.quoting() && quote !== null && (quote.fees.length > 0 || quote.registrations.length > 0)
    );
  });

  private requestId = '';
  private lastUntil = monthValue(0);
  private quoteTicket = 0;

  constructor() {
    void this.load(true);
  }

  restored(event: PageTransitionEvent): void {
    if (event.persisted) this.busy.set(false);
  }

  protected isTicked(id: number): boolean {
    return id in this.chosen();
  }

  protected untilOf(id: number): string {
    return this.chosen()[id] ?? monthValue(0);
  }

  protected toggle(id: number): void {
    this.chosen.update((current) => {
      const next = { ...current };
      if (id in next) delete next[id];
      else next[id] = this.lastUntil;
      return next;
    });
    void this.refreshQuote();
  }

  // One of the big shortcut buttons.
  protected setAll(value: string): void {
    this.lastUntil = value;
    this.chosen.update((current) =>
      Object.fromEntries(Object.keys(current).map((id) => [id, value])),
    );
    void this.refreshQuote();
  }

  // The month dropdown of one service.
  protected setOne(id: number, value: string): void {
    this.chosen.update((current) => ({ ...current, [id]: value }));
    void this.refreshQuote();
  }

  protected toCheck(): void {
    if (!this.canContinue()) return;
    // A new id for every new bill. Pressing the pay button again with the same id never makes a second bill.
    this.requestId = crypto.randomUUID();
    this.goTo(2);
  }

  protected async pay(): Promise<void> {
    const shown = this.quote();
    if (this.busy() || !shown) return;
    this.busy.set(true);
    this.message.set('');

    const result = await this.payments.startOnline(this.requestId, this.items(), shown.total);

    if (result.status === 'success') {
      // Stay busy on purpose: the page is leaving, so a second click cannot start a second payment.
      window.location.assign(result.paymentUrl);
      return;
    }

    this.busy.set(false);

    switch (result.status) {
      case 'nothing_to_pay':
      case 'total_changed':
      case 'restart':
        // Back to step 1 with a fresh bill.
        this.goTo(1);
        this.message.set(MESSAGES[result.status]);
        await Promise.all([this.load(false), this.refreshQuote()]);
        break;

      case 'gateway_unavailable':
        // The server closed this attempt as Failed, so the same id would be refused. Start a new attempt.
        this.requestId = crypto.randomUUID();
        this.message.set(MESSAGES[result.status]);
        break;

      default:
        this.message.set(MESSAGES[result.status]);
    }
  }

  protected goTo(step: Step): void {
    this.message.set('');
    this.step.set(step);
    window.scrollTo(0, 0);
  }

  private items(): QuoteItem[] {
    return Object.entries(this.chosen()).map(([id, untilMonth]) => ({
      childServiceId: Number(id),
      untilMonth,
    }));
  }

  // preselect: tick every child and work out the first bill (only when the page opens).
  private async load(preselect: boolean): Promise<void> {
    this.loading.set(true);
    try {
      const services = await this.payments.getPayable();
      this.services.set(services);

      if (preselect) {
        const owing = services.some((s) => s.owedMonths > 0 || s.registrationOwed > 0);
        this.lastUntil = monthValue(owing ? 0 : 3);
        this.chosen.set(
          Object.fromEntries(services.map((s) => [s.childServiceId, this.lastUntil])),
        );
        await this.refreshQuote();
      }
    } catch {
      this.message.set('We could not load your fees. Please go back and try again.');
    } finally {
      this.loading.set(false);
    }
  }

  private async refreshQuote(): Promise<void> {
    this.billError.set('');
    const items = this.items();
    if (items.length === 0) {
      this.quoteTicket++;
      this.quote.set(null);
      this.quoting.set(false);
      return;
    }

    const ticket = ++this.quoteTicket;
    this.quoting.set(true);
    try {
      const quote = await this.payments.getQuote(items);
      if (ticket !== this.quoteTicket) return; // a newer choice was made, ignore this answer

      if (quote === 'not_allowed') {
        this.quote.set(null);
        this.billError.set('That choice is not allowed. Please change the month.');
      } else {
        this.quote.set(quote);
      }
    } catch {
      if (ticket !== this.quoteTicket) return;
      this.quote.set(null);
      this.billError.set('We could not work out the bill. Please try again.');
    } finally {
      if (ticket === this.quoteTicket) this.quoting.set(false);
    }
  }
}
