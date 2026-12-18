import { API_URL } from '../config/api';
import { Component, OnInit, OnDestroy, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

interface StudyBlock {
  id: number;
  name: string;
}

interface PedagogicalGroup {
  id: number;
  name: string;
  capacity: number;
  studyBlockId: number;
}

interface Student {
  id: number;
  firstName: string;
  lastName: string;
  studentNumber: string;
}

interface Assignment {
  id: number;
  studentId: number;
  groupId: number;
  studyBlockId: number;
}

interface ChangeRequest {
  id: number;
  assignmentId: number;
  studyBlockId: number;
  currentGroupId: number;
  desiredGroupId: number;
  reason: string;
  status: string;
}

interface ExchangeProposal {
  studyBlockId: number;
  requestIds: number[];
}

interface TimetableResult {
  status: string;
  message: string;
  canOverride: boolean;
}

interface AiTimePreference {
  kind: string;
  day: string;
  startTime: string;
  endTime: string;
  mandatory: boolean;
}

interface AiRequestAnalysis {
  summary: string;
  preferences: string[];
  hardConstraints: string[];
  mentionedActivities: string[];
  requiredActivities: string[];
  uncertainties: string[];
  timePreferences: AiTimePreference[];
}

interface GroupSolution {
  groupId: number;
  groupName: string;
  requestedGroup: boolean;
  capacity: number;
  studentsCount: number;
  hasSpace: boolean;
  timetableStatus: number | string;
  timetableReason: string;
  softPreferenceViolations: number;
  warnings: string[];
  technicallyPossible: boolean;
  needsCoordinatorReview: boolean;
}

interface ExchangeSolution {
  requestIds: number[];
  timetablesCompatible: boolean;
  warnings: string[];
}

interface SolutionSearchResult {
  changeRequestId: number;
  aiAvailable: boolean;
  aiWarning: string | null;
  analysis: AiRequestAnalysis | null;
  groups: GroupSolution[];
  exchanges: ExchangeSolution[];
}

@Component({
  selector: 'app-change-requests',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './change-requests.html',
  styleUrl: './change-requests.css'
})
export class ChangeRequests implements OnInit, OnDestroy {

  private cdr = inject(ChangeDetectorRef);
  private apiUrl = API_URL;

  role = '';

  studyBlocks: StudyBlock[] = [];
  groups: PedagogicalGroup[] = [];
  students: Student[] = [];
  assignments: Assignment[] = [];
  requests: ChangeRequest[] = [];
  cycles: ExchangeProposal[] = [];

  loading = true;
  saving = false;
  errorMessage = '';

  // Recherche et pagination
  searchRequest = '';
  currentPage = 1;
  pageSize = 5;

  // Student
  showForm = false;
  selectedAssignmentId = 0;
  selectedGroupId = 0;
  reason = '';

  // Coordinator
  activeTab = 'pending';
  selectedBlockId = 0;

  reviewingRequest: ChangeRequest | null = null;
  timetable: TimetableResult | null = null;
  checkingTimetable = false;

  // AI: current request analysis and suggestions
  aiAnalysis: AiRequestAnalysis | null = null;
  aiLoading = false;
  aiError = '';
  solutionResult: SolutionSearchResult | null = null;
  solutionsLoading = false;
  solutionsError = '';

  allowConflict = false;
  justification = '';

  // Exchanges
  selectedCycle: ExchangeProposal | null = null;
  allowCycleConflict = false;
  cycleJustification = '';
  cycleError = '';

  constructor() {
    const token = sessionStorage.getItem('token');

    if (token) {
      try {
        const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
        const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
        const payload = JSON.parse(new TextDecoder().decode(bytes));

        this.role = payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ?? '';

      } catch (error) {
        console.error('Invalid token:', error);
      }
    }
  }

  get isCoordinator(): boolean {
    return this.role === 'Coordinator';
  }

  get isStudent(): boolean {
    return this.role === 'Student';
  }

  private getHeaders() {
    return {
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${sessionStorage.getItem('token') ?? ''}`
    };
  }

  ngOnInit() {
    window.addEventListener('groupswitch-requests-updated', this.onRequestsUpdated);
    this.loadData();
  }

  ngOnDestroy() {
    window.removeEventListener('groupswitch-requests-updated', this.onRequestsUpdated);
  }

  private onRequestsUpdated = () => {
    this.loadData();
  };

  // Charger les données
  async loadData() {
    this.loading = true;
    this.errorMessage = '';

    try {
      const [blocksResponse, groupsResponse] = await Promise.all([
        fetch(`${this.apiUrl}/StudyBlock`, { headers: this.getHeaders() }),
        fetch(`${this.apiUrl}/PedagogicalGroup`, { headers: this.getHeaders() })
      ]);

      if (!blocksResponse.ok || !groupsResponse.ok) {
        throw new Error('Unable to load groups');
      }

      this.studyBlocks = await blocksResponse.json();
      this.groups = await groupsResponse.json();

      if (this.isStudent) {
        const [assignmentsResponse, requestsResponse] = await Promise.all([
          fetch(`${this.apiUrl}/Assignment/mine`, { headers: this.getHeaders() }),
          fetch(`${this.apiUrl}/ChangeRequest/mine`, { headers: this.getHeaders() })
        ]);

        if (!assignmentsResponse.ok || !requestsResponse.ok) {
          throw new Error('Unable to load your requests');
        }

        this.assignments = await assignmentsResponse.json();
        this.requests = await requestsResponse.json();
      }

      if (this.isCoordinator) {
        const [studentsResponse, assignmentsResponse, requestsResponse] = await Promise.all([
          fetch(`${this.apiUrl}/Student`, { headers: this.getHeaders() }),
          fetch(`${this.apiUrl}/Assignment`, { headers: this.getHeaders() }),
          fetch(`${this.apiUrl}/ChangeRequest`, { headers: this.getHeaders() })
        ]);

        if (!studentsResponse.ok || !assignmentsResponse.ok || !requestsResponse.ok) {
          throw new Error('Unable to load requests');
        }

        this.students = await studentsResponse.json();
        this.assignments = await assignmentsResponse.json();
        this.requests = await requestsResponse.json();

        if (this.selectedBlockId === 0 && this.studyBlocks.length > 0) {
          this.selectedBlockId = this.studyBlocks[0].id;
        }

        if (this.activeTab === 'two' || this.activeTab === 'three') {
          await this.loadCycles();
        }
      }

    } catch (error) {
      console.error(error);
      this.errorMessage = 'Unable to load change requests';

    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }

  // STUDENT - Ouvrir le formulaire
  openForm() {
    this.selectedAssignmentId = 0;
    this.selectedGroupId = 0;
    this.reason = '';
    this.showForm = true;
  }

  get availableGroups(): PedagogicalGroup[] {
    const assignment = this.assignments.find(a => a.id === this.selectedAssignmentId);

    if (!assignment) {
      return [];
    }

    return this.groups.filter(g =>
      g.studyBlockId === assignment.studyBlockId &&
      g.id !== assignment.groupId
    );
  }

  hasPendingRequest(assignmentId: number): boolean {
    return this.requests.some(r =>
      r.assignmentId === assignmentId &&
      r.status === 'Pending'
    );
  }

  // STUDENT - Créer une demande
  async createRequest() {
    if (!this.isStudent || this.saving) return;

    if (!this.selectedAssignmentId || !this.selectedGroupId || !this.reason.trim()) {
      alert('Please complete all fields');
      return;
    }

    const assignment = this.assignments.find(a => a.id === this.selectedAssignmentId);
    const group = this.groups.find(g => g.id === this.selectedGroupId);

    if (!assignment || !group ||
      assignment.studyBlockId !== group.studyBlockId ||
      assignment.groupId === group.id) {
      alert('Please select another group from the same study block');
      return;
    }

    if (this.hasPendingRequest(assignment.id)) {
      alert('You already have a pending request for this assignment');
      return;
    }

    this.saving = true;

    try {
      const response = await fetch(`${this.apiUrl}/ChangeRequest`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({
          assignmentId: this.selectedAssignmentId,
          desiredGroupId: this.selectedGroupId,
          reason: this.reason.trim()
        })
      });

      if (response.ok) {
        this.showForm = false;
        await this.loadData();
      } else {
        alert(await this.getError(response));
      }

    } catch (error) {
      console.error(error);
      alert('Connection error');

    } finally {
      this.saving = false;
      this.cdr.markForCheck();
    }
  }

  // COORDINATOR - Vérifier les horaires
  async reviewRequest(request: ChangeRequest) {
    this.reviewingRequest = request;
    this.resetAiReview();
    this.timetable = null;
    this.allowConflict = false;
    this.justification = '';
    this.checkingTimetable = true;

    try {
      const response = await fetch(
        `${this.apiUrl}/ChangeRequest/${request.id}/timetable`,
        { headers: this.getHeaders() }
      );

      if (!response.ok) {
        throw new Error(await this.getError(response));
      }

      this.timetable = await response.json();

    } catch (error) {
      console.error(error);
      alert('Unable to check timetable');

    } finally {
      this.checkingTimetable = false;
      this.cdr.markForCheck();
    }
  }

  // Effacer les résultats IA lors du changement de demande.
  private resetAiReview() {
    this.aiAnalysis = null;
    this.aiLoading = false;
    this.aiError = '';
    this.solutionResult = null;
    this.solutionsLoading = false;
    this.solutionsError = '';
  }

  closeReview() {
    this.reviewingRequest = null;
    this.resetAiReview();
  }

  // COORDINATOR - Analyze Request: Groq analyse uniquement le motif.
  async analyzeRequest() {
    if (!this.isCoordinator || !this.reviewingRequest ||
      this.aiLoading || this.solutionsLoading) return;

    const requestId = this.reviewingRequest.id;
    const motif = this.reviewingRequest.reason;
    this.aiLoading = true;
    this.aiError = '';
    this.aiAnalysis = null;
    this.solutionResult = null;
    this.solutionsError = '';

    try {
      const response = await fetch(`${this.apiUrl}/Ai/analyze`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({ motif })
      });

      if (!response.ok) {
        throw new Error(await this.getError(response));
      }

      const data: AiRequestAnalysis = await response.json();
      if (this.reviewingRequest?.id === requestId) {
        this.aiAnalysis = data;
      }
    } catch (error) {
      console.error(error);
      if (this.reviewingRequest?.id === requestId) {
        this.aiError = error instanceof Error ? error.message : 'AI analysis unavailable';
      }
    } finally {
      this.aiLoading = false;
      this.cdr.markForCheck();
    }
  }

  // COORDINATOR - Find Solutions: analyse + contrôles métier côté C#.
  async findSolutions() {
    if (!this.isCoordinator || !this.reviewingRequest ||
      this.solutionsLoading || this.aiLoading) return;

    const requestId = this.reviewingRequest.id;
    this.solutionsLoading = true;
    this.solutionsError = '';
    this.solutionResult = null;
    this.aiError = '';

    try {
      const response = await fetch(
        `${this.apiUrl}/solutions/change-request/${requestId}`,
        { method: 'POST', headers: this.getHeaders() }
      );

      if (!response.ok) {
        throw new Error(await this.getError(response));
      }

      const data: SolutionSearchResult = await response.json();
      if (this.reviewingRequest?.id === requestId) {
        this.solutionResult = data;
        this.aiAnalysis = data.analysis;
      }
    } catch (error) {
      console.error(error);
      if (this.reviewingRequest?.id === requestId) {
        this.solutionsError = error instanceof Error ? error.message : 'Unable to find solutions';
      }
    } finally {
      this.solutionsLoading = false;
      this.cdr.markForCheck();
    }
  }

  getAiTimetableStatus(status: number | string): string {
    if (status === 0 || status === 'Compatible') return 'Compatible';
    if (status === 1 || status === 'Conflict') return 'Conflict';
    return 'Unknown';
  }

  // Une solution techniquement possible reste soumise à Medol et aux règles métier.
  getGroupDecision(group: GroupSolution): string {
    if (!group.hasSpace) return 'Full group';
    if (this.getAiTimetableStatus(group.timetableStatus) === 'Unknown') return 'Timetable unverified';
    if (this.getAiTimetableStatus(group.timetableStatus) === 'Conflict') return 'Timetable conflict';
    if (group.technicallyPossible) return 'Candidate - coordinator review required';
    return 'Needs review';
  }

  get canAccept(): boolean {
    if (!this.timetable) {
      return false;
    }

    if (this.timetable.status === 'Compatible') {
      return true;
    }

    if (this.timetable.status === 'Conflict') {
      return this.allowConflict && this.justification.trim().length > 0;
    }

    return false;
  }

  // COORDINATOR - Accepter une demande
  async acceptRequest() {
    if (!this.reviewingRequest || !this.canAccept || this.saving) return;

    this.saving = true;

    try {
      const response = await fetch(
        `${this.apiUrl}/ChangeRequest/${this.reviewingRequest.id}/accept`,
        {
          method: 'PUT',
          headers: this.getHeaders(),
          body: JSON.stringify({
            allowConflict: this.allowConflict,
            justification: this.justification
          })
        }
      );

      if (response.ok) {
        this.closeReview();
        await this.loadData();
      } else {
        alert(await this.getError(response));
      }

    } catch (error) {
      console.error(error);
      alert('Connection error');

    } finally {
      this.saving = false;
      this.cdr.markForCheck();
    }
  }

  // COORDINATOR - Refuser une demande
  async rejectRequest(id: number) {
    if (!this.isCoordinator || this.saving) return;

    if (!confirm('Are you sure you want to reject this request?')) {
      return;
    }

    this.saving = true;

    try {
      const response = await fetch(`${this.apiUrl}/ChangeRequest/${id}/reject`, {
        method: 'PUT',
        headers: this.getHeaders()
      });

      if (response.ok) {
        this.closeReview();
        await this.loadData();
      } else {
        alert(await this.getError(response));
      }

    } catch (error) {
      console.error(error);
      alert('Connection error');

    } finally {
      this.saving = false;
      this.cdr.markForCheck();
    }
  }

  // COORDINATOR - Changer d'onglet
  openTab(tab: string) {
    this.activeTab = tab;

    this.searchRequest = '';
    this.currentPage = 1;

    if (tab === 'two' || tab === 'three') {
      this.loadCycles();
    }
  }

  // COORDINATOR - Récupérer les échanges
  async loadCycles() {
    if (!this.selectedBlockId) return;

    this.cycleError = '';
    this.cycles = [];

    try {
      const response = await fetch(
        `${this.apiUrl}/Exchange/cycles/${this.selectedBlockId}`,
        { headers: this.getHeaders() }
      );

      if (!response.ok) {
        throw new Error(await this.getError(response));
      }

      this.cycles = await response.json();

    } catch (error) {
      console.error(error);
      this.cycleError = 'Unable to load exchanges';

    } finally {
      this.cdr.markForCheck();
    }
  }

  // COORDINATOR - Appliquer un échange
  async applyCycle() {
    if (!this.isCoordinator || !this.selectedCycle || this.saving) return;

    if (this.allowCycleConflict && !this.cycleJustification.trim()) {
      alert('A justification is required');
      return;
    }

    this.saving = true;

    try {
      const response = await fetch(`${this.apiUrl}/Exchange/apply`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({
          requestIds: this.selectedCycle.requestIds,
          allowConflict: this.allowCycleConflict,
          justification: this.cycleJustification
        })
      });

      if (response.ok) {
        this.selectedCycle = null;
        await this.loadData();
        alert('Exchange applied successfully');
      } else {
        alert(await this.getError(response));
      }

    } catch (error) {
      console.error(error);
      alert('Connection error');

    } finally {
      this.saving = false;
      this.cdr.markForCheck();
    }
  }

  // Demandes en attente
  get pendingRequests(): ChangeRequest[] {
    return this.requests.filter(r => r.status === 'Pending');
  }

  // Historique des demandes
  get historyRequests(): ChangeRequest[] {
    return this.requests.filter(r => r.status !== 'Pending');
  }

  // Recherche
  get filteredRequests(): ChangeRequest[] {
    let items = this.requests;

    if (this.isCoordinator) {
      if (this.activeTab === 'pending') {
        items = this.pendingRequests;
      }

      if (this.activeTab === 'history') {
        items = this.historyRequests;
      }
    }

    const search = this.searchRequest.trim().toLowerCase();

    if (!search) {
      return items;
    }

    return items.filter(request => {
      const assignment = this.assignments.find(
        a => a.id === request.assignmentId
      );

      const student = this.students.find(
        s => s.id === assignment?.studentId
      );

      return (
        this.getStudentName(request).toLowerCase().includes(search) ||
        (student?.studentNumber ?? '').toLowerCase().includes(search) ||
        this.getBlockName(request.studyBlockId).toLowerCase().includes(search) ||
        this.getGroupName(request.currentGroupId).toLowerCase().includes(search) ||
        this.getGroupName(request.desiredGroupId).toLowerCase().includes(search) ||
        request.reason.toLowerCase().includes(search) ||
        request.status.toLowerCase().includes(search)
      );
    });
  }

  // Nombre de pages
  get totalPages(): number {
    return Math.max(1, Math.ceil(this.filteredRequests.length / this.pageSize));
  }

  // Page actuelle
  get pageNumber(): number {
    return Math.min(this.currentPage, this.totalPages);
  }

  // Demandes de la page
  get paginatedRequests(): ChangeRequest[] {
    const start = (this.pageNumber - 1) * this.pageSize;

    return this.filteredRequests.slice(start, start + this.pageSize);
  }

  previousPage() {
    if (this.pageNumber > 1) {
      this.currentPage = this.pageNumber - 1;
    }
  }

  nextPage() {
    if (this.pageNumber < this.totalPages) {
      this.currentPage = this.pageNumber + 1;
    }
  }

  // Échanges de 2 étudiants
  get twoStudentCycles(): ExchangeProposal[] {
    return this.cycles.filter(c => c.requestIds.length === 2);
  }

  // Échanges de 3 étudiants ou plus
  get threeStudentCycles(): ExchangeProposal[] {
    return this.cycles.filter(c => c.requestIds.length >= 3);
  }

  // Helpers
  getGroupName(id: number): string {
    return this.groups.find(g => g.id === id)?.name ?? 'Unknown group';
  }

  getBlockName(id: number): string {
    return this.studyBlocks.find(b => b.id === id)?.name ?? 'Unknown block';
  }

  getStudentName(request: ChangeRequest): string {
    const assignment = this.assignments.find(a => a.id === request.assignmentId);
    const student = this.students.find(s => s.id === assignment?.studentId);

    return student
      ? `${student.firstName} ${student.lastName}`
      : 'Unknown student';
  }

  getRequestDescription(requestId: number): string {
    const request = this.requests.find(r => r.id === requestId);

    if (!request) {
      return `Request #${requestId}`;
    }

    return `${this.getStudentName(request)}: ` +
      `${this.getGroupName(request.currentGroupId)} → ` +
      `${this.getGroupName(request.desiredGroupId)}`;
  }

  private async getError(response: Response): Promise<string> {
    const data = await response.json().catch(() => null);

    return data?.message ?? data?.title ?? `Error ${response.status}`;
  }
}
