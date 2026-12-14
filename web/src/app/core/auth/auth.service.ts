import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LoginRequest, LoginResult, Session } from './auth.model';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(null);

  readonly user = computed(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);

  async login(request: LoginRequest): Promise<LoginResult> {
    try {
      const session = await firstValueFrom(this.http.post<Session>('/api/auth/login', request));
      this.session.set(session);
      localStorage.setItem('portal', request.portal);
      return { status: 'success' };
    } catch (error) {
      return toLoginResult(error);
    }
  }

  private renewing: Promise<boolean> | null = null;
  /**
   * After a page reload, gets a new access token using the refresh cookie
   */
  async restore(): Promise<boolean> {
    return this.session() ? true : this.renew();
  }

  /**
   * Requests made at the same time share one call, because a refresh token works only once
   * @returns
   */
  renew(): Promise<boolean> {
    this.renewing ??= this.requestSession().finally(() => (this.renewing = null));
    return this.renewing;
  }

  private async requestSession(): Promise<boolean> {
    try {
      this.session.set(await firstValueFrom(this.http.post<Session>('/api/auth/refresh', {})));
      return true;
    } catch {
      this.session.set(null);
      return false;
    }
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/logout', {})).catch(() => undefined);
    this.session.set(null);
  }
}

function toLoginResult(error: unknown): LoginResult {
  if (!(error instanceof HttpErrorResponse)) return { status: 'unavailable' };

  switch (error.error?.code) {
    case 'invalid_credentials':
      return { status: 'invalid_credentials' };
    case 'challenge_required':
      return { status: 'challenge_required' };
    case 'too_many_attempts':
    case 'busy':
      return {
        status: 'too_many_attempts',
        retryAfterSeconds: error.error.retryAfterSeconds ?? 60,
      };
    default:
      return { status: 'unavailable' };
  }
}
