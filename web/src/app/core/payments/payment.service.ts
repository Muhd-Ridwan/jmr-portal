import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CashResult, PayableService, Quote, QuoteItem, Receipt } from './payment.model';

@Injectable({ providedIn: 'root' })
export class PaymentService {
  private readonly http = inject(HttpClient);

  getPayable(parentId: number): Promise<PayableService[]> {
    return firstValueFrom(this.http.get<PayableService[]>(`/api/parents/${parentId}/payable`));
  }

  async getQuote(parentId: number, items: QuoteItem[]): Promise<Quote | 'not_allowed'> {
    try {
      return await firstValueFrom(
        this.http.post<Quote>(`/api/parents/${parentId}/quote`, { items }),
      );
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 400) return 'not_allowed';
      throw error;
    }
  }

  async recordCash(
    parentId: number,
    requestId: string,
    items: QuoteItem[],
    expectedTotal: number,
    notes: string | null,
  ): Promise<CashResult> {
    try {
      const receipt = await firstValueFrom(
        this.http.post<Receipt>(`/api/parents/${parentId}/payments/cash`, {
          requestId,
          items,
          expectedTotal,
          notes,
        }),
      );
      return { status: 'success', receipt };
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) return { status: 'unavailable' };
      if (error.status === 401) return { status: 'signed_out' };
      const code = error.error?.code;
      if (code === 'nothing_to_pay') return { status: 'nothing_to_pay' };
      if (code === 'total_changed' || code === 'already_paid') return { status: 'total_changed' };
      if (error.status === 400) return { status: 'invalid_selection' };
      return { status: 'unavailable' };
    }
  }
}
