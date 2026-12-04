import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiEnvelope, apiMessage } from '../core/models';

interface Business {
  legalName: string;
  tradingName: string;
  countryCode: string;
  currencyCode: string;
  timeZone: string;
  category: string;
  phone?: string;
  email?: string;
  taxId?: string;
  allowNegativeStock: boolean;
}

@Component({
  selector: 'app-settings',
  imports: [FormsModule],
  template: `
    <section class="page">
      <h1>Business</h1>
      @if (business(); as shop) {
        <form class="card" (ngSubmit)="save()">
          <p class="muted">{{ shop.legalName }} · {{ shop.countryCode }} · {{ shop.currencyCode }} · {{ shop.timeZone }}</p>
          <label>Trading name <input name="trading" [(ngModel)]="shop.tradingName" /></label>
          <label>Phone <input name="phone" [(ngModel)]="shop.phone" /></label>
          <label>Tax ID <input name="tax" [(ngModel)]="shop.taxId" /></label>
          <label><input name="negative" type="checkbox" [(ngModel)]="shop.allowNegativeStock" /> Allow sales when stock would go negative</label>
          <p class="error">{{ error() }}</p>
          <button class="btn">Save</button>
        </form>
      }
    </section>
  `
})
export class SettingsComponent {
  private readonly http = inject(HttpClient);
  readonly business = signal<Business | null>(null);
  readonly error = signal('');

  constructor() {
    this.http.get<ApiEnvelope<Business>>('/api/v1/business').subscribe(response => this.business.set(response.data));
  }

  save(): void {
    const shop = this.business();
    if (!shop) return;
    this.http.put<ApiEnvelope<Business>>('/api/v1/business', {
      tradingName: shop.tradingName,
      phone: shop.phone ?? '',
      taxId: shop.taxId ?? '',
      allowNegativeStock: shop.allowNegativeStock
    }).subscribe({
      next: response => { this.business.set(response.data); this.error.set(''); },
      error: (err) => this.error.set(apiMessage(err))
    });
  }
}
