import { API_URL } from '../config/api';
import { Component, OnInit, ChangeDetectorRef, inject } from '@angular/core';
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

interface Assignment {
  id: number;
  studentId: number;
  groupId: number;
  studyBlockId: number;
}

interface Student {
  id: number;
  studentNumber: string;
  firstName: string;
  lastName: string;
  email: string;
}

// Réponse du backend ASP.NET Core : InitialDistributionPreview
interface InitialDistributionPlacement {
  studentId: number;
  studentName: string;
  groupId: number;
  groupName: string;
}

interface InitialDistributionGroupLoad {
  groupId: number;
  groupName: string;
  capacity: number;
  before: number;
  after: number;
}

interface InitialDistributionPreview {
  studyBlockId: number;
  studyBlockName: string;
  seed: number;
  eligibleStudents: number;
  alreadyAssigned: number;
  toAssign: number;
  groups: InitialDistributionGroupLoad[];
  placements: InitialDistributionPlacement[];
  planHash: string;
}

interface InitialDistributionApplyResponse {
  message: string;
  assignedCount: number;
}

interface GroupCount {
  groupId: number;
  studentCount: number;
}

@Component({
  selector: 'app-groups',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './groups.html',
  styleUrl: './groups.css'
})
export class Groups implements OnInit {

  private cdr = inject(ChangeDetectorRef);
  private apiUrl = API_URL;

  studyBlocks: StudyBlock[] = [];
  groups: PedagogicalGroup[] = [];
  assignments: Assignment[] = [];
  students: Student[] = [];

  groupCounts: Record<number, number> = {};

  role: string = '';
  selectedBlockId: number = 0;

  // Initial distribution (Coordinator only)
  distributionOpen = false;
  distributionBlockId = 0;
  distributionSeed = 2027;
  distributionPreview: InitialDistributionPreview | null = null;
  distributionLoading = false;
  distributionApplying = false;
  distributionError = '';
  distributionSuccess = '';

  // Export CSV / PDF
  exportBlockId = 0;
  exportGroupId = 0; // 0 = tous les groupes du bloc
  exporting = false;
  exportError = '';

  loading: boolean = true;
  errorMessage: string = '';
  membersAvailable: boolean = false;

  // Study Blocks
  showBlocksManager: boolean = false;
  showBlockEditor: boolean = false;
  editingBlock: StudyBlock | null = null;
  blockName: string = '';

  // Groups
  showGroupForm: boolean = false;
  managingGroup: PedagogicalGroup | null = null;

  groupName: string = '';
  groupCapacity: number = 30;
  groupBlockId: number = 0;

  // Assignments
  showAssignmentForm: boolean = false;

  assignmentStudentId: number = 0;
  assignmentBlockId: number = 0;
  assignmentGroupId: number = 0;

  // Move Assignment
  movingAssignment: Assignment | null = null;
  newGroupId: number = 0;
  moveError: string = '';
  isMoving: boolean = false;

  // Search Assignments
  searchAssignment: string = '';

