import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { REGISTER_APP, firstPath, usesAdmin } from '../core/access';
import { AuthService } from '../core/auth.service';
import { apiMessage } from '../core/models';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  template: `
    <section class="auth-screen">
      <div class="auth-story">
        <div>
          <p class="eyebrow">Universal Cloud POS</p>
          <h1>The office behind the counter.</h1>
          <p>Owners run the business and the team. Inventory keeps stock. Finance reads the numbers.</p>
        </div>
        <p>Admin · separate from the register</p>
      </div>
      <div class="auth-panel">
        <form class="card" (ngSubmit)="submit()">
          <h2>Admin sign in</h2>
          <label>Email <input name="email" type="email" [(ngModel)]="email" required /></label>
          <label>Password <input name="password" type="password" [(ngModel)]="password" required /></label>
          <p class="error">{{ error() }}</p>
          <button class="btn" [disabled]="busy()">Sign in</button>
          <p class="muted">Selling today? <a [href]="register">Open the register</a></p>
          <p class="muted">New shop? <a [href]="register + '/register'">Create a business</a></p>
        </form>
      </div>
    </section>
  `
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly register = REGISTER_APP;
  email = '';
  password = '';
  readonly error = signal('');
  readonly busy = signal(false);

  submit(): void {
    this.busy.set(true);
    this.error.set('');
    this.auth.login(this.email, this.password).subscribe({
      next: session => {
        const user = session.user;
        if (!usesAdmin(user.permissions, user.roles)) {
          this.auth.logout();
          window.location.href = this.register;
          return;
        }
        void this.router.navigateByUrl(firstPath(user.permissions, user.roles));
      },
      error: (err) => {
        this.error.set(apiMessage(err));
        this.busy.set(false);
      }
    });
  }
}
