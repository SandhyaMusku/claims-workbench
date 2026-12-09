import { Component, OnInit, WritableSignal, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ClaimsApiService } from '../../../core/claims-api.service';
import {
  ALLOWED_TRANSITIONS, ClaimDetail, ClaimStatus, RepairerOption, TimelineEvent
} from '../../../core/claim.models';
import { STATUS_LABEL, StatusBadgeComponent } from '../../../shared/status-badge.component';

const ALLOWED_EXTENSIONS = ['.pdf', '.png', '.jpg', '.jpeg', '.docx'];
const MAX_FILE_BYTES = 10 * 1024 * 1024;

@Component({
  selector: 'app-claim-detail',
  standalone: true,
  imports: [RouterLink, CurrencyPipe, DatePipe, StatusBadgeComponent],
  template: `
    <div class="page">
      <a routerLink="/claims" class="back">‹ Back to caseload</a>

      @if (loading() && !claim()) {
        <p>Loading claim…</p>
      } @else if (loadError()) {
        <div class="alert error">{{ loadError() }} <button class="link" (click)="load()">Retry</button></div>
      } @else if (claim(); as c) {
        <h1 class="page-title">Claim Summary</h1>

        <h2 class="insured">{{ c.claimant.name }}</h2>
        <div class="product">{{ c.type }}</div>
        <app-status-badge [status]="c.status" />

        <section class="facts">
          <div><small>Claim number</small><span>{{ c.claimNumber }}</span></div>
          <div><small>Loss date</small><span>{{ c.lossDate | date: 'dd MMM yyyy' }}</span></div>
          <div><small>Policy number</small><span>{{ c.policy.policyNumber }}</span><em>{{ c.policy.market }}</em></div>
          <div><small>Adjuster</small><span>{{ c.adjuster }}</span></div>
          <div><small>Repairer</small><span>{{ c.repairer ?? 'Not assigned' }}</span></div>
          <div><small>Reserve (exposure)</small><span>{{ c.reserveAmount | currency: 'INR' : 'symbol' : '1.0-0' }}</span></div>
        </section>

        <div class="layout">
          <nav class="subnav" aria-label="Claim sections">
            @for (s of sections; track s.id) {
              <button [class.active]="active() === s.id" (click)="goTo(s.id)">{{ s.label }}</button>
            }
          </nav>

          <div class="content">
            <section id="overview">
              <h2>Claim details</h2>
              <p>{{ c.description }}</p>
              <dl>
                <dt>Priority</dt><dd>{{ c.priority }}</dd>
                <dt>Coverage limit</dt><dd>{{ c.policy.coverageLimit | currency: 'INR' : 'symbol' : '1.0-0' }}</dd>
                <dt>Claimant phone</dt><dd>{{ c.claimant.phone ?? 'Not provided' }}</dd>
                <dt>Claimant email</dt><dd>{{ c.claimant.email ?? 'Not provided' }}</dd>
                <dt>Last updated</dt><dd>{{ c.updatedAt | date: 'dd MMM yyyy, h:mm a' }}</dd>
              </dl>
            </section>

            <section id="update">
              <h2>Update status</h2>
              <div class="card block">
                @if (nextStatuses().length === 0) {
                  <p>This claim is closed. No further changes are allowed.</p>
                } @else {
                  <label for="status-note">Note (optional)</label>
                  <textarea id="status-note" [value]="statusNote()" (input)="statusNote.set($any($event.target).value)"></textarea>
                  <div class="actions">
                    @for (next of nextStatuses(); track next) {
                      <button class="btn" [disabled]="statusSaving()" (click)="changeStatus(next)">
                        Move to {{ label(next) }}
                      </button>
                    }
                  </div>
                  @if (statusSaving()) { <p class="muted">Saving…</p> }
                }
                @if (statusError(); as msg) { <div class="alert error">{{ msg }}</div> }
              </div>
            </section>

            <section id="notes">
              <h2>Notes</h2>
              <div class="card block">
                <label for="note">Add a note to the timeline</label>
                <textarea id="note" maxlength="1000" [value]="noteText()" (input)="noteText.set($any($event.target).value)"></textarea>
                <div class="actions">
                  <button class="btn" [disabled]="noteSaving() || !noteText().trim()" (click)="addNote()">Add note</button>
                </div>
                @if (noteError(); as msg) { <div class="alert error">{{ msg }}</div> }
              </div>
            </section>

            <section id="repairer">
              <h2>Repairer</h2>
              <div class="card block">
                <p><strong>Current:</strong> {{ c.repairer ?? 'Not assigned' }}</p>

                @if (repairers().length === 0) {
                  <p class="muted">No partner repairers are registered for {{ c.policy.market }}.</p>
                } @else {
                  <label for="repairer-select">Assign a repairer in {{ c.policy.market }}</label>
                  <select id="repairer-select" (change)="selectedRepairer.set(toId($any($event.target).value))">
                    <option value="" [selected]="selectedRepairer() === null">Not assigned</option>
                    @for (r of repairers(); track r.id) {
                      <option [value]="r.id" [selected]="r.id === selectedRepairer()">{{ r.name }}</option>
                    }
                  </select>
                  <div class="actions">
                    <button class="btn" [disabled]="repairerSaving() || selectedRepairer() === c.repairerId"
                            (click)="saveRepairer()">Save repairer</button>
                  </div>
                }
                @if (repairerError(); as msg) { <div class="alert error">{{ msg }}</div> }

                @if (c.repairerId) {
                  <hr>
                  <label for="message">Message to {{ c.repairer }}</label>
                  <textarea id="message" maxlength="1000" [value]="messageText()" (input)="messageText.set($any($event.target).value)"></textarea>
                  <div class="actions">
                    <button class="btn btn-outline" [disabled]="messageSaving() || !messageText().trim()" (click)="sendMessage()">Send message</button>
                  </div>
                  <p class="muted">Messages are recorded on the timeline. In production, delivery to the partner would be asynchronous (queue with retry).</p>
                  @if (messageError(); as msg) { <div class="alert error">{{ msg }}</div> }
                }
              </div>
            </section>

            <section id="documents">
              <h2>Documents ({{ c.documents.length }})</h2>
              <div class="card block">
                <label for="file">Attach a document (.pdf, .png, .jpg, .docx, max 10 MB)</label>
                <input id="file" type="file" #fileInput accept=".pdf,.png,.jpg,.jpeg,.docx" (change)="onFileSelected($event)">
                <div class="actions">
                  <button class="btn" [disabled]="uploading() || !selectedFile()" (click)="upload(fileInput)">
                    {{ uploading() ? 'Uploading…' : 'Upload' }}
                  </button>
                </div>
                @if (uploadError(); as msg) { <div class="alert error">{{ msg }}</div> }
              </div>

              @for (d of c.documents; track d.id) {
                <div class="doc-row">
                  <a [href]="documentUrl(c.id, d.id)">{{ d.fileName }}</a>
                  <small>{{ d.uploadedAt | date: 'dd MMM yyyy' }}</small>
                </div>
              } @empty {
                <p class="muted">No documents attached.</p>
              }
            </section>

            <section id="timeline">
              <h2>Timeline ({{ statusChanges().length }} status changes)</h2>
              <ol class="timeline">
                @for (e of c.timeline; track $index) {
                  <li>
                    <small>{{ e.createdAt | date: 'dd MMM yyyy, h:mm a' }} · {{ e.createdBy }}</small>
                    <div>
                      @if (e.eventType === 'StatusChange') {
                        {{ label(e.from) }} → {{ label(e.to) }}
                      } @else {
                        <strong>{{ eventTitle(e.eventType) }}</strong>
                      }
                      @if (e.note) { — {{ e.note }} }
                    </div>
                  </li>
                }
              </ol>
            </section>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .back {
      display: inline-flex; align-items: center; gap: .5rem;
      margin-bottom: 1.25rem; padding: .55rem .85rem;
      border: 1px solid var(--line); border-radius: 9px;
      background: #fff; color: #43536b; font-size: .875rem;
      font-weight: 600; text-decoration: none;
      box-shadow: 0 2px 6px rgb(31 48 77 / 4%);
      transition: border-color .15s ease, background .15s ease, color .15s ease;
    }
    .back:hover { border-color: #b9c9e6; background: #f7faff; color: #285db4; }
    .insured { font-size: 2rem; font-weight: 700; }
    .product { text-transform: uppercase; font-size: .8rem; letter-spacing: .05em; margin: .25rem 0 .5rem; }
    .facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
             border-top: 1px solid var(--line); border-bottom: 1px solid var(--line); margin: 1.5rem 0 2rem; }
    .facts div { display: flex; flex-direction: column; padding: .9rem 1rem; border-left: 1px solid var(--line); }
    .facts div:first-child { border-left: 0; padding-left: 0; }
    .facts small { font-size: .75rem; font-weight: 700; }
    .facts span { font-size: .9rem; }
    .facts em { font-style: normal; font-size: .8rem; color: var(--muted); }
    .layout { display: grid; grid-template-columns: 220px 1fr; gap: 2rem; }
    .subnav { display: flex; flex-direction: column; border-left: 2px solid var(--line); align-self: start; position: sticky; top: 1rem; }
    .subnav button { font: inherit; text-align: left; background: none; border: 0; padding: .7rem 1rem;
                     margin-left: -2px; border-left: 2px solid transparent; cursor: pointer; color: var(--muted); }
    .subnav button.active { border-left-color: var(--teal); color: var(--ink); font-weight: 700; }
    .content section { margin-bottom: 2.5rem; }
    .content h2 { font-size: 1.6rem; margin-bottom: .75rem; }
    dl { display: grid; grid-template-columns: 160px 1fr; gap: .4rem 1rem; font-size: .9rem; }
    dt { font-weight: 700; } dd { margin: 0; }
    .block { padding: 1.25rem; margin-bottom: 1rem; }
    .block label { display: block; font-weight: 700; font-size: .85rem; margin-bottom: .4rem; }
    .block hr { border: 0; border-top: 1px solid var(--line); margin: 1.25rem 0; }
    textarea, select { width: 100%; padding: .6rem; font: inherit; border: 1px solid #9a9aa0; border-radius: 2px; margin-bottom: 1rem; background: #fff; }
    textarea { min-height: 70px; }
    input[type=file] { display: block; margin-bottom: 1rem; }
    .actions { display: flex; gap: .75rem; flex-wrap: wrap; }
    .doc-row { display: flex; justify-content: space-between; background: var(--bg-soft); padding: .7rem 1rem; margin-bottom: .5rem; }
    .timeline { list-style: none; margin: 0; padding: 0; }
    .timeline li { position: relative; padding: 0 0 1.25rem 1.5rem; border-left: 2px solid var(--line); margin-left: .4rem; }
    .timeline li::before { content: ''; position: absolute; left: -7px; top: 4px; width: 12px; height: 12px;
                           border-radius: 50%; background: var(--teal); }
    .timeline small { color: var(--muted); display: block; }
    @media (max-width: 800px) {
      .layout { grid-template-columns: 1fr; }
      .subnav { flex-direction: row; flex-wrap: wrap; border-left: 0; position: static; }
      .subnav button { border-left: 0; border-bottom: 2px solid transparent; margin-left: 0; }
      .subnav button.active { border-bottom-color: var(--teal); }
    }
  `]
})
export class ClaimDetailComponent implements OnInit {
  private api = inject(ClaimsApiService);
  private route = inject(ActivatedRoute);
  private id = Number(this.route.snapshot.paramMap.get('id'));

