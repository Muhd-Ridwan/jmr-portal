export interface ServiceType {
  id: number;
  name: string;
  monthlyFee: number;
  registrationFee: number;
}

export interface NewChild {
  name: string;
  dateOfBirth: string | null;
  serviceTypeIds: number[];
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
