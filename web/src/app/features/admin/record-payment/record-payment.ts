import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  CashResult,
  PayableService,
  Quote,
  QuoteItem,
  Receipt,
} from '../../../core/payments/payment.model';
import { PaymentService } from '../../../core/payments/payment.service';
import { Button } from '../../../shared/ui/button/button';
import { FormField } from '../../../shared/ui/form-field/form-field';
import { SkeletonCards } from '../../../shared/ui/skeleton-cards/skeleton-cards';

type Step = 1 | 2 | 3;

interface BillRow {
  childServiceId: number;
  name: string;
  months: number;
  first: string;
  last: string;
  amount: number;
}

const SHORTCUTS = [
  { label: 'Only what is owed now', months: 0 },
  { label: 'Next 3 months', months: 3 },
  { label: 'Next 6 months', months: 6 },
  { label: 'Next 12 months', months: 12 },
];

const MESSAGES: Record<Exclude<CashResult['status'], 'success'>, string> = {
  nothing_to_pay: 'Everything you chose has already been paid. Go back and check again.',
  total_changed: 'The amount has changed, so nothing was saved. Please check the new bill.',
  invalid_selection: 'Something in this choice is not allowed. Go back and check the months.',
  signed_out: 'You have been signed out. Please sign in again.',
  unavailable: 'We could not save just now. Please press Save again in a moment.',
};

function monthValue(offset: number): string {
  const now = new Date();
  const month = new Date(now.getFullYear(), now.getMonth() + offset, 1);
  return `${month.getFullYear()}-${String(month.getMonth() + 1).padStart(2, '0')}-01`;
}

@Component({
  selector: 'app-record-payment',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    CurrencyPipe,
    DatePipe,
    Button,
    FormField,
    SkeletonCards,
  ],
  templateUrl: './record-payment.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecordPayment {
  private readonly payments = inject(PaymentService);
  private readonly parentId = Number(inject(ActivatedRoute).snapshot.paramMap.get('id'));

  protected readonly parentName =
    (history.state as { name?: string } | null)?.name ?? 'this parent';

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
  protected readonly receipt = signal<Receipt | null>(null);
  protected readonly notes = new FormControl('', { nonNullable: true });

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

  // Monthly fees of the quote, grouped per child and service for a short bill.
  protected readonly billRows = computed<BillRow[]>(() => {
    const quote = this.quote();
    if (!quote) return [];

    const rows = new Map<number, BillRow>();
    for (const fee of quote.fees) {
      const row = rows.get(fee.childServiceId) ?? {
        childServiceId: fee.childServiceId,
        name: `${fee.childName}, ${fee.serviceName}`,
        months: 0,
        first: fee.month,
        last: fee.month,
        amount: 0,
      };
      row.months += 1;
      row.last = fee.month; // THE SERVER SEND THE MONTH IN ORDER
      row.amount += fee.amount;
      rows.set(fee.childServiceId, row);
    }
    return [...rows.values()];
  });

  private requestId = '';
  private lastUntil = monthValue(0);
  private quoteTicket = 0;

  constructor() {
    void this.load();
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

  // One big shortcut buttons
  protected setAll(value: string): void {
    this.lastUntil = value;
    this.chosen.update((current) =>
      Object.fromEntries(Object.keys(current).map((id) => [id, value])),
    );
    void this.refreshQuote();
  }

  // Month Dropdown of one service.
  protected setOne(id: number, value: string): void {
    this.chosen.update((current) => ({ ...current, [id]: value }));
    void this.refreshQuote();
  }

  protected toCheck(): void {
    if (!this.canContinue()) return;
    // A new id for every new bill. Svaing again with the same id can never pay twice.
    this.requestId = crypto.randomUUID();
    this.goTo(2);
  }

  protected async save(): Promise<void> {
    const shown = this.quote();
    if (this.busy() || !shown) return;
    this.busy.set(true);
    this.message.set('');

    const result = await this.payments.recordCash(
      this.parentId,
      this.requestId,
      this.items(),
      shown.total,
      this.notes.value.trim() || null,
    );
    this.busy.set(false);

    if (result.status === 'success') {
      this.receipt.set(result.receipt);
      this.goTo(3);
    } else if (result.status === 'total_changed') {
      // back to step 1 with a fresh bill.
      this.goTo(1);
      this.message.set(MESSAGES.total_changed);
      await Promise.all([this.load(), this.refreshQuote()]);
    } else {
      this.message.set(MESSAGES[result.status]);
    }
  }

  protected async another(): Promise<void> {
    this.chosen.set({});
    this.quote.set(null);
    this.receipt.set(null);
    this.notes.reset();
    this.lastUntil = monthValue(0);
    this.goTo(1);
    await this.load();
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

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.services.set(await this.payments.getPayable(this.parentId));
    } catch {
      this.message.set('We could not load this family. Please go back and try again.');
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
      const quote = await this.payments.getQuote(this.parentId, items);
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
