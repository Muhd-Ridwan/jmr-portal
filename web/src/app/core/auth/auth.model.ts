export type Portal = 'admin' | 'home';

export interface User {
  id: number;
  name: string;
  role: 'superadmin' | 'admin' | 'user';
}

export interface Session {
  accessToken: string;
  user: User;
}

export interface LoginRequest {
  identifier: string;
  password: string;
  portal: Portal;
  challengeToken?: string;
}

export type LoginResult =
  | { status: 'success' }
  | { status: 'invalid_credentials' }
  | { status: 'challenge_required' }
  | { status: 'too_many_attempts'; retryAfterSeconds: number }
  | { status: 'unavailable' };
