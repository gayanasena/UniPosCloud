import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/auth.service';
import { ApiEnvelope, StaffMember, apiMessage } from '../core/models';

@Component({
  selector: 'app-team',
  imports: [FormsModule],
  template: `
    <section class="page split">
      <div>
        <h1>Team</h1>
        <p class="muted">Owner sees everything. Sales runs the counter. Inventory keeps products and stock. Finance sees reports, the register, and refunds.</p>
        <table>
          <thead><tr><th>Name</th><th>Email</th><th>Access</th><th>Status</th><th></th></tr></thead>
          <tbody>
            @for (person of people(); track person.id) {
              <tr>
                <td>{{ person.fullName }}</td>
                <td>{{ person.email }}</td>
                <td>
                  @if (person.id === auth.user()?.id) {
                    <span class="role">{{ person.role }}</span>
                  } @else {
                    <select [ngModel]="person.role" (ngModelChange)="changeRole(person, $event)" [name]="'role-' + person.id">
                      @for (role of roles; track role) {
                        <option [value]="role">{{ role }}</option>
                      }
                    </select>
                  }
                </td>
                <td>{{ person.status }}</td>
                <td>
                  @if (person.id !== auth.user()?.id) {
                    <button class="btn secondary" style="width:auto" (click)="toggle(person)">
                      {{ person.status === 'Active' ? 'Disable' : 'Enable' }}
                    </button>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
        <p class="error">{{ error() }}</p>
      </div>
      <form class="card" (ngSubmit)="create()">
        <h2>Add a person</h2>
        <label>Name <input name="name" [(ngModel)]="form.fullName" required /></label>
        <label>Email <input name="email" type="email" [(ngModel)]="form.email" required /></label>
        <label>Password <input name="password" type="password" [(ngModel)]="form.password" required minlength="8" /></label>
        <label>Access
          <select name="role" [(ngModel)]="form.role">
            @for (role of roles; track role) {
              <option [value]="role">{{ role }}</option>
            }
          </select>
        </label>
        <p class="muted">{{ hint() }}</p>
        <p class="error">{{ formError() }}</p>
        <button class="btn">Create login</button>
      </form>
    </section>
  `
})
export class TeamComponent {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly roles = ['Sales', 'Inventory', 'Finance', 'Owner'];
  readonly people = signal<StaffMember[]>([]);
  readonly error = signal('');
  readonly formError = signal('');
  form = { fullName: '', email: '', password: '', role: 'Sales' };

  constructor() { this.load(); }

  hint(): string {
    switch (this.form.role) {
      case 'Inventory': return 'Products and stock adjustments.';
      case 'Finance': return 'Home, sales history, reports, register, and refunds.';
      case 'Owner': return 'Every screen, including team and business settings.';
      default: return 'Point of sale, sales, refunds, discounts, and the register.';
    }
  }

  load(): void {
    this.http.get<ApiEnvelope<StaffMember[]>>('/api/v1/users').subscribe({
      next: response => this.people.set(response.data),
      error: (err) => this.error.set(apiMessage(err))
    });
  }

  create(): void {
    this.http.post<ApiEnvelope<StaffMember>>('/api/v1/users', this.form).subscribe({
      next: () => {
        this.form = { fullName: '', email: '', password: '', role: 'Sales' };
        this.formError.set('');
        this.load();
      },
      error: (err) => this.formError.set(apiMessage(err))
    });
  }

  changeRole(person: StaffMember, role: string): void {
    this.http.patch<ApiEnvelope<StaffMember>>(`/api/v1/users/${person.id}`, { role }).subscribe({
      next: () => this.load(),
      error: (err) => {
        this.error.set(apiMessage(err));
        this.load();
      }
    });
  }

  toggle(person: StaffMember): void {
    const status = person.status === 'Active' ? 'Disabled' : 'Active';
    this.http.patch<ApiEnvelope<StaffMember>>(`/api/v1/users/${person.id}`, { status }).subscribe({
      next: () => this.load(),
      error: (err) => this.error.set(apiMessage(err))
    });
  }
}
