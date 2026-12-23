export interface AuthUser {
  sub: string;
  email: string | null;
  preferredUsername: string | null;
  roles: string[];
}
