import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { NewParent, RegisterResult, ServiceType } from './parent.model';

@Injectable({ providedIn: 'root' })
export class ParentService {
  private readonly http = inject(HttpClient);

  getServiceTypes(): Promise<ServiceType[]> {
    return firstValueFrom(this.http.get<ServiceType[]>('/api/service-types'));
  }

  async register(parent: NewParent): Promise<RegisterResult> {
    try {
      await firstValueFrom(this.http.post('/api/parents', parent));
      return 'success';
    } catch (error) {
      return toRegisterResult(error);
    }
  }
}

function toRegisterResult(error: unknown): RegisterResult {
  if (!(error instanceof HttpErrorResponse)) return 'unavailable';
  if (error.status === 401) return 'signed_out';

  switch (error.error?.code) {
    case 'phone_taken':
    case 'email_taken':
    case 'invalid_phone':
      return error.error.code;
    default:
      return error.status === 400 ? 'invalid_details' : 'unavailable';
  }
}
