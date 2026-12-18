import { API_URL } from '../config/api';
import { Component, OnInit, OnDestroy, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe, JsonPipe } from '@angular/common';

interface StudyBlock {
  id: number;
  name: string;
}

interface PedagogicalGroup {
  id: number;
  name: string;
  studyBlockId: number;
}

interface Activity {
  id: number;
  name: string;
  studyBlockId: number;
}

interface ScheduledSession {
  id: number;
  activityId: number;
  pedagogicalGroupId: number | null;
  hyperplanningGroupLabel: string | null;
  startTime: string;
  endTime: string;
  room: string | null;
}

interface Assignment {
  id: number;
  studentId: number;
  groupId: number;
  studyBlockId: number;
}

interface StudentActivity {
  id: number;
  studentId: number;
  activityId: number;
}

interface HyperplanningSync {
  academicYear: string;
  promotion: string;
  week: number;
  eventCount: number;
  importedAtUtc: string;
}

interface CalendarEvent extends ScheduledSession {
  top: number;
  height: number;
  left: number;
  width: number;
  startMinutes: number;
  endMinutes: number;
  conflict: boolean;
}

@Component({
  selector: 'app-hyperplanning',
  standalone: true,
  imports: [FormsModule, DatePipe, JsonPipe],
  templateUrl: './hyperplanning.html',
  styleUrl: './hyperplanning.css'
})
export class Hyperplanning implements OnInit, OnDestroy {
  private cdr = inject(ChangeDetectorRef);
  private readonly apiUrl = API_URL;

  role = '';
  studentId = 0;

  studyBlocks: StudyBlock[] = [];
  groups: PedagogicalGroup[] = [];
  activities: Activity[] = [];
  sessions: ScheduledSession[] = [];
  assignments: Assignment[] = [];
  studentActivities: StudentActivity[] = [];

  loading = false;
  errorMessage = '';

  // Synchronisation réservée au coordinateur.
  promotion = 'IODA B1';
  fromWeek = 1;
  toWeek = 1;
  synchronizing = false;
  syncMessage = '';
  syncError = '';
  syncStatus: unknown = null;
  syncHistory: HyperplanningSync[] = [];
  private syncTimer: ReturnType<typeof setInterval> | null = null;

  // Pagination des semaines importées.
  syncCurrentPage = 1;
  readonly syncPageSize = 10;

  // Un seul bloc pédagogique à la fois.
  selectedBlockId = 0;
  selectedGroupId = 0; // 0 = tous les groupes DU BLOC, jamais tous les blocs.
  viewMode: 'timetable' | 'list' = 'timetable';

  weekStart = new Date();
  selectedDate = '';
  weekDays: { date: Date; label: string; key: string }[] = [];
  private initializedWeek = false;

  readonly startHour = 8;
  readonly endHour = 18;
  readonly hourHeight = 65;
  readonly hours = Array.from({ length: 11 }, (_, i) => i + 8);

  currentPage = 1;
  readonly pageSize = 10;

  constructor() {
    const token = sessionStorage.getItem('token');
    if (token) {
      try {
        const claims = this.decodeToken(token);
        const role = claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role']
          ?? claims['role'] ?? '';
        this.role = Array.isArray(role) ? String(role[0] ?? '') : String(role);
        this.studentId = Number(claims['studentId'] ?? 0);
      } catch (error) {
        console.error('Invalid JWT:', error);
      }
    }
    this.changeWeek(new Date());
  }

  get isCoordinator(): boolean { return this.role === 'Coordinator'; }
  get isStudent(): boolean { return this.role === 'Student'; }
  get calendarHeight(): number { return (this.endHour - this.startHour) * this.hourHeight; }

