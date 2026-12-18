import { API_URL } from '../config/api';
import { Component, OnInit, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

interface StudyBlock {
  id: number;
  name: string;
}

interface Activity {
  id: number;
  name: string;
  studyBlockId: number;
}

interface StudentActivity {
  id: number;
  studentId: number;
  activityId: number;
}

@Component({
  selector: 'app-my-courses',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './my-courses.html',
  styleUrl: './my-courses.css'
})
export class MyCourses implements OnInit {

  private cdr = inject(ChangeDetectorRef);
  private apiUrl = API_URL;

  studyBlocks: StudyBlock[] = [];
  activities: Activity[] = [];
  studentActivities: StudentActivity[] = [];

  studentId: number = 0;
  role: string = '';

  // Add Course
  showAddForm: boolean = false;
  selectedBlockId: number = 0;
  selectedActivityId: number = 0;

  // Search
  searchCourse: string = '';

  loading: boolean = true;
  saving: boolean = false;
  errorMessage: string = '';

  constructor() {

    const token = sessionStorage.getItem('token');

    if (token) {
      try {
        const payload = JSON.parse(
          atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))
        );

        this.studentId = Number(payload['studentId'] ?? 0);

        this.role = payload[
          'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'
        ] ?? '';

      } catch (error) {
        console.error('Invalid token:', error);
      }
    }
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
    this.loadCourses();
  }

  // GET - Charger les cours
  async loadCourses() {

    if (!this.isStudent || this.studentId <= 0) {
      this.errorMessage = 'No student is associated with this account.';
      this.loading = false;
      this.cdr.markForCheck();
      return;
    }

    this.loading = true;
    this.errorMessage = '';

    try {

      const [blocksResponse, activitiesResponse, enrollmentsResponse] =
        await Promise.all([
          fetch(`${this.apiUrl}/StudyBlock`, {
            headers: this.getHeaders()
          }),

          fetch(`${this.apiUrl}/Activity`, {
            headers: this.getHeaders()
          }),

          fetch(`${this.apiUrl}/StudentActivity/student/${this.studentId}`, {
            headers: this.getHeaders()
          })
        ]);

      if (!blocksResponse.ok ||
        !activitiesResponse.ok ||
        !enrollmentsResponse.ok) {

        throw new Error('Unable to load courses');
      }

      this.studyBlocks = await blocksResponse.json();
      this.activities = await activitiesResponse.json();
      this.studentActivities = await enrollmentsResponse.json();

    } catch (error) {
      console.error('Error:', error);

      this.errorMessage =
        'Unable to load courses. Check your connection or permissions.';

    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }

  // Ouvrir le formulaire
  openAddForm() {

    if (!this.isStudent) return;

    this.selectedBlockId = 0;
    this.selectedActivityId = 0;

    this.showAddForm = true;
  }

  // POST - Inscrire l'étudiant à un cours
  async addCourse() {

    if (!this.isStudent || this.saving) return;

    if (this.selectedBlockId === 0 || this.selectedActivityId === 0) {
      alert('Select a study block and a course');
      return;
    }

    const activity = this.activities.find(
      a => a.id === this.selectedActivityId
    );

    if (!activity || activity.studyBlockId !== this.selectedBlockId) {
      alert('Invalid course');
      return;
    }

    const alreadyEnrolled = this.studentActivities.some(
      a => a.activityId === this.selectedActivityId
    );

    if (alreadyEnrolled) {
      alert('You are already enrolled in this course');
      return;
    }

    const studentActivity = {
      studentId: this.studentId,
      activityId: this.selectedActivityId
    };

    this.saving = true;
    this.cdr.markForCheck();

    try {

      const response = await fetch(`${this.apiUrl}/StudentActivity`, {
        method: 'POST',
        headers: this.getHeaders(),
        body: JSON.stringify(studentActivity)
      });

      if (response.ok) {

        this.showAddForm = false;

        this.selectedBlockId = 0;
        this.selectedActivityId = 0;

        await this.loadCourses();

      } else {

        const error = await response.json().catch(() => null);

        alert(error?.message ?? 'Unable to enroll in this course');
      }

    } catch (error) {
      console.error('Error:', error);
      alert('Connection error');

    } finally {
      this.saving = false;
      this.cdr.markForCheck();
    }
  }

  // DELETE - Supprimer une inscription
  async deleteCourse(id: number) {

    if (!this.isStudent) return;

    if (!confirm('Are you sure you want to remove this course?')) {
      return;
    }

    try {

      const response = await fetch(
        `${this.apiUrl}/StudentActivity/${id}`,
        {
          method: 'DELETE',
          headers: this.getHeaders()
        }
      );

      if (response.ok) {

        await this.loadCourses();

      } else {
        alert('Unable to remove this course');
      }

    } catch (error) {
      console.error('Error:', error);
    }
  }

  // Cours disponibles dans le bloc sélectionné
  get availableActivities(): Activity[] {

    return this.activities.filter(activity =>

      activity.studyBlockId === this.selectedBlockId &&

      !this.studentActivities.some(
        studentActivity => studentActivity.activityId === activity.id
      )

    ).sort((a, b) => a.name.localeCompare(b.name));
  }

  // Recherche dans les cours inscrits
  get filteredStudentActivities(): StudentActivity[] {

    const search = this.searchCourse.trim().toLowerCase();

    if (search === '') {
      return this.studentActivities;
    }

    return this.studentActivities.filter(enrollment => {

      const activityName = this.getActivityName(enrollment.activityId)
        .toLowerCase();

      const blockName = this.getBlockName(enrollment.activityId)
        .toLowerCase();

      return activityName.includes(search) || blockName.includes(search);
    });
  }

  // Récupérer le nom d'un cours
  getActivityName(activityId: number): string {

    const activity = this.activities.find(
      a => a.id === activityId
    );

    return activity?.name ?? 'Unknown course';
  }

  // Récupérer le bloc d'un cours
  getBlockName(activityId: number): string {

    const activity = this.activities.find(
      a => a.id === activityId
    );

    if (!activity) return 'Unknown block';

    const block = this.studyBlocks.find(
      b => b.id === activity.studyBlockId
    );

    return block?.name ?? 'Unknown block';
  }
}
