import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, map, tap } from 'rxjs';
import { ApiEnvelope, AuthSession, UserProfile } from './models';

const storageKey = 'universal-pos.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<AuthSession | null>(this.read());

  readonly user = computed(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);
  readonly refreshToken = computed(() => this.session()?.refreshToken ?? null);

  can(code: string): boolean {
    return this.user()?.permissions?.includes(code) ?? false;
  }

  register(body: Record<string, string>): Observable<AuthSession> {
    return this.saveFrom(this.http.post<ApiEnvelope<AuthSession>>('/api/v1/auth/register', body));
  }

  login(email: string, password: string): Observable<AuthSession> {
    return this.saveFrom(this.http.post<ApiEnvelope<AuthSession>>('/api/v1/auth/login', { email, password }));
  }

  refresh(): Observable<AuthSession> {
    return this.saveFrom(this.http.post<ApiEnvelope<AuthSession>>('/api/v1/auth/refresh', { refreshToken: this.refreshToken() }));
  }

  logout(): void {
    const refreshToken = this.refreshToken();
    this.clear();
    if (refreshToken) {
      this.http.post('/api/v1/auth/logout', { refreshToken }).subscribe({ error: () => undefined });
    }
  }

  clear(): void {
    localStorage.removeItem(storageKey);
    this.session.set(null);
  }

  private saveFrom(request: Observable<ApiEnvelope<AuthSession>>): Observable<AuthSession> {
    return request.pipe(map(response => response.data), tap(session => this.persist(session)));
  }

  private persist(session: AuthSession): void {
    localStorage.setItem(storageKey, JSON.stringify(session));
    this.session.set(session);
  }

  private read(): AuthSession | null {
    const raw = localStorage.getItem(storageKey);
    if (!raw) return null;
    try {
      return JSON.parse(raw) as AuthSession;
    } catch {
      return null;
    }
  }
}

export type { UserProfile };
