import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ADMIN_APP, firstPath, usesCounter } from '../core/access';
import { AuthService } from '../core/auth.service';
import { apiMessage } from '../core/models';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink],
  template: `
    <section class="auth-screen">
      <div class="auth-story">
        <div>
          <p class="eyebrow">Universal Cloud POS</p>
          <h1>The counter stays open.</h1>
          <p>Retail checkout for Sri Lanka and beyond. Scan, take cash, print the bill, and keep stock honest.</p>
        </div>
        <p>Web register · one business · one counter</p>
      </div>
      <div class="auth-panel">
        <form class="card" (ngSubmit)="submit()">
          <h2>Sign in</h2>
          <label>Email <input name="email" type="email" [(ngModel)]="email" required /></label>
          <label>Password <input name="password" type="password" [(ngModel)]="password" required /></label>
          <p class="error">{{ error() }}</p>
          <button class="btn" [disabled]="busy()">Sign in</button>
          <p class="muted">New shop? <a routerLink="/register">Create a business</a></p>
          <p class="muted">Back office? <a [href]="admin">Open admin</a></p>
        </form>
      </div>
    </section>
  `
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly admin = ADMIN_APP;
  email = '';
  password = '';
  readonly error = signal('');
  readonly busy = signal(false);

  submit(): void {
    this.busy.set(true);
    this.error.set('');
    this.auth.login(this.email, this.password).subscribe({
      next: session => {
        if (!usesCounter(session.user.permissions)) {
          window.location.href = this.admin;
          return;
        }
        void this.router.navigateByUrl(firstPath(session.user.permissions));
      },
      error: (err) => {
        this.error.set(apiMessage(err));
        this.busy.set(false);
      }
    });
  }
}
