import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { MyPayment, PayableService, OnlineResult, Quote, QuoteItem } from './payment.model';

interface OnlineStarted {
  reference: string;
  total: number;
  paymentUrl: string;
}

@Injectable({ providedIn: 'root' })
export class MyPaymentService {
  private readonly http = inject(HttpClient);

  getPayable(): Promise<PayableService[]> {
    return firstValueFrom(this.http.get<PayableService[]>('/api/my/payable'));
  }

  getHistory(): Promise<MyPayment[]> {
    return firstValueFrom(this.http.get<MyPayment[]>('/api/my/payments'));
  }

  // null means this payment does not exist for this parent.
  async getOne(reference: string): Promise<MyPayment | null> {
    try {
      return await firstValueFrom(
        this.http.get<MyPayment>(`/api/my/payments/${encodeURIComponent(reference)}`),
      );
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) return null;
      throw error;
    }
  }

  // Asks the server to check with the bank first, then returns the payment. For the result page.
  async check(reference: string): Promise<MyPayment | null> {
    try {
      return await firstValueFrom(
        this.http.post<MyPayment>(`/api/my/payments/${encodeURIComponent(reference)}/check`, {}),
      );
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) return null;
      throw error;
    }
  }

  async getQuote(items: QuoteItem[]): Promise<Quote | 'not_allowed'> {
    try {
      return await firstValueFrom(this.http.post<Quote>('/api/my/quote', { items }));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 400) return 'not_allowed';
      throw error;
    }
  }

  async startOnline(
    requestId: string,
    items: QuoteItem[],
    expectedTotal: number,
  ): Promise<OnlineResult> {
    try {
      const started = await firstValueFrom(
        this.http.post<OnlineStarted>('/api/my/payments/online', {
          requestId,
          items,
          expectedTotal,
        }),
      );
      return { status: 'success', paymentUrl: started.paymentUrl };
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) return { status: 'unavailable' };
      if (error.status === 401) return { status: 'signed_out' };
      if (error.status === 503) return { status: 'gateway_unavailable' };

      switch (error.error?.code) {
        case 'nothing_to_pay':
          return { status: 'nothing_to_pay' };
        case 'total_changed':
          return { status: 'total_changed' };
        case 'still_preparing':
          return { status: 'still_preparing' };
        case 'already_finished':
        case 'already_paid':
        case 'request_id_reused':
        case 'invalid_selection':
        case 'invalid_request':
          return { status: 'restart' };
        default:
          return { status: 'unavailable' };
      }
    }
  }
}
