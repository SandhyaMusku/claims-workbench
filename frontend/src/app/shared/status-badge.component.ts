import { Component, input } from '@angular/core';
import { ClaimStatus } from '../core/claim.models';

export const STATUS_LABEL: Record<ClaimStatus, string> = {
  New: 'Claim Initiated',
  UnderReview: 'Under Review',
  Approved: 'Approved',
  Rejected: 'Rejected',
  Settled: 'Settled',
  Closed: 'Claim Closed'
};

@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `<span class="badge {{ status() }}">{{ label() }}</span>`,
  styles: [`
    .badge { display: inline-block; padding: 2px 12px; border-radius: 999px;
             font-size: .75rem; font-weight: 700; background: #e4e4e6; color: #3c3c40; }
    .New { background: #cdeccd; color: #1b5e20; }
    .UnderReview { background: #cdeefa; color: #0b4f6c; }
    .Approved { background: #b9e6c9; color: #14532d; }
    .Rejected { background: #f6c5b8; color: #7a1d0c; }
    .Settled { background: #dcd6f5; color: #3b2a8c; }
    .Closed { background: #e4e4e6; color: #3c3c40; }
  `]
})
export class StatusBadgeComponent {
  status = input.required<ClaimStatus>();
  label = () => STATUS_LABEL[this.status()];
}
