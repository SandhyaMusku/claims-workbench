import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { ClaimsApiService } from '../../../core/claims-api.service';
import {
  ALLOWED_TRANSITIONS, CaseloadSummary, ClaimListItem, ClaimStatus, PagedResult
} from '../../../core/claim.models';
import { STATUS_LABEL, StatusBadgeComponent } from '../../../shared/status-badge.component';

@Component({
  selector: 'app-claim-list',
  standalone: true,
  imports: [RouterLink, CurrencyPipe, DatePipe, StatusBadgeComponent],
  template: `
    <div class="page">
      <h1 class="page-title">Caseload</h1>

      @if (summaryError()) {
        <div class="alert warn">Summary unavailable. The claim list below still works.</div>
      }

      <section class="card card-accent">
        <header class="card-head">
          <h2>My claims</h2>
          @if (summary(); as s) {
            <div class="exposure">
              <small>Open exposure</small>
              <strong>{{ s.openExposure | currency: 'INR' : 'symbol' : '1.0-0' }}</strong>
            </div>
          }
        </header>

        <div class="tabs" role="tablist">
          @for (t of tabs; track t) {
            <button class="tab" role="tab" [class.active]="(status() || 'All') === t"
                    [attr.aria-selected]="(status() || 'All') === t" (click)="selectTab(t)">
              {{ tabLabel(t) }}
            </button>
          }
        </div>

        <div class="card-body">
          @if (loading()) {
            <p>Loading claims…</p>
          } @else if (error()) {
            <div class="alert error">{{ error() }} <button class="link" (click)="reload()">Retry</button></div>
          } @else if (result(); as r) {
            @if (r.items.length === 0) {
              <p>No claims match this filter.</p>
            } @else {
              <div class="table-scroll">
                <table class="data">
                  <thead>
                    <tr><th>Claim number</th><th>Claimant</th><th>Type</th><th>Priority</th>
                        <th>Status</th><th class="num">Reserve</th><th>Updated</th></tr>
                  </thead>
                  <tbody>
                    @for (c of r.items; track c.id) {
                      <tr>
                        <td><a [routerLink]="['/claims', c.id]">{{ c.claimNumber }}</a></td>
                        <td>{{ c.claimantName }}</td>
                        <td>{{ c.type }}</td>
                        <td>{{ c.priority }}</td>
                        <td><app-status-badge [status]="c.status" /></td>
                        <td class="num">{{ c.reserveAmount | currency: 'INR' : 'symbol' : '1.0-0' }}</td>
                        <td>{{ c.updatedAt | date: 'dd MMM yyyy, h:mm a' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>

              <nav class="paging" aria-label="Pagination">
                <button class="pg" [disabled]="page() === 1" (click)="goTo(page() - 1)" aria-label="Previous page">‹</button>
                @for (p of pages(); track p) {
                  <button class="pg" [class.current]="p === page()" (click)="goTo(p)">{{ p }}</button>
                }
                <button class="pg" [disabled]="page() >= totalPages()" (click)="goTo(page() + 1)" aria-label="Next page">›</button>
              </nav>
            }
          }
        </div>
      </section>

      <p class="muted refresh">
        @if (lastLoaded()) { Last loaded {{ lastLoaded() | date: 'mediumTime' }} · }
        <button class="link" (click)="reload()">Refresh</button>
      </p>
    </div>
  `,
  styles: [`
    .card-head { display: flex; justify-content: space-between; align-items: center; padding: 1rem 1.25rem; }
    .card-head h2 { font-size: 1.5rem; }
    .exposure { display: flex; flex-direction: column; text-align: right; }
    .exposure small { color: var(--muted); }
    .exposure strong { font-size: 1.25rem; }
    .card-body { padding: 1rem 1.25rem 1.5rem; }
    .paging { display: flex; justify-content: center; gap: .25rem; margin-top: 1.25rem; }
    .pg { font: inherit; min-width: 2rem; padding: .3rem .5rem; background: none; border: 0; cursor: pointer; color: var(--ink); }
    .pg.current { font-weight: 700; border-bottom: 2px solid var(--ink); }
    .pg:disabled { opacity: .35; cursor: not-allowed; }
    .refresh { margin-top: .75rem; }
  `]
})
export class ClaimListComponent implements OnInit {
  private api = inject(ClaimsApiService);

  readonly statuses = Object.keys(ALLOWED_TRANSITIONS) as ClaimStatus[];
  readonly tabs: string[] = ['All', ...this.statuses];
  readonly pageSize = 10;

  result = signal<PagedResult<ClaimListItem> | null>(null);
  summary = signal<CaseloadSummary | null>(null);
  status = signal<ClaimStatus | ''>('');
  page = signal(1);
  loading = signal(true);
  error = signal<string | null>(null);
  summaryError = signal(false);
  lastLoaded = signal<Date | null>(null);

  totalClaims = computed(() =>
    this.summary()?.byStatus.reduce((sum, s) => sum + s.count, 0) ?? 0);

  totalPages = computed(() =>
    Math.max(1, Math.ceil((this.result()?.total ?? 0) / this.pageSize)));

  // Array-method version: [1, 2, ..., totalPages]
  pages = computed(() => Array.from({ length: this.totalPages() }, (_, i) => i + 1));

  ngOnInit() { this.reload(); }

  tabLabel(tab: string): string {
    const name = tab === 'All' ? 'All' : STATUS_LABEL[tab as ClaimStatus];
    const s = this.summary();
    if (!s) return name;
    const count = tab === 'All'
      ? this.totalClaims()
      : s.byStatus.find(x => x.status === tab)?.count ?? 0;
    return `${name} (${count})`;
  }

  selectTab(tab: string) {
    this.status.set(tab === 'All' ? '' : (tab as ClaimStatus));
    this.page.set(1);
    this.loadList();
  }

  reload() { this.loadList(); this.loadSummary(); }

  goTo(p: number) { this.page.set(p); this.loadList(); }

  private loadList() {
    this.loading.set(true);
    this.error.set(null);
    this.api.list({
      adjusterId: 1, // TODO: replace with the logged-in adjuster
      status: this.status() || undefined,
      page: this.page(),
      pageSize: this.pageSize
    }).subscribe({
      next: r => { this.result.set(r); this.loading.set(false); this.lastLoaded.set(new Date()); },
      error: (e: HttpErrorResponse) => {
        this.error.set(e.error?.detail ?? 'Could not load claims. Is the API running?');
        this.loading.set(false);
      }
    });
  }

  private loadSummary() {
    this.summaryError.set(false);
    this.api.summary(1).subscribe({
      next: s => this.summary.set(s),
      error: () => this.summaryError.set(true)
    });
  }
}