  readonly sections = [
    { id: 'overview', label: 'Claim details' },
    { id: 'update', label: 'Update status' },
    { id: 'notes', label: 'Notes' },
    { id: 'repairer', label: 'Repairer' },
    { id: 'documents', label: 'Documents' },
    { id: 'timeline', label: 'Timeline' }
  ];

  claim = signal<ClaimDetail | null>(null);
  loading = signal(true);
  loadError = signal<string | null>(null);
  active = signal('overview');

  // status update
  statusNote = signal('');
  statusSaving = signal(false);
  statusError = signal<string | null>(null);

  // notes
  noteText = signal('');
  noteSaving = signal(false);
  noteError = signal<string | null>(null);

  // repairer + message
  repairers = signal<RepairerOption[]>([]);
  selectedRepairer = signal<number | null>(null);
  repairerSaving = signal(false);
  repairerError = signal<string | null>(null);
  messageText = signal('');
  messageSaving = signal(false);
  messageError = signal<string | null>(null);

  // documents
  selectedFile = signal<File | null>(null);
  uploading = signal(false);
  uploadError = signal<string | null>(null);

  nextStatuses = computed<ClaimStatus[]>(() => {
    const c = this.claim();
    return c ? ALLOWED_TRANSITIONS[c.status] : [];
  });

