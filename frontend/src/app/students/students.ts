import { API_URL } from '../config/api';
import { Component, OnInit, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

interface Student {
  id: number;
  studentNumber: string;
  firstName: string;
  lastName: string;
  email: string;
}

interface VirtualCategory {
  id: number;
  name: string;
  description: string | null;
}

interface StudentVirtualCategory {
  id: number;
  studentId: number;
  virtualCategoryId: number;
}

@Component({
  selector: 'app-students',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './students.html',
  styleUrl: './students.css'
})
export class Students implements OnInit {
  private cdr = inject(ChangeDetectorRef);

  private readonly apiBase = API_URL;
  private readonly studentsUrl = `${this.apiBase}/Student`;
  private readonly categoriesUrl = `${this.apiBase}/VirtualCategory`;
  private readonly linksUrl = `${this.apiBase}/StudentVirtualCategory`;

  students: Student[] = [];
  filteredStudents: Student[] = [];
  categories: VirtualCategory[] = [];
  studentCategories: StudentVirtualCategory[] = [];

  studentNumber = '';
  firstName = '';
  lastName = '';
  email = '';

  showAddForm = false;
  editingStudent: Student | null = null;

  searchStudentName = '';
  selectedCategoryFilter: number | null = null;

  currentPage = 1;
  pageSize = 5;

  showCategoryManager = false;
  newCategoryName = '';
  newCategoryDescription = '';
  editingCategory: VirtualCategory | null = null;

  categoryStudent: Student | null = null;
  selectedCategoryIds: number[] = [];

  busy = false;
  errorMessage = '';
  successMessage = '';

  ngOnInit(): void {
    void this.loadData();
  }

  private getHeaders(): HeadersInit {
    return {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${sessionStorage.getItem('token') ?? ''}`
    };
  }

  // Centralise les réponses d'erreur de l'API (400, 401, 403, etc.).
  private async apiRequest<T>(url: string, method = 'GET', body?: object): Promise<T> {
    const response = await fetch(url, {
      method,
      headers: this.getHeaders(),
      ...(body !== undefined ? { body: JSON.stringify(body) } : {})
    });

    if (!response.ok) {
      let message = `Request failed (${response.status}).`;
      try {
        const error = await response.json();
        if (typeof error.message === 'string') {
          message = error.message;
        } else if (typeof error.title === 'string') {
          message = error.title;
        }
      } catch {
        // L'API peut renvoyer une réponse vide ou du texte.
      }
      throw new Error(message);
    }

    if (response.status === 204) {
      return undefined as T;
    }

    return (await response.json()) as T;
  }

  private showError(error: unknown): void {
    this.successMessage = '';
    this.errorMessage = error instanceof Error ? error.message : 'An unexpected error occurred.';
    this.cdr.markForCheck();
  }

  private showSuccess(message: string): void {
    this.errorMessage = '';
    this.successMessage = message;
    this.cdr.markForCheck();
  }

  // Charge les étudiants, les catégories et leurs associations.
  async loadData(): Promise<void> {
    try {
      const [students, categories, studentCategories] = await Promise.all([
        this.apiRequest<Student[]>(this.studentsUrl),
        this.apiRequest<VirtualCategory[]>(this.categoriesUrl),
        this.apiRequest<StudentVirtualCategory[]>(this.linksUrl)
      ]);

      this.students = students;
      this.categories = categories.sort((a, b) => a.name.localeCompare(b.name, 'fr'));
      this.studentCategories = studentCategories;
      this.findUser();
    } catch (error) {
      this.showError(error);
    } finally {
      this.cdr.markForCheck();
    }
  }

  // Recherche par nom, matricule, e-mail et catégorie virtuelle.
  findUser(): void {
    const search = this.searchStudentName.trim().toLowerCase();

    this.filteredStudents = this.students.filter(student => {
      const matchesSearch = !search || [
        student.firstName,
        student.lastName,
        `${student.firstName} ${student.lastName}`,
        student.studentNumber,
        student.email
      ].some(value => value.toLowerCase().includes(search));

      const matchesCategory = this.selectedCategoryFilter === null ||
        this.studentCategories.some(link =>
          link.studentId === student.id &&
          link.virtualCategoryId === this.selectedCategoryFilter
        );

      return matchesSearch && matchesCategory;
    });

    this.currentPage = 1;
    this.cdr.markForCheck();
  }

  get paginatedStudents(): Student[] {
    const start = (this.currentPage - 1) * this.pageSize;
    return this.filteredStudents.slice(start, start + this.pageSize);
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.filteredStudents.length / this.pageSize));
  }

  nextPage(): void {
    if (this.currentPage < this.totalPages) this.currentPage++;
  }

  previousPage(): void {
    if (this.currentPage > 1) this.currentPage--;
  }

  // Badges affichés sous chaque étudiant.
  categoriesFor(studentId: number): VirtualCategory[] {
    const ids = new Set(
      this.studentCategories
        .filter(link => link.studentId === studentId)
        .map(link => link.virtualCategoryId)
    );
    return this.categories.filter(category => ids.has(category.id));
  }

  categoryStudentCount(categoryId: number): number {
    return this.studentCategories.filter(link => link.virtualCategoryId === categoryId).length;
  }

  // =================== STUDENTS ===================

  async addStudent(): Promise<void> {
    if (this.busy) return;
    this.busy = true;
    try {
      await this.apiRequest<Student>(this.studentsUrl, 'POST', {
        studentNumber: this.studentNumber.trim(),
        firstName: this.firstName.trim(),
        lastName: this.lastName.trim(),
        email: this.email.trim()
      });

      this.studentNumber = '';
      this.firstName = '';
      this.lastName = '';
      this.email = '';
      this.showAddForm = false;
      await this.loadData();
      this.showSuccess('Student added. You can now assign virtual labels.');
    } catch (error) {
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  editStudent(student: Student): void {
    this.editingStudent = { ...student };
  }

  async updateStudent(): Promise<void> {
    if (!this.editingStudent || this.busy) return;
    this.busy = true;
    try {
      const student = this.editingStudent;
      await this.apiRequest<void>(`${this.studentsUrl}/${student.id}`, 'PUT', student);
      this.editingStudent = null;
      await this.loadData();
      this.showSuccess('Student updated.');
    } catch (error) {
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  async deleteStudent(id: number): Promise<void> {
    if (this.busy || !confirm('Are you sure you want to delete this student?')) return;
    this.busy = true;
    try {
      await this.apiRequest<void>(`${this.studentsUrl}/${id}`, 'DELETE');
      await this.loadData();
      this.showSuccess('Student deleted.');
    } catch (error) {
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  // =================== LABEL CATALOGUE ===================

  async createCategory(): Promise<void> {
    if (this.busy || !this.newCategoryName.trim()) return;
    this.busy = true;
    try {
      await this.apiRequest<VirtualCategory>(this.categoriesUrl, 'POST', {
        name: this.newCategoryName.trim(),
        description: this.newCategoryDescription.trim() || null
      });
      this.newCategoryName = '';
      this.newCategoryDescription = '';
      await this.loadData();
      this.showSuccess('Virtual label created.');
    } catch (error) {
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  editCategory(category: VirtualCategory): void {
    this.editingCategory = { ...category };
  }

  async updateCategory(): Promise<void> {
    if (this.busy || !this.editingCategory || !this.editingCategory.name.trim()) return;
    this.busy = true;
    try {
      const category = this.editingCategory;
      await this.apiRequest<void>(`${this.categoriesUrl}/${category.id}`, 'PUT', {
        name: category.name.trim(),
        description: category.description?.trim() || null
      });
      this.editingCategory = null;
      await this.loadData();
      this.showSuccess('Virtual label updated.');
    } catch (error) {
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  async deleteCategory(category: VirtualCategory): Promise<void> {
    if (this.busy || !confirm(`Delete the label "${category.name}"?`)) return;
    this.busy = true;
    try {
      await this.apiRequest<void>(`${this.categoriesUrl}/${category.id}`, 'DELETE');
      if (this.selectedCategoryFilter === category.id) {
        this.selectedCategoryFilter = null;
      }
      await this.loadData();
      this.showSuccess('Virtual label deleted.');
    } catch (error) {
      // Le backend interdit de supprimer un label encore attribué.
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  // =================== STUDENT LABELS ===================

  openStudentCategories(student: Student): void {
    this.categoryStudent = student;
    this.selectedCategoryIds = this.studentCategories
      .filter(link => link.studentId === student.id)
      .map(link => link.virtualCategoryId);
  }

  isCategorySelected(categoryId: number): boolean {
    return this.selectedCategoryIds.includes(categoryId);
  }

  toggleCategorySelection(categoryId: number, checked: boolean): void {
    if (checked && !this.selectedCategoryIds.includes(categoryId)) {
      this.selectedCategoryIds = [...this.selectedCategoryIds, categoryId];
    } else if (!checked) {
      this.selectedCategoryIds = this.selectedCategoryIds.filter(id => id !== categoryId);
    }
  }

  async saveStudentCategories(): Promise<void> {
    if (!this.categoryStudent || this.busy) return;
    this.busy = true;
    const studentId = this.categoryStudent.id;

    try {
      const existing = this.studentCategories.filter(link => link.studentId === studentId);
      const toRemove = existing.filter(link =>
        !this.selectedCategoryIds.includes(link.virtualCategoryId)
      );
      const toAdd = this.selectedCategoryIds.filter(categoryId =>
        !existing.some(link => link.virtualCategoryId === categoryId)
      );

      // On réutilise les endpoints backend existants, sans migration.
      for (const link of toRemove) {
        await this.apiRequest<void>(`${this.linksUrl}/${link.id}`, 'DELETE');
      }
      for (const categoryId of toAdd) {
        await this.apiRequest<StudentVirtualCategory>(this.linksUrl, 'POST', {
          studentId,
          virtualCategoryId: categoryId
        });
      }

      this.categoryStudent = null;
      await this.loadData();
      this.showSuccess('Student virtual labels saved.');
    } catch (error) {
      // Recharge l'état réel si une des requêtes a échoué.
      await this.loadData();
      this.showError(error);
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }
}
