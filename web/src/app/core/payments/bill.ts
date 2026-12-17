import { MyPaymentLine, Quote } from './payment.model';

export interface BillRow {
  childServiceId: number;
  name: string;
  months: number;
  first: string;
  last: string;
  amount: number;
}

export const SHORTCUTS = [
  { label: 'Only what is owed now', months: 0 },
  { label: 'Next 3 months', months: 3 },
  { label: 'Next 6 months', months: 6 },
  { label: 'Next 12 months', months: 12 },
];

// FIRST DAY OF THE MONTH, OFFSET MONTHS FROM NOW
export function monthValue(offset: number): string {
  const now = new Date();
  const month = new Date(now.getFullYear(), now.getMonth() + offset, 1);
  return `${month.getFullYear()}-${String(month.getMonth() + 1).padStart(2, '0')}-01`;
}

// MONTHLY FEES OF A QUOTE, GROUPED PER CHILD AND SERVICE FOR A SHORT BILL
export function billRowsOf(quote: Quote | null): BillRow[] {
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
    row.last = fee.month;
    row.amount += fee.amount;
    rows.set(fee.childServiceId, row);
  }
  return [...rows.values()];
}

export interface PaidGroup {
  name: string;
  months: number;
  first: string;
  last: string;
  amount: number;
}

export interface PaidRegistration {
  name: string;
  amount: number;
}

// The lines of a payment, grouped per child and service. A line without a month is a registration fee.
export function groupLines(lines: MyPaymentLine[]): {
  groups: PaidGroup[];
  registrations: PaidRegistration[];
} {
  const groups = new Map<string, PaidGroup>();
  const registrations: PaidRegistration[] = [];

  for (const line of lines) {
    const name = `${line.childName}, ${line.serviceName}`;

    if (line.month === null) {
      registrations.push({ name, amount: line.amount });
      continue;
    }

    const group = groups.get(name) ?? {
      name,
      months: 0,
      first: line.month,
      last: line.month,
      amount: 0,
    };
    group.months += 1;
    group.last = line.month; // the server sends the months in order
    group.amount += line.amount;
    groups.set(name, group);
  }

  return { groups: [...groups.values()], registrations };
}
