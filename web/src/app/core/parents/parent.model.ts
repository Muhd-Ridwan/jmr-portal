export interface ServiceType {
  id: number;
  name: string;
  monthlyFee: number;
  registrationFee: number;
  exclusiveGroup: string | null;
}

export interface NewChildService {
  serviceTypeId: number;
  startsThisMonth: boolean;
}
export interface NewChild {
  name: string;
  dateOfBirth: string | null;
  services: NewChildService[];
}

export interface NewParent {
  name: string;
  phone: string;
  email: string | null;
  address: string | null;
  children: NewChild[];
}

export type RegisterResult =
  | 'success'
  | 'phone_taken'
  | 'email_taken'
  | 'invalid_phone'
  | 'invalid_details'
  | 'signed_out'
  | 'unavailable';

export interface ParentSummary {
  id: number;
  name: string;
  phone: string | null;
  email: string | null;
  activated: boolean;
  children: string[];
}

export interface ActivationCode {
  code: string;
  phone: string;
  expiresInHours: number;
}
