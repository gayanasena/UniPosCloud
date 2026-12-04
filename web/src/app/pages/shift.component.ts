import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiEnvelope, CurrentRegister, apiMessage, money } from '../core/models';

interface CloseResult {
  openingAmount: number;
  cashSales: number;
  cashRefunds: number;
  expectedCash: number;
  countedCash: number;
  discrepancy: number;
}

@Component({
  selector: 'app-shift',
  imports: [FormsModule],
  template: `
    <section class="page">
      <h1>Register</h1>
      @if (register(); as current) {
        <p>{{ current.register.name }} · {{ current.register.code }} · {{ current.register.branchName }}</p>
        @if (!current.openSession) {
          <form class="card" (ngSubmit)="open()">
            <label>Opening cash <input type="number" min="0" [(ngModel)]="opening" name="opening" /></label>
            <button class="btn">Open shift</button>
          </form>
        } @else {
          <p>Opened with {{ money(current.openSession.openingAmount, 'LKR') }}</p>
          <form class="card" (ngSubmit)="move()">
            <h2>Cash in or out</h2>
            <label>Type
              <select name="type" [(ngModel)]="movementType"><option>In</option><option>Out</option></select>
            </label>
            <label>Amount <input name="amount" type="number" min="0" [(ngModel)]="movementAmount" /></label>
            <label>Reason <input name="reason" [(ngModel)]="movementReason" /></label>
            <button class="btn secondary">Record</button>
          </form>
          <form class="card" style="margin-top:16px" (ngSubmit)="close()">
            <h2>Close shift</h2>
            <label>Counted cash <input name="counted" type="number" min="0" [(ngModel)]="counted" /></label>
            <label>Difference reason <input name="why" [(ngModel)]="reason" /></label>
            <button class="btn">Close register</button>
          </form>
        }
      }
      @if (closed(); as result) {
        <div class="stats" style="margin-top:16px">
          <article class="stat"><span>Expected</span><strong>{{ result.expectedCash }}</strong></article>
          <article class="stat"><span>Counted</span><strong>{{ result.countedCash }}</strong></article>
          <article class="stat"><span>Difference</span><strong>{{ result.discrepancy }}</strong></article>
          <article class="stat"><span>Cash sales</span><strong>{{ result.cashSales }}</strong></article>
        </div>
      }
      <p class="error">{{ error() }}</p>
    </section>
  `
})
export class ShiftComponent {
  private readonly http = inject(HttpClient);
  readonly money = money;
  readonly register = signal<CurrentRegister | null>(null);
  readonly closed = signal<CloseResult | null>(null);
  readonly error = signal('');
  opening = 0;
  counted = 0;
  reason = '';
  movementType = 'Out';
  movementAmount = 0;
  movementReason = '';

  constructor() { this.load(); }

  load(): void {
    this.http.get<ApiEnvelope<CurrentRegister>>('/api/v1/registers/current').subscribe(response => this.register.set(response.data));
  }

  open(): void {
    this.http.post('/api/v1/shifts/open', { openingAmount: Number(this.opening) || 0 }).subscribe({
      next: () => this.load(),
      error: (err) => this.error.set(apiMessage(err))
    });
  }

  move(): void {
    this.http.post('/api/v1/shifts/movements', { type: this.movementType, amount: Number(this.movementAmount), reason: this.movementReason }).subscribe({
      next: () => { this.error.set(''); this.movementReason = ''; },
      error: (err) => this.error.set(apiMessage(err))
    });
  }

  close(): void {
    this.http.post<ApiEnvelope<CloseResult>>('/api/v1/shifts/close', { countedCash: Number(this.counted), discrepancyReason: this.reason }).subscribe({
      next: response => { this.closed.set(response.data); this.load(); },
      error: (err) => this.error.set(apiMessage(err))
    });
  }
}
