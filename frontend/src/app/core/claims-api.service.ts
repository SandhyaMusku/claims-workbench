import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  CaseloadSummary, ClaimDetail, ClaimListItem, ClaimStatus, PagedResult,
  RepairerOption, UpdateStatusRequest, UpdateStatusResponse
} from './claim.models';

const BASE = 'http://localhost:5124/api'; // match the port in launchSettings.json
const API = `${BASE}/claims`;

@Injectable({ providedIn: 'root' })
export class ClaimsApiService {
  private http = inject(HttpClient);

  list(opts: { adjusterId?: number; status?: ClaimStatus; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<ClaimListItem>> {
    let params = new HttpParams()
      .set('page', opts.page ?? 1)
      .set('pageSize', opts.pageSize ?? 20);
    if (opts.adjusterId) params = params.set('adjusterId', opts.adjusterId);
    if (opts.status) params = params.set('status', opts.status);
    return this.http.get<PagedResult<ClaimListItem>>(API, { params });
  }

  summary(adjusterId?: number): Observable<CaseloadSummary> {
    let params = new HttpParams();
    if (adjusterId) params = params.set('adjusterId', adjusterId);
    return this.http.get<CaseloadSummary>(`${API}/summary`, { params });
  }

  get(id: number): Observable<ClaimDetail> {
    return this.http.get<ClaimDetail>(`${API}/${id}`);
  }

  updateStatus(id: number, body: UpdateStatusRequest): Observable<UpdateStatusResponse> {
    return this.http.patch<UpdateStatusResponse>(`${API}/${id}/status`, body);
  }

  addNote(id: number, note: string): Observable<void> {
    return this.http.post<void>(`${API}/${id}/notes`, { note });
  }

  uploadDocument(id: number, file: File): Observable<{ id: number; fileName: string }> {
    const form = new FormData();
    form.append('file', file); // field name must match the API parameter: "file"
    return this.http.post<{ id: number; fileName: string }>(`${API}/${id}/documents`, form);
  }

  documentUrl(claimId: number, docId: number): string {
    return `${API}/${claimId}/documents/${docId}`;
  }

  listRepairers(market?: string): Observable<RepairerOption[]> {
    let params = new HttpParams();
    if (market) params = params.set('market', market);
    return this.http.get<RepairerOption[]>(`${BASE}/repairers`, { params });
  }

  assignRepairer(id: number, repairerId: number | null, rowVersion: string) {
    return this.http.patch<{ id: number; repairerId: number | null; rowVersion: string }>(
      `${API}/${id}/repairer`, { repairerId, rowVersion });
  }

  sendRepairerMessage(id: number, message: string): Observable<void> {
    return this.http.post<void>(`${API}/${id}/repairer-messages`, { message });
  }
}
