import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { apiMessage } from '../core/models';

@Component({
  selector: 'app-register',
  imports: [FormsModule, RouterLink],
  template: `
    <section class="auth-screen">
      <div class="auth-story">
        <div>
          <p class="eyebrow">Open a tenant</p>
          <h1>Start with the main counter.</h1>
          <p>This creates the business, owner login, main branch, warehouse and front register. A 14-day trial is recorded. Card payments and extra branches come later.</p>
        </div>
      </div>
      <div class="auth-panel">
        <form class="card" (ngSubmit)="submit()">
          <h2>Create business</h2>
          <label>Business name <input name="business" [(ngModel)]="businessName" required /></label>
          <label>Owner name <input name="owner" [(ngModel)]="ownerName" required /></label>
          <label>Email <input name="email" type="email" [(ngModel)]="email" required /></label>
          <label>Password <input name="password" type="password" [(ngModel)]="password" required minlength="8" /></label>
          <div class="row">
            <label>Country
              <select name="country" [(ngModel)]="countryCode">
                <option value="LK">Sri Lanka</option>
                <option value="IN">India</option>
                <option value="US">United States</option>
                <option value="GB">United Kingdom</option>
                <option value="AE">United Arab Emirates</option>
              </select>
            </label>
            <label>Currency
              <select name="currency" [(ngModel)]="currencyCode">
                <option>LKR</option><option>USD</option><option>EUR</option><option>GBP</option><option>INR</option><option>AED</option>
              </select>
            </label>
          </div>
          <label>Category
            <select name="category" [(ngModel)]="category">
              <option value="GeneralRetail">General retail</option>
              <option value="Supermarket">Supermarket</option>
              <option value="Pharmacy">Pharmacy</option>
              <option value="Fashion">Fashion</option>
              <option value="Electronics">Electronics</option>
              <option value="Wholesale">Wholesale</option>
              <option value="Hardware">Hardware</option>
              <option value="Beauty">Beauty</option>
              <option value="Services">Services</option>
              <option value="Restaurant">Restaurant</option>
            </select>
          </label>
          <p class="error">{{ error() }}</p>
          <button class="btn" [disabled]="busy()">Create and open the register</button>
          <p class="muted">Already registered? <a routerLink="/login">Sign in</a></p>
        </form>
      </div>
    </section>
  `
})
export class RegisterComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  businessName = '';
  ownerName = '';
  email = '';
  password = '';
  countryCode = 'LK';
  currencyCode = 'LKR';
  category = 'GeneralRetail';
  readonly error = signal('');
  readonly busy = signal(false);

  submit(): void {
    this.busy.set(true);
    this.error.set('');
    this.auth.register({
      businessName: this.businessName,
      ownerName: this.ownerName,
      email: this.email,
      password: this.password,
      countryCode: this.countryCode,
      currencyCode: this.currencyCode,
      category: this.category,
      timeZone: this.countryCode === 'LK' ? 'Asia/Colombo' : 'UTC'
    }).subscribe({
      next: () => void this.router.navigate(['/pos']),
      error: (err) => {
        this.error.set(apiMessage(err));
        this.busy.set(false);
      }
    });
  }
}