  constructor() {
    const token = sessionStorage.getItem('token');

    if (token) {
      try {
        const payload = JSON.parse(
          atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))
        );

        this.role = payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ?? '';

      } catch (error) {
        console.error('Invalid token', error);
      }
    }
  }

  get isCoordinator(): boolean {
    return this.role === 'Coordinator';
  }

  private getHeaders() {
    return {
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${sessionStorage.getItem('token') ?? ''}`
    };
  }

  ngOnInit() {
    this.loadData();
  }

  // ===========================
  // GET - LOAD DATA
  // ===========================

  async loadData() {

    this.loading = true;
    this.errorMessage = '';
    this.membersAvailable = false;
    this.groupCounts = {};

    try {
      const [blocksResponse, groupsResponse] = await Promise.all([
        fetch(`${this.apiUrl}/StudyBlock`, { headers: this.getHeaders() }),
        fetch(`${this.apiUrl}/PedagogicalGroup`, { headers: this.getHeaders() })
      ]);

      if (!blocksResponse.ok || !groupsResponse.ok) {
        throw new Error('Unable to load study blocks or groups');
      }

      this.studyBlocks = await blocksResponse.json();
      this.groups = await groupsResponse.json();

      // Choisir le premier bloc pour l'export si aucun bloc n'est sélectionné.
      if (!this.studyBlocks.some(b => b.id === this.exportBlockId)) {
        this.exportBlockId = this.studyBlocks[0]?.id ?? 0;
        this.exportGroupId = 0;
      }
      if (!this.exportAvailableGroups.some(g => g.id === this.exportGroupId)) {
        this.exportGroupId = 0;
      }

      if (this.isCoordinator) {

        const [assignmentsResponse, studentsResponse] = await Promise.all([
          fetch(`${this.apiUrl}/Assignment`, { headers: this.getHeaders() }),
          fetch(`${this.apiUrl}/Student`, { headers: this.getHeaders() })
        ]);

        this.assignments = assignmentsResponse.ok
          ? await assignmentsResponse.json()
          : [];

        this.students = studentsResponse.ok
          ? await studentsResponse.json()
          : [];

        this.membersAvailable = assignmentsResponse.ok && studentsResponse.ok;

      } else {

        this.assignments = [];
        this.students = [];

        await this.loadGroupCounts();
      }

    } catch (error) {
      console.error(error);
      this.errorMessage = 'Unable to load groups';

    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }

  // ===========================
  // EXPORT CSV / PDF
  // ===========================

  get exportAvailableGroups(): PedagogicalGroup[] {
    return this.groups.filter(g => g.studyBlockId === this.exportBlockId);
  }

  onExportBlockChange() {
    this.exportGroupId = 0;
    this.exportError = '';
  }

  async exportGroups(format: 'csv' | 'pdf') {
    if (!this.isCoordinator || this.exportBlockId === 0 || this.exporting) return;

    this.exporting = true;
    this.exportError = '';

    const route = format === 'csv'
      ? 'Csv/export/groups'
      : 'Csv/export/groups/pdf';

    const params = new URLSearchParams({
      studyBlockId: this.exportBlockId.toString()
    });

    if (this.exportGroupId !== 0) {
      params.set('groupId', this.exportGroupId.toString());
    }

    try {
      const response = await fetch(`${this.apiUrl}/${route}?${params}`, {
        headers: {
          Authorization: `Bearer ${sessionStorage.getItem('token') ?? ''}`
        }
      });

      if (!response.ok) {
        if (response.status === 401) throw new Error('Session expired. Log in again.');
        if (response.status === 403) throw new Error('Only coordinators can export groups.');

        let message = `Export failed (${response.status}).`;
        try {
          const error = await response.json();
          message = error.message ?? message;
        } catch { }
        throw new Error(message);
      }

      const blob = await response.blob();
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      const date = new Date().toISOString().slice(0, 10);

      link.href = url;
      link.download = `groups_block_${this.exportBlockId}_${this.exportGroupId || 'all'}_${date}.${format}`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (error) {
      this.exportError = error instanceof Error ? error.message : 'Export failed.';
    } finally {
      this.exporting = false;
      this.cdr.markForCheck();
    }
  }

  // ===========================
  // GET - GROUP COUNTS (students)
  // ===========================

  async loadGroupCounts() {
    try {
      const response = await fetch(`${this.apiUrl}/PedagogicalGroup/counts`, {
        headers: this.getHeaders()
      });

      if (!response.ok) {
        throw new Error(`Cannot load group counts (${response.status}).`);
      }

      const counts: GroupCount[] = await response.json();
      this.groupCounts = Object.fromEntries(
        counts.map(item => [item.groupId, item.studentCount])
      );
    } catch (error) {
      console.error('Unable to load group counts:', error);
      this.groupCounts = {};
    }

    this.cdr.markForCheck();
  }

  // ===========================
  // INITIAL DISTRIBUTION (coordinator only)
  // ===========================

  get distributionValidInputs(): boolean {
    return this.distributionBlockId > 0 &&
      Number.isInteger(this.distributionSeed) &&
      this.distributionSeed >= 0 &&
      this.distributionSeed <= 2147483647;
  }

  openDistribution() {
    if (!this.isCoordinator) return;

    this.distributionBlockId = this.selectedBlockId || this.studyBlocks[0]?.id || 0;
    this.distributionSeed = 2027;
    this.distributionPreview = null;
    this.distributionError = '';
    this.distributionOpen = true;
    this.cdr.markForCheck();
  }

  closeDistribution() {
    if (this.distributionApplying || this.distributionLoading) return;
    this.distributionOpen = false;
    this.distributionPreview = null;
    this.distributionError = '';
  }

  // Une modification des paramètres annule l'ancienne prévisualisation.
  onDistributionInputChange() {
    this.distributionPreview = null;
    this.distributionError = '';
  }

  private async getDistributionError(response: Response, fallback: string): Promise<string> {
    if (response.status === 401) return 'Session expired. Please sign in again.';
    if (response.status === 403) return 'Only coordinators can generate assignments.';

    const data = await response.json().catch(() => null);
    return typeof data?.message === 'string' ? data.message : `${fallback} (${response.status})`;
  }

  async previewDistribution() {
    if (!this.isCoordinator || !this.distributionValidInputs ||
      this.distributionLoading || this.distributionApplying) return;

    this.distributionLoading = true;
    this.distributionPreview = null;
    this.distributionError = '';

    try {
      const response = await fetch(`${this.apiUrl}/distribution/preview`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({
          studyBlockId: this.distributionBlockId,
          seed: this.distributionSeed
        })
      });

      if (!response.ok) {
        throw new Error(await this.getDistributionError(response, 'Unable to preview distribution'));
      }

      const plan = await response.json() as InitialDistributionPreview;
      if (!plan || !Array.isArray(plan.groups) || !Array.isArray(plan.placements) ||
        plan.placements.length !== plan.toAssign ||
        typeof plan.planHash !== 'string' || !/^[0-9a-fA-F]{64}$/.test(plan.planHash)) {
        throw new Error('Incomplete distribution preview returned by the API. Check the backend PlanHash implementation.');
      }

      this.distributionPreview = plan;
    } catch (error) {
      this.distributionError = error instanceof Error ? error.message : 'Distribution preview failed.';
    } finally {
      this.distributionLoading = false;
      this.cdr.markForCheck();
    }
  }

  async applyDistribution() {
    const plan = this.distributionPreview;

    if (!this.isCoordinator || !plan || plan.toAssign <= 0 ||
      this.distributionLoading || this.distributionApplying) return;

    const confirmed = window.confirm(
      `Confirm ${plan.toAssign} new assignment(s) for ${plan.studyBlockName}?\n` +
      'The database will be updated. Existing assignments will not be moved.'
    );
    if (!confirmed) return;

    this.distributionApplying = true;
    this.distributionError = '';

    try {
      // Le hash est celui de la proposition affichée, jamais un hash recalculé dans Angular.
      const response = await fetch(`${this.apiUrl}/distribution/apply`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify({
          studyBlockId: plan.studyBlockId,
          seed: plan.seed,
          expectedPlanHash: plan.planHash
        })
      });

      if (!response.ok) {
        throw new Error(await this.getDistributionError(response, 'Unable to apply distribution'));
      }

      const result = await response.json() as InitialDistributionApplyResponse;

      this.distributionOpen = false;
      this.distributionPreview = null;
      this.distributionSuccess = `${result.assignedCount} student(s) assigned successfully in ${plan.studyBlockName}.`;
      await this.loadData(); // Recharge les groupes et affectations affichés.
    } catch (error) {
      this.distributionError = error instanceof Error ? error.message : 'Unable to apply distribution.';
    } finally {
      this.distributionApplying = false;
      this.cdr.markForCheck();
    }
  }

  // ===========================
  // STUDY BLOCKS
  // ===========================

  newStudyBlock() {
    if (!this.isCoordinator) return;

    this.editingBlock = null;
    this.blockName = '';
    this.showBlockEditor = true;
  }

  editStudyBlock(block: StudyBlock) {
    if (!this.isCoordinator) return;

    this.editingBlock = { ...block };
    this.blockName = block.name;
    this.showBlockEditor = true;
  }

  async saveStudyBlock() {

    if (!this.isCoordinator) return;
    if (!this.blockName.trim()) return;

    const isEditing = this.editingBlock !== null;

    const block = {
      id: this.editingBlock?.id ?? 0,
      name: this.blockName
    };

    const url = isEditing
      ? `${this.apiUrl}/StudyBlock/${this.editingBlock!.id}`
      : `${this.apiUrl}/StudyBlock`;

    try {
      const response = await fetch(url, {
        method: isEditing ? 'PUT' : 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify(block)
      });

      if (response.ok) {
        this.showBlockEditor = false;
        this.editingBlock = null;
        this.blockName = '';

        await this.loadData();

      } else {
        alert('Unable to save study block');
      }

    } catch (error) {
      console.error(error);
    }
  }

  async deleteStudyBlock(id: number) {

    if (!this.isCoordinator) return;
    if (!confirm('Are you sure you want to delete this study block?')) return;

    try {
      const response = await fetch(`${this.apiUrl}/StudyBlock/${id}`, {
        method: 'DELETE',
        headers: this.getHeaders()
      });

      if (response.ok) {

        if (this.selectedBlockId === id) {
          this.selectedBlockId = 0;
        }

        await this.loadData();

      } else {
        alert('Unable to delete study block. It may still contain groups.');
      }

    } catch (error) {
      console.error(error);
    }
  }

  // ===========================
  // PEDAGOGICAL GROUPS
  // ===========================

  newGroup() {

    if (!this.isCoordinator) return;

    this.groupName = '';
    this.groupCapacity = 30;
    this.groupBlockId = 0;

    this.showGroupForm = true;
  }

  manageGroup(group: PedagogicalGroup) {

    if (!this.isCoordinator) return;

    this.managingGroup = { ...group };

    this.groupName = group.name;
    this.groupCapacity = group.capacity;
    this.groupBlockId = group.studyBlockId;

    // Reset search when opening a group
    this.searchAssignment = '';
  }

  async addGroup() {

    if (!this.isCoordinator) return;

    if (!this.groupName.trim() || this.groupCapacity <= 0 || this.groupBlockId === 0) {
      alert('Complete all fields');
      return;
    }

    const group = {
      name: this.groupName,
      capacity: this.groupCapacity,
      studyBlockId: this.groupBlockId
    };

    try {
      const response = await fetch(`${this.apiUrl}/PedagogicalGroup`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify(group)
      });

      if (response.ok) {
        this.showGroupForm = false;
        await this.loadData();

      } else {
        alert('Unable to create group');
      }

    } catch (error) {
      console.error(error);
    }
  }

  async updateGroup() {

    if (!this.isCoordinator || !this.managingGroup) return;

    const group = {
      id: this.managingGroup.id,
      name: this.groupName,
      capacity: this.groupCapacity,
      studyBlockId: this.groupBlockId
    };

    try {
      const response = await fetch(`${this.apiUrl}/PedagogicalGroup/${group.id}`, {
        method: 'PUT',
        headers: this.getHeaders(),
        body: JSON.stringify(group)
      });

      if (response.ok) {
        this.managingGroup = null;
        await this.loadData();

      } else {
        alert('Unable to update group');
      }

    } catch (error) {
      console.error(error);
    }
  }

  async deleteGroup(id: number) {

    if (!this.isCoordinator) return;
    if (!confirm('Are you sure you want to delete this group?')) return;

    try {
      const response = await fetch(`${this.apiUrl}/PedagogicalGroup/${id}`, {
        method: 'DELETE',
        headers: this.getHeaders()
      });

      if (response.ok) {
        this.managingGroup = null;
        await this.loadData();

      } else {
        alert('Unable to delete group. Check existing assignments.');
      }

    } catch (error) {
      console.error(error);
    }
  }

  // ===========================
  // ASSIGNMENTS
  // ===========================

  newAssignment() {

    if (!this.isCoordinator) return;

    this.assignmentStudentId = 0;
    this.assignmentBlockId = 0;
    this.assignmentGroupId = 0;

    this.showAssignmentForm = true;
  }

  async addAssignment() {

    if (!this.isCoordinator) return;

    const group = this.groups.find(g => g.id === this.assignmentGroupId);

    if (!group || this.assignmentStudentId === 0 || group.studyBlockId !== this.assignmentBlockId) {
      alert('Select a valid student, study block and group');
      return;
    }

    const assignment = {
      studentId: this.assignmentStudentId,
      groupId: this.assignmentGroupId
    };

    try {
      const response = await fetch(`${this.apiUrl}/Assignment`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify(assignment)
      });

      if (response.ok) {
        this.showAssignmentForm = false;
        await this.loadData();

      } else {
        alert('Unable to assign student');
      }

    } catch (error) {
      console.error(error);
    }
  }

  // ===========================
  // MOVE STUDENT
  // ===========================

  moveStudent(assignment: Assignment) {

    if (!this.isCoordinator) return;

    this.movingAssignment = { ...assignment };
    this.newGroupId = 0;
    this.moveError = '';
    this.isMoving = false;

    this.managingGroup = null;
  }

  async updateAssignment() {

    if (!this.isCoordinator || !this.movingAssignment || this.newGroupId === 0 || this.isMoving) return;

    const assignment = {
      studentId: this.movingAssignment.studentId,
      groupId: this.newGroupId
    };

    this.isMoving = true;
    this.moveError = '';

    try {
      const response = await fetch(`${this.apiUrl}/Assignment/${this.movingAssignment.id}`, {
        method: 'PUT',
        headers: this.getHeaders(),
        body: JSON.stringify(assignment)
      });

      if (response.ok) {
        this.movingAssignment = null;
        await this.loadData();
      } else {
        const data = await response.json().catch(() => ({}));
        this.moveError = typeof data?.message === 'string'
          ? data.message
          : `Unable to move student (HTTP ${response.status}).`;
      }

    } catch (error) {
      console.error(error);
      this.moveError = 'Unable to reach the API. Check that the backend is running.';
    } finally {
      this.isMoving = false;
      this.cdr.markForCheck();
    }
  }

  // ===========================
  // DELETE ASSIGNMENT
  // ===========================

  async deleteAssignment(id: number) {

    if (!this.isCoordinator) return;
    if (!confirm('Remove this student from the group?')) return;

    try {
      const response = await fetch(`${this.apiUrl}/Assignment/${id}`, {
        method: 'DELETE',
        headers: this.getHeaders()
      });

      if (response.ok) {
        await this.loadData();

      } else {
        alert('Unable to remove assignment');
      }

    } catch (error) {
      console.error(error);
    }
  }

  // ===========================
  // SEARCH ASSIGNMENTS
  // ===========================

  getFilteredGroupAssignments(groupId: number): Assignment[] {

    const search = this.searchAssignment.trim().toLowerCase();

    if (search === '') {
      return this.getGroupAssignments(groupId);
    }

    return this.getGroupAssignments(groupId).filter(assignment =>
      this.getStudentName(assignment.studentId).toLowerCase().includes(search) ||
      this.getStudentNumber(assignment.studentId).toLowerCase().includes(search)
    );
  }

  // ===========================
  // FILTERS
  // ===========================

  get filteredGroups(): PedagogicalGroup[] {

    if (this.selectedBlockId === 0) {
      return this.groups;
    }

    return this.groups.filter(g => g.studyBlockId === this.selectedBlockId);
  }

  get availableGroups(): PedagogicalGroup[] {
    return this.groups.filter(g => g.studyBlockId === this.assignmentBlockId);
  }

  get moveAvailableGroups(): PedagogicalGroup[] {

    if (!this.movingAssignment) return [];

    return this.groups.filter(g =>
      g.studyBlockId === this.movingAssignment!.studyBlockId &&
      g.id !== this.movingAssignment!.groupId
    );
  }

  // ===========================
  // HELPERS
  // ===========================

  getBlockName(id: number): string {
    return this.studyBlocks.find(b => b.id === id)?.name ?? 'Unknown block';
  }

  getGroupName(id: number): string {
    return this.groups.find(g => g.id === id)?.name ?? 'Unknown group';
  }

  getGroupAssignments(groupId: number): Assignment[] {
    return this.assignments.filter(a => a.groupId === groupId);
  }

  getStudentName(studentId: number): string {

    const student = this.students.find(s => s.id === studentId);

    return student
      ? `${student.firstName} ${student.lastName}`
      : 'Unknown student';
  }

  getStudentNumber(studentId: number): string {
    return this.students.find(s => s.id === studentId)?.studentNumber ?? '';
  }

  isGroupFull(group: PedagogicalGroup): boolean {
    return this.getGroupAssignments(group.id).length >= group.capacity;
  }
}
