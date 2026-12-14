import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type ActivationResult =
  'ok' | 'invalid_code' | 'weak_password' | 'too_many_attempts' | 'unavailable';

@Injectable({ providedIn: 'root' })
export class ActivationService {
  private readonly http = inject(HttpClient);

  requestCode(identifier: string): Promise<ActivationResult> {
    return this.post('request', { identifier });
  }

  verify(identifier: string, code: string): Promise<ActivationResult> {
    return this.post('verify', { identifier, code });
  }

  setPassword(identifier: string, code: string, password: string): Promise<ActivationResult> {
    return this.post('password', { identifier, code, password });
  }

  private async post(action: string, body: object): Promise<ActivationResult> {
    try {
      await firstValueFrom(this.http.post(`/api/auth/activate/${action}`, body));
      return 'ok';
    } catch (error) {
      const code = error instanceof HttpErrorResponse ? error.error?.code : null;
      return code === 'invalid_code' || code === 'weak_password' || code === 'too_many_attempts'
        ? code
        : 'unavailable';
    }
  }
}
