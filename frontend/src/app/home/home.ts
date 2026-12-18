import { API_URL } from '../config/api';
import { Component, OnInit, OnDestroy, ChangeDetectorRef, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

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

interface StudentActivity {
  id: number;
  studentId: number;
  activityId: number;
}

interface Student {
  id: number;
  studentNumber: string;
  firstName: string;
  lastName: string;
}

interface DashboardCard {
  label: string;
  value: number | null;
  description: string;
  link: string;
  accent: string;
  symbol: string;
}

interface DashboardLink {
  title: string;
  description: string;
  link: string;
  symbol: string;
}

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './home.html',
  styleUrl: './home.css'
})
export class Home implements OnInit, OnDestroy {
  private readonly apiUrl = API_URL;
  private readonly cdr = inject(ChangeDetectorRef);

  username = '';
  role = '';
  studentId = 0;

  loading = true;
  warningMessage = '';

  studyBlocks: StudyBlock[] = [];
  groups: PedagogicalGroup[] = [];
  assignments: Assignment[] = [];
  requests: ChangeRequest[] = [];
  students: Student[] = [];

  groupCount: number | null = null;
  assignmentCount: number | null = null;
  studentCount: number | null = null;
  courseCount: number | null = null;
  requestCount: number | null = null;
  pendingCount: number | null = null;
  acceptedCount: number | null = null;

  constructor() {
    const token = sessionStorage.getItem('token');

    if (!token) return;

    try {
      const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
      const payload = JSON.parse(new TextDecoder().decode(bytes));

      this.username = payload['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name']
        ?? payload['unique_name'] ?? payload['name'] ?? '';

      this.role = payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role']
        ?? payload['role'] ?? '';

      this.studentId = Number(payload['studentId'] ?? 0);
    } catch (error) {
      console.error('Unable to read JWT:', error);
    }
  }

  get isCoordinator(): boolean {
    return this.role === 'Coordinator';
  }

  get isStudent(): boolean {
    return this.role === 'Student';
  }

  ngOnInit(): void {
    window.addEventListener('groupswitch-requests-updated', this.onRequestsUpdated);
    void this.loadDashboard();
  }

  ngOnDestroy(): void {
    window.removeEventListener('groupswitch-requests-updated', this.onRequestsUpdated);
  }

  private onRequestsUpdated = () => {
    void this.loadDashboard();
  };

  private getHeaders(): Record<string, string> {
    return { Authorization: `Bearer ${sessionStorage.getItem('token') ?? ''}` };
  }

  private async getList<T>(endpoint: string): Promise<T[]> {
    const response = await fetch(`${this.apiUrl}/${endpoint}`, {
      headers: this.getHeaders()
    });

    if (!response.ok) {
      throw new Error(`${endpoint}: HTTP ${response.status}`);
    }

    const data: unknown = await response.json();
    if (!Array.isArray(data)) {
      throw new Error(`${endpoint}: invalid response`);
    }

    return data as T[];
  }