  private decodeToken(token: string): Record<string, any> {
    const part = token.split('.')[1];
    if (!part) throw new Error('Malformed JWT');
    const base64 = part.replace(/-/g, '+').replace(/_/g, '/');
    const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes));
  }

  private hasValidToken(): boolean {
    const token = sessionStorage.getItem('token');
    if (!token) return false;
    try {
      const exp = this.decodeToken(token)['exp'];
      return typeof exp === 'number' && exp * 1000 > Date.now();
    } catch {
      return false;
    }
  }

  private getHeaders(): Record<string, string> {
    return {
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${sessionStorage.getItem('token') ?? ''}`
    };
  }

  private async getData<T>(endpoint: string): Promise<T> {
    const response = await fetch(`${this.apiUrl}/${endpoint}`, {
      headers: this.getHeaders()
    });
    if (response.status === 401) {
      throw new Error('Session expired. Please log in again.');
    }
    if (!response.ok) {
      throw new Error(`Unable to load ${endpoint} (${response.status}).`);
    }
    return await response.json() as T;
  }

  ngOnInit(): void {
    void this.loadSchedule();
    if (this.isCoordinator && this.hasValidToken()) {
      void this.loadSyncInfo();
      this.syncTimer = setInterval(() => {
        if (this.hasValidToken()) {
          void this.loadSyncInfo();
        } else {
          this.stopSyncTimer();
          this.syncError = 'Session expired. Please log in again.';
          this.cdr.markForCheck();
        }
      }, 5000);
    }
  }

  ngOnDestroy(): void { this.stopSyncTimer(); }

  private stopSyncTimer(): void {
    if (this.syncTimer) {
      clearInterval(this.syncTimer);
      this.syncTimer = null;
    }
  }

  async loadSchedule(): Promise<void> {
    this.loading = true;
    this.errorMessage = '';
    if (!this.hasValidToken()) {
      this.errorMessage = 'Session expired. Please log in again.';
      this.loading = false;
      this.cdr.markForCheck();
      return;
    }

    try {
      const [blocks, groups, activities, sessions] = await Promise.all([
        this.getData<StudyBlock[]>('StudyBlock'),
        this.getData<PedagogicalGroup[]>('PedagogicalGroup'),
        this.getData<Activity[]>('Activity'),
        this.getData<ScheduledSession[]>('ScheduledSession')
      ]);
      this.studyBlocks = blocks;
      this.groups = groups;
      this.activities = activities;
      this.sessions = sessions;

      if (this.isStudent) {
        if (this.studentId <= 0) throw new Error('Student account not found.');
        const [assignments, enrollments] = await Promise.all([
          this.getData<Assignment[]>('Assignment/mine'),
          this.getData<StudentActivity[]>(`StudentActivity/student/${this.studentId}`)
        ]);
        this.assignments = assignments;
        this.studentActivities = enrollments;
      }

      if (!this.availableBlocks.some(b => b.id === this.selectedBlockId)) {
        this.selectedBlockId = this.availableBlocks[0]?.id ?? 0;
        this.selectedGroupId = 0;
      }
      if (this.isCoordinator && !this.availableGroups.some(g => g.id === this.selectedGroupId)) {
        this.selectedGroupId = this.availableGroups[0]?.id ?? 0;
      }
      if (!this.initializedWeek) {
        this.goToFirstAvailableWeek();
        this.initializedWeek = true;
      }
      this.currentPage = 1;
    } catch (error) {
      console.error(error);
      this.errorMessage = error instanceof Error ? error.message : 'Unable to load schedule.';
    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }

  get availableBlocks(): StudyBlock[] {
    if (this.isCoordinator) return this.studyBlocks;
    return this.studyBlocks.filter(block =>
      this.assignments.some(a => a.studyBlockId === block.id));
  }

  get availableGroups(): PedagogicalGroup[] {
    return this.groups.filter(g => g.studyBlockId === this.selectedBlockId);
  }

  onBlockChange(): void {
    this.selectedGroupId = this.isCoordinator ? this.availableGroups[0]?.id ?? 0 : 0;
    this.currentPage = 1;
    this.goToFirstAvailableWeek();
  }

  onGroupChange(): void { this.currentPage = 1; }
  clearFilters(): void { this.selectedGroupId = 0; this.currentPage = 1; }

  private normalize(value: string): string {
    return value.trim().replace(/\s+/g, ' ').toLowerCase();
  }

  // Une séance sans groupe ET sans sous-groupe = cours commun au bloc.
  // Les étiquettes A et B ne sont PAS des cours communs.
  isCommonSession(session: ScheduledSession, activity?: Activity): boolean {
    if (session.pedagogicalGroupId != null && session.pedagogicalGroupId !== 0) {
      return false;
    }
    const label = this.normalize(session.hyperplanningGroupLabel ?? '');
    if (!label) return true;
    if (['all', 'all groups', 'tous', 'tous les groupes', 'commun', 'general', 'général'].includes(label)) {
      return true;
    }
    const currentActivity = activity ?? this.activities.find(a => a.id === session.activityId);
    const block = this.studyBlocks.find(b => b.id === currentActivity?.studyBlockId);
    return !!block && label === this.normalize(block.name);
  }

  // Retourne le groupe SEULEMENT si l'étiquette identifie clairement G1, G2, etc.
  // Les sous-groupes A/B restent non résolus.
  private groupNumber(label: string | null | undefined): number | null {
    if (!label) return null;
    const match = label.trim().match(/(?:^|[\s-])G\s*(\d+)$/i);
    return match ? Number(match[1]) : null;
  }

  private sessionBelongsToGroup(
    session: ScheduledSession, groupId: number, activity: Activity
  ): boolean {
    const group = this.groups.find(g => g.id === groupId);
    if (!group || group.studyBlockId !== activity.studyBlockId) return false;
    if (this.isCommonSession(session, activity)) return true;

    if (session.pedagogicalGroupId != null && session.pedagogicalGroupId !== 0) {
      return session.pedagogicalGroupId === groupId;
    }
    const fromSession = this.groupNumber(session.hyperplanningGroupLabel);
    const fromGroup = this.groupNumber(group.name);
    return fromSession !== null && fromGroup !== null && fromSession === fromGroup;
  }

  get filteredSessions(): ScheduledSession[] {
    if (this.selectedBlockId === 0) return [];
    const filtered = this.sessions.filter(session => {
      const activity = this.activities.find(a => a.id === session.activityId);
      if (!activity || activity.studyBlockId !== this.selectedBlockId) return false;

      if (this.isStudent) {
        const enrolled = this.studentActivities.some(a => a.activityId === session.activityId);
        const assignment = this.assignments.find(a => a.studyBlockId === this.selectedBlockId);
        return enrolled && !!assignment &&
          this.sessionBelongsToGroup(session, assignment.groupId, activity);
      }
      if (this.isCoordinator && this.selectedGroupId !== 0) {
        return this.sessionBelongsToGroup(session, this.selectedGroupId, activity);
      }
      return true;
    });

    // Déduplique une même séance commune importée plusieurs fois à l'identique.
    // On ne déduplique pas les séances de G1/G2 : ce sont des groupes différents.
    const commonSeen = new Set<string>();
    return filtered.filter(session => {
      if (!this.isCommonSession(session)) return true;
      const key = [session.activityId, session.startTime, session.endTime, session.room].join('|');
      if (commonSeen.has(key)) return false;
      commonSeen.add(key);
      return true;
    }).sort((a, b) => new Date(a.startTime).getTime() - new Date(b.startTime).getTime());
  }

  private formatDate(date: Date): string {
    const y = date.getFullYear();
    const m = String(date.getMonth() + 1).padStart(2, '0');
    const d = String(date.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private addDays(date: Date, days: number): Date {
    const result = new Date(date);
    result.setDate(result.getDate() + days);
    return result;
  }

  changeWeek(date: Date): void {
    const monday = new Date(date);
    monday.setHours(0, 0, 0, 0);
    monday.setDate(monday.getDate() - ((monday.getDay() + 6) % 7));
    this.weekStart = monday;
    this.selectedDate = this.formatDate(date);
    this.weekDays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri'].map((label, index) => {
      const current = this.addDays(monday, index);
      return { date: current, label, key: this.formatDate(current) };
    });
    this.currentPage = 1;
  }

  private goToFirstAvailableWeek(): void {
    const now = new Date();
    const upcoming = this.filteredSessions.find(s => new Date(s.startTime) >= now);
    const first = upcoming ?? this.filteredSessions[0];
    this.changeWeek(first ? new Date(first.startTime) : now);
  }

  previousWeek(): void { this.changeWeek(this.addDays(this.weekStart, -7)); }
  nextWeek(): void { this.changeWeek(this.addDays(this.weekStart, 7)); }
  currentWeek(): void { this.changeWeek(new Date()); }
  goToDate(): void {
    if (this.selectedDate) this.changeWeek(new Date(`${this.selectedDate}T12:00:00`));
  }

  get weekLabel(): string {
    const first = this.weekStart.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
    const last = this.addDays(this.weekStart, 4).toLocaleDateString('en-GB', {
      day: 'numeric', month: 'short', year: 'numeric'
    });
    return `${first} - ${last}`;
  }

  get weekSessions(): ScheduledSession[] {
    const nextMonday = this.addDays(this.weekStart, 7);
    return this.filteredSessions.filter(s => {
      const date = new Date(s.startTime);
      return date >= this.weekStart && date < nextMonday;
    });
  }

  get totalPages(): number { return Math.max(1, Math.ceil(this.weekSessions.length / this.pageSize)); }
  get pageNumber(): number { return Math.min(this.currentPage, this.totalPages); }
  get paginatedSessions(): ScheduledSession[] {
    const start = (this.pageNumber - 1) * this.pageSize;
    return this.weekSessions.slice(start, start + this.pageSize);
  }
  previousPage(): void { if (this.currentPage > 1) this.currentPage--; }
  nextPage(): void { if (this.currentPage < this.totalPages) this.currentPage++; }

  get totalSyncPages(): number { return Math.max(1, Math.ceil(this.syncHistory.length / this.syncPageSize)); }
  get syncPageNumber(): number { return Math.min(this.syncCurrentPage, this.totalSyncPages); }
  get paginatedSyncHistory(): HyperplanningSync[] {
    const start = (this.syncPageNumber - 1) * this.syncPageSize;
    return this.syncHistory.slice(start, start + this.syncPageSize);
  }
  previousSyncPage(): void { if (this.syncCurrentPage > 1) this.syncCurrentPage--; }
  nextSyncPage(): void { if (this.syncCurrentPage < this.totalSyncPages) this.syncCurrentPage++; }

  getDaySessions(day: Date): CalendarEvent[] {
    const key = this.formatDate(day);
    const first = this.startHour * 60;
    const last = this.endHour * 60;
    const events: CalendarEvent[] = this.weekSessions
      .filter(s => this.formatDate(new Date(s.startTime)) === key)
      .map(s => {
        const start = new Date(s.startTime);
        const end = new Date(s.endTime);
        const startMinutes = start.getHours() * 60 + start.getMinutes();
        const endMinutes = startMinutes + (end.getTime() - start.getTime()) / 60000;
        const a = Math.max(startMinutes, first);
        const b = Math.min(endMinutes, last);
        return {
          ...s, startMinutes, endMinutes,
          top: (a - first) * this.hourHeight / 60,
          height: Math.max(0, (b - a) * this.hourHeight / 60),
          left: 0, width: 100, conflict: false
        };
      })
      .filter(e => e.height > 0)
      .sort((a, b) => a.startMinutes - b.startMinutes);

    let cluster: CalendarEvent[] = [];
    let clusterEnd = -1;
    const positionCluster = () => {
      const laneEnds: number[] = [];
      for (const event of cluster) {
        let lane = laneEnds.findIndex(end => end <= event.startMinutes);
        if (lane === -1) { lane = laneEnds.length; laneEnds.push(event.endMinutes); }
        else laneEnds[lane] = event.endMinutes;
        event.left = lane;
      }
      const count = laneEnds.length;
      for (const event of cluster) {
        event.width = 100 / count;
        event.left *= event.width;
        const overlapsAnotherCourse = cluster.some(other =>
          other !== event && other.activityId !== event.activityId &&
          event.startMinutes < other.endMinutes && other.startMinutes < event.endMinutes);
        // En affichage "All Groups", les séances G1/G2 simultanées ne sont pas un conflit étudiant.
        event.conflict = overlapsAnotherCourse && (this.isStudent || this.selectedGroupId !== 0);
      }
      cluster = [];
    };
    for (const event of events) {
      if (cluster.length && event.startMinutes >= clusterEnd) {
        positionCluster();
        clusterEnd = -1;
      }
      cluster.push(event);
      clusterEnd = Math.max(clusterEnd, event.endMinutes);
    }
    if (cluster.length) positionCluster();
    return events;
  }

  getActivityName(id: number): string {
    return this.activities.find(a => a.id === id)?.name ?? 'Unknown course';
  }
  getGroupName(id: number | null): string {
    if (id == null || id === 0) return 'All Groups';
    return this.groups.find(g => g.id === id)?.name ?? 'Unknown group';
  }
  getSessionGroup(session: ScheduledSession): string {
    if (this.isCommonSession(session)) return 'All Groups';
    if (session.pedagogicalGroupId != null && session.pedagogicalGroupId !== 0) {
      return this.getGroupName(session.pedagogicalGroupId);
    }
    return session.hyperplanningGroupLabel ?? 'Unknown subgroup';
  }
  getBlockName(activityId: number): string {
    const activity = this.activities.find(a => a.id === activityId);
    return this.studyBlocks.find(b => b.id === activity?.studyBlockId)?.name ?? 'Unknown block';
  }

  async synchronize(): Promise<void> {
    if (!this.isCoordinator || this.synchronizing) return;
    if (!this.hasValidToken()) {
      this.syncError = 'Session expired. Please log in again.';
      return;
    }
    if (this.fromWeek < 1 || this.toWeek > 14 || this.fromWeek > this.toWeek) {
      this.syncError = 'Select a valid range of weeks (1–14).';
      return;
    }
    this.synchronizing = true;
    this.syncMessage = '';
    this.syncError = '';
    try {
      const response = await fetch(`${this.apiUrl}/Hyperplanning/synchronize`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({
          promotions: [this.promotion],
          fromWeek: this.fromWeek,
          toWeek: this.toWeek
        })
      });
      const raw = await response.text();
      let result: { message?: string } | null = null;
      if (raw) {
        try { result = JSON.parse(raw); }
        catch { result = { message: raw }; }
      }
      if (!response.ok) throw new Error(
        response.status === 401 ? 'Session expired. Please log in again.'
          : result?.message ?? `Synchronization error (${response.status}).`
      );
      this.syncMessage = result?.message ?? 'Synchronization started.';
      await this.loadSyncInfo();
    } catch (error) {
      console.error(error);
      this.syncError = error instanceof Error ? error.message : 'Synchronization failed.';
    } finally {
      this.synchronizing = false;
      this.cdr.markForCheck();
    }
  }

  async loadSyncInfo(): Promise<void> {
    if (!this.isCoordinator || !this.hasValidToken()) return;
    try {
      const [status, history] = await Promise.all([
        this.getData<unknown>('Hyperplanning/synchronize/status'),
        this.getData<HyperplanningSync[]>('Hyperplanning/sync')
      ]);
      this.syncStatus = status;
      this.syncHistory = Array.isArray(history) ? history : [];
      this.syncHistory.sort((a, b) =>
        new Date(b.importedAtUtc).getTime() - new Date(a.importedAtUtc).getTime());
      if (this.syncCurrentPage > this.totalSyncPages) this.syncCurrentPage = this.totalSyncPages;
      this.syncError = '';
    } catch (error) {
      console.error(error);
      this.syncError = error instanceof Error ? error.message : 'Unable to load synchronization status.';
    } finally {
      this.cdr.markForCheck();
    }
  }
}
