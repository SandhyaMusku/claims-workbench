export type ClaimStatus =
  | 'New' | 'UnderReview' | 'Approved' | 'Rejected' | 'Settled' | 'Closed';

export interface ClaimListItem {
  id: number;
  claimNumber: string;
  status: ClaimStatus;
  priority: string;
  type: string;
  claimantName: string;
  reserveAmount: number;
  updatedAt: string;
  rowVersion: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface StatusSummary { status: ClaimStatus; count: number; exposure: number; }
export interface CaseloadSummary { byStatus: StatusSummary[]; openExposure: number; }

export interface TimelineEvent {
  eventType: 'StatusChange' | 'Note' | 'Document' | 'RepairerMessage';
  from: ClaimStatus | null;
  to: ClaimStatus | null;
  note: string | null;
  createdBy: string;
  createdAt: string;
}

export interface ClaimDetail {
  id: number;
  claimNumber: string;
  status: ClaimStatus;
  priority: string;
  type: string;
  description: string;
  lossDate: string;
  reserveAmount: number;
  updatedAt: string;
  rowVersion: string;
  claimant: { name: string; phone: string | null; email: string | null };
  policy: { policyNumber: string; coverageLimit: number; market: string };
  adjuster: string;
  repairerId: number | null;
  repairer: string | null;
  documents: { id: number; fileName: string; uploadedAt: string }[];
  timeline: TimelineEvent[];
}

export interface RepairerOption { id: number; name: string; market: string; contact: string | null; }

export interface UpdateStatusRequest {
  toStatus: ClaimStatus;
  note?: string;
  rowVersion: string;
}

export interface UpdateStatusResponse {
  id: number;
  status: ClaimStatus;
  rowVersion: string;
  updatedAt: string;
}

// RFC 7807 shape returned by the API on errors
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
}

// Mirrors the server rules so the UI only offers valid next steps.
// The server stays the authority and still returns 409 on anything invalid.
export const ALLOWED_TRANSITIONS: Record<ClaimStatus, ClaimStatus[]> = {
  New: ['UnderReview'],
  UnderReview: ['Approved', 'Rejected'],
  Approved: ['Settled'],
  Rejected: ['Closed'],
  Settled: ['Closed'],
  Closed: []
};