  // Array-method version
  statusChanges = computed<TimelineEvent[]>(() =>
    this.claim()?.timeline.filter(e => e.eventType === 'StatusChange') ?? []);

  ngOnInit() { this.load(); }

  label(s: ClaimStatus | null): string { return s ? STATUS_LABEL[s] : ''; }

  eventTitle(type: TimelineEvent['eventType']): string {
    const titles: Record<TimelineEvent['eventType'], string> = {
      StatusChange: 'Status change', Note: 'Note', Document: 'Document', RepairerMessage: 'Message to repairer'
    };
    return titles[type];
  }

  documentUrl(claimId: number, docId: number) { return this.api.documentUrl(claimId, docId); }

  toId(value: string): number | null { return value === '' ? null : Number(value); }

  goTo(sectionId: string) {
    this.active.set(sectionId);
    document.getElementById(sectionId)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  load() {
    this.loading.set(true);
    this.loadError.set(null);
    this.api.get(this.id).subscribe({
      next: c => {
        const marketChanged = this.claim()?.policy.market !== c.policy.market;
        this.claim.set(c);
        this.selectedRepairer.set(c.repairerId);
        this.loading.set(false);
        if (marketChanged) {
          this.api.listRepairers(c.policy.market).subscribe({
            next: r => this.repairers.set(r),
            error: () => this.repairers.set([])
          });
        }
      },
      error: (e: HttpErrorResponse) => {
        this.loadError.set(e.status === 404 ? 'Claim not found.' : 'Could not load this claim.');
        this.loading.set(false);
      }
    });
  }

  // ---------- actions ----------
  changeStatus(to: ClaimStatus) {
    const c = this.claim();
    if (!c) return;
    this.submit(
      this.api.updateStatus(c.id, { toStatus: to, note: this.statusNote().trim() || undefined, rowVersion: c.rowVersion }),
      this.statusSaving, this.statusError, 'Could not update the status. Please try again.',
      () => this.statusNote.set(''));
  }

  addNote() {
    const c = this.claim();
    if (!c) return;
    this.submit(this.api.addNote(c.id, this.noteText().trim()),
      this.noteSaving, this.noteError, 'Could not add the note.', () => this.noteText.set(''));
  }

  saveRepairer() {
    const c = this.claim();
    if (!c) return;
    this.submit(this.api.assignRepairer(c.id, this.selectedRepairer(), c.rowVersion),
      this.repairerSaving, this.repairerError, 'Could not save the repairer.', () => {});
  }

  sendMessage() {
    const c = this.claim();
    if (!c) return;
    this.submit(this.api.sendRepairerMessage(c.id, this.messageText().trim()),
      this.messageSaving, this.messageError, 'Could not send the message.', () => this.messageText.set(''));
  }

  onFileSelected(ev: Event) {
    const file = (ev.target as HTMLInputElement).files?.[0] ?? null;
    this.uploadError.set(null);
    this.selectedFile.set(null);
    if (!file) return;

    if (!this.hasAllowedExtension(file.name)) {
      this.uploadError.set('Only .pdf, .png, .jpg, .jpeg and .docx files are allowed.');
    } else if (file.size > MAX_FILE_BYTES) {
      this.uploadError.set('The file is larger than 10 MB.');
    } else {
      this.selectedFile.set(file);
    }
  }

  // Array-method version
  private hasAllowedExtension(name: string): boolean {
    return ALLOWED_EXTENSIONS.some(ext => name.toLowerCase().endsWith(ext));
  }

  upload(input: HTMLInputElement) {
    const c = this.claim();
    const file = this.selectedFile();
    if (!c || !file) return;
    this.submit(this.api.uploadDocument(c.id, file),
      this.uploading, this.uploadError, 'Could not upload the file.', () => {
        this.selectedFile.set(null);
        input.value = ''; // clear the file picker
      });
  }

  // One place for the busy flag, error message, stale-data handling and reload after every write.
  private submit<T>(
    request: Observable<T>, busy: WritableSignal<boolean>, error: WritableSignal<string | null>,
    fallback: string, onDone: () => void
  ) {
    busy.set(true);
    error.set(null);
    request.subscribe({
      next: () => { busy.set(false); onDone(); this.load(); },
      error: (e: HttpErrorResponse) => {
        busy.set(false);
        if (e.status === 409 && e.error?.title === 'Stale data') {
          error.set('Someone else updated this claim. Showing the latest version; please review and try again.');
          this.load();
        } else {
          error.set(e.error?.detail ?? fallback);
        }
      }
    });
  }
}
