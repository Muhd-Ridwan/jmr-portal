export interface PayableService {
  childServiceId: number;
  childName: string;
  serviceName: string;
  monthlyFee: number;
  owedMonths: number;
  registrationOwed: number;
}

export interface QuoteItem {
  childServiceId: number;
  untilMonth: string;
}

export interface QuoteFee {
  childServiceId: number;
  childName: string;
  serviceName: string;
  month: string;
  amount: number;
}

export interface QuoteRegistration {
  childServiceId: number;
  childName: string;
  serviceName: string;
  amount: number;
}

export interface Quote {
  fees: QuoteFee[];
  registrations: QuoteRegistration[];
  total: number;
}

export interface Receipt {
  id: number;
  reference: string;
  total: number;
  paidAt: string;
}

export type CashResult =
  | { status: 'success'; receipt: Receipt }
  | {
      status:
        'nothing_to_pay' | 'total_changed' | 'invalid_selection' | 'signed_out' | 'unavailable';
    };

export interface MyPaymentLine {
  childName: string;
  serviceName: string;
  month: string | null;
  amount: number;
}

export interface MyPayment {
  reference: string;
  status: string;
  method: string;
  total: number;
  createdAt: string;
  paidAt: string | null;
  expiresAt: string | null;
  paymentUrl: string | null;
  lines: MyPaymentLine[];
}

export type OnlineResult =
  | { status: 'success'; paymentUrl: string }
  | {
      status:
        | 'nothing_to_pay'
        | 'total_changed'
        | 'restart'
        | 'still_preparing'
        | 'gateway_unavailable'
        | 'signed_out'
        | 'unavailable';
    };