  async loadDashboard(): Promise<void> {
    this.loading = true;
    this.warningMessage = '';

    // Réinitialiser les valeurs : ne jamais afficher 0 quand l'API a échoué.
    this.groupCount = null;
    this.assignmentCount = null;
    this.studentCount = null;
    this.courseCount = null;
    this.requestCount = null;
    this.pendingCount = null;
    this.acceptedCount = null;

    try {
      const [blocksResult, groupsResult, assignmentsResult, requestsResult] =
        await Promise.allSettled([
          this.getList<StudyBlock>('StudyBlock'),
          this.getList<PedagogicalGroup>('PedagogicalGroup'),
          this.getList<Assignment>(this.isCoordinator ? 'Assignment' : 'Assignment/mine'),
          this.getList<ChangeRequest>(this.isCoordinator ? 'ChangeRequest' : 'ChangeRequest/mine')
        ]);

      const problems: string[] = [];

      if (blocksResult.status === 'fulfilled') {
        this.studyBlocks = blocksResult.value;
      } else {
        this.studyBlocks = [];
        problems.push('study blocks');
      }

      if (groupsResult.status === 'fulfilled') {
        this.groups = groupsResult.value;
        this.groupCount = this.groups.length;
      } else {
        this.groups = [];
        problems.push('groups');
      }

      if (assignmentsResult.status === 'fulfilled') {
        this.assignments = assignmentsResult.value;
        this.assignmentCount = this.isStudent
          ? new Set(this.assignments.map(a => a.groupId)).size
          : this.assignments.length;
      } else {
        this.assignments = [];
        problems.push('assignments');
      }

      if (requestsResult.status === 'fulfilled') {
        this.requests = requestsResult.value;
        this.requestCount = this.requests.length;
        this.pendingCount = this.requests.filter(r => r.status === 'Pending').length;
        this.acceptedCount = this.requests.filter(r => r.status === 'Accepted').length;
      } else {
        this.requests = [];
        problems.push('change requests');
      }

      if (this.isCoordinator) {
        try {
          this.students = await this.getList<Student>('Student');
          this.studentCount = this.students.length;
        } catch {
          this.students = [];
          problems.push('students');
        }
      } else if (this.isStudent && this.studentId > 0) {
        try {
          const courses = await this.getList<StudentActivity>(
            `StudentActivity/student/${this.studentId}`
          );
          this.courseCount = courses.length;
        } catch {
          problems.push('courses');
        }
      } else if (this.isStudent) {
        problems.push('student account');
      }

      if (problems.length > 0) {
        this.warningMessage = 'Some dashboard data could not be loaded. You can try Refresh.';
        console.warn('Unavailable dashboard data:', problems.join(', '));
      }
    } catch (error) {
      console.error('Dashboard error:', error);
      this.warningMessage = 'Unable to load the dashboard. Please try again.';
    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }

  get dashboardCards(): DashboardCard[] {
    if (this.isCoordinator) {
      return [
        { label: 'Students', value: this.studentCount, description: 'Registered students', link: '/students', accent: 'blue', symbol: 'ST' },
        { label: 'Groups', value: this.groupCount, description: 'Pedagogical groups', link: '/groups', accent: 'purple', symbol: 'GR' },
        { label: 'Pending requests', value: this.pendingCount, description: 'Waiting for a decision', link: '/change-requests', accent: 'orange', symbol: 'PR' },
        { label: 'Total requests', value: this.requestCount, description: 'All change requests', link: '/change-requests', accent: 'green', symbol: 'CR' }
      ];
    }

    return [
      { label: 'My groups', value: this.assignmentCount, description: 'Current assignments', link: '/groups', accent: 'blue', symbol: 'GR' },
      { label: 'My courses', value: this.courseCount, description: 'Enrolled activities', link: '/my-courses', accent: 'purple', symbol: 'CO' },
      { label: 'Pending requests', value: this.pendingCount, description: 'Waiting for a decision', link: '/change-requests', accent: 'orange', symbol: 'PR' },
      { label: 'Accepted requests', value: this.acceptedCount, description: 'Approved changes', link: '/change-requests', accent: 'green', symbol: 'OK' }
    ];
  }

  get quickLinks(): DashboardLink[] {
    if (this.isCoordinator) {
      return [
        { title: 'Change Requests', description: 'Review requests and AI solutions', link: '/change-requests', symbol: 'CR' },
        { title: 'Groups', description: 'Manage groups and assignments', link: '/groups', symbol: 'GR' },
        { title: 'Students', description: 'Manage student records and labels', link: '/students', symbol: 'ST' },
        { title: 'Hyperplanning', description: 'View and synchronize schedules', link: '/hyperplanning', symbol: 'HP' },
        { title: 'Import Data', description: 'Import students, groups and courses', link: '/data-import', symbol: 'CSV' },
        { title: 'Notifications', description: 'See updates and new activity', link: '/notifications', symbol: 'NO' }
      ];
    }

    return [
      { title: 'Change Requests', description: 'Request a group change or view its status', link: '/change-requests', symbol: 'CR' },
      { title: 'My groups', description: 'See your pedagogical groups', link: '/groups', symbol: 'GR' },
      { title: 'My schedule', description: 'Check your Hyperplanning timetable', link: '/hyperplanning', symbol: 'HP' },
      { title: 'My Courses', description: 'Manage the courses you are attending', link: '/my-courses', symbol: 'CO' },
      { title: 'Notifications', description: 'See decisions and recent updates', link: '/notifications', symbol: 'NO' }
    ];
  }

  get recentRequests(): ChangeRequest[] {
    return [...this.requests].sort((a, b) => b.id - a.id).slice(0, 4);
  }

  get myAssignments(): Assignment[] {
    return [...this.assignments].sort((a, b) => a.studyBlockId - b.studyBlockId);
  }

  getGroupName(groupId: number): string {
    return this.groups.find(g => g.id === groupId)?.name ?? `Group #${groupId}`;
  }

  getBlockName(blockId: number): string {
    return this.studyBlocks.find(b => b.id === blockId)?.name ?? `Block #${blockId}`;
  }

  getStudentName(request: ChangeRequest): string {
    if (!this.isCoordinator) return this.username;
    const assignment = this.assignments.find(a => a.id === request.assignmentId);
    const student = this.students.find(s => s.id === assignment?.studentId);
    return student ? `${student.firstName} ${student.lastName}` : `Request #${request.id}`;
  }

  statusClass(status: string): string {
    switch (status.toLowerCase()) {
      case 'pending': return 'pending';
      case 'accepted': return 'accepted';
      case 'rejected':
      case 'refused': return 'rejected';
      default: return 'unknown';
    }
  }
}
