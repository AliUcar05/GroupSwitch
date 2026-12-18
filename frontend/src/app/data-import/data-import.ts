import { API_URL } from '../config/api';
import { Component, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-data-import',
  imports: [FormsModule],
  templateUrl: './data-import.html',
  styleUrl: './data-import.css'
})
export class DataImport {

  private cdr = inject(ChangeDetectorRef);

  apiUrl = `${API_URL}/Csv`;

  // Liste des imports disponibles
  imports = [
    {
      key: 'students',
      title: 'Import Students',
      description: 'Import students into the application.',
      endpoint: 'import/students',
      headers: 'StudentNumber;FirstName;LastName;Email',
      example: 'StudentNumber;FirstName;LastName;Email\n1001;Alice;Dupont;alice@example.com'
    },
    {
      key: 'users',
      title: 'Import User Accounts',
      description: 'Create student login accounts with the configured default password. Import Students first.',
      endpoint: 'import/users',
      headers: 'StudentNumber;Username',
      example: 'StudentNumber;Username\n1001;alice\n1002;bob'
    },
    {
      key: 'groups',
      title: 'Import Groups',
      description: 'Import pedagogical groups.',
      endpoint: 'import/groups',
      headers: 'StudyBlock;Group;Capacity',
      example: 'StudyBlock;Group;Capacity\nIODA B1;IODA B1 - G1;30'
    },
    {
      key: 'activities',
      title: 'Import Activities',
      description: 'Import courses.',
      endpoint: 'import/activities',
      headers: 'StudyBlock;Activity',
      example: 'StudyBlock;Activity\nIODA B1;Comptabilité générale'
    },
    {
      key: 'assignments',
      title: 'Import Assignments',
      description: 'Assign students to groups.',
      endpoint: 'import/assignments',
      headers: 'StudentNumber;StudyBlock;Group',
      example: 'StudentNumber;StudyBlock;Group\n1001;IODA B1;IODA B1 - G1'
    },
    {
      key: 'studentActivities',
      title: 'Import Student Courses',
      description: 'Import courses followed by students.',
      endpoint: 'import/student-activities',
      headers: 'StudentNumber;StudyBlock;Activity',
      example: 'StudentNumber;StudyBlock;Activity\n1001;IODA B1;Comptabilité générale'
    }
  ];

  // Fichiers sélectionnés
  files: Record<string, File | null> = {};

  loadingType: string | null = null;

  // Popup
  showPopup = false;
  popupMode: 'format' | 'result' = 'result';

  popupTitle = '';
  popupMessage = '';
  popupSuccess = false;

  popupImportedCount = 0;
  popupErrors: { line: number; message: string }[] = [];

  selectedImport: (typeof this.imports)[number] | null = null;


  // 1. Sélectionner un fichier CSV
  onFileSelected(event: Event, type: string) {

    const input = event.target as HTMLInputElement;

    const file = input.files?.[0] ?? null;

    if (file && (!file.name.toLowerCase().endsWith('.csv') || file.size > 2 * 1024 * 1024)) {
      input.value = '';
      this.files[type] = null;
      this.popupMode = 'result';
      this.popupTitle = 'Invalid File';
      this.popupMessage = 'Choose a .csv file of 2 MB maximum.';
      this.popupSuccess = false;
      this.popupImportedCount = 0;
      this.popupErrors = [];
      this.showPopup = true;
      return;
    }

    this.files[type] = file;
  }


  // 2. Envoyer le fichier au backend
  async importCsv(type: string) {

    const config = this.imports.find(i => i.key === type);
    const file = this.files[type];

    if (!config?.endpoint || !file) {
      return;
    }

    this.loadingType = type;

    try {

      // Préparer le fichier
      const formData = new FormData();
      formData.append('file', file);

      // Envoyer le fichier
      const response = await fetch(
        `${this.apiUrl}/${config.endpoint}`,
        {
          method: 'POST',
          headers: {
            Authorization: `Bearer ${sessionStorage.getItem('token') ?? ''}`
          },
          body: formData
        }
      );

      // Récupérer la réponse
      const text = await response.text();

      let result: any = {};

      try {
        result = text ? JSON.parse(text) : {};
      } catch {
        result = { message: text };
      }

      if (!response.ok) {

        if (response.status === 401) {
          throw new Error('Session expired. Please log in again.');
        }

        if (response.status === 403) {
          throw new Error('Only coordinators can import CSV files.');
        }

        throw new Error(result.message ?? 'Import failed.');
      }

      // Afficher le résultat
      this.popupMode = 'result';
      this.popupSuccess = true;

      this.popupImportedCount = result.importedCount ?? 0;
      this.popupErrors = result.errors ?? [];

      this.popupTitle = this.popupErrors.length > 0
        ? 'Import Completed With Errors'
        : 'Import Completed';

      this.popupMessage = this.popupErrors.length > 0
        ? 'Some rows could not be imported.'
        : 'CSV file imported successfully.';

    } catch (error) {

      this.popupMode = 'result';
      this.popupTitle = 'Import Failed';
      this.popupSuccess = false;

      this.popupMessage = error instanceof Error
        ? error.message
        : 'An error occurred.';

      this.popupImportedCount = 0;
      this.popupErrors = [];

    } finally {

      this.loadingType = null;
      this.showPopup = true;

      this.cdr.markForCheck();
    }
  }


  // 3. Ouvrir le popup du format CSV
  showFormat(item: (typeof this.imports)[number]) {

    this.selectedImport = item;

    this.popupMode = 'format';
    this.popupTitle = item.title + ' - CSV Format';

    this.showPopup = true;
  }


  // 4. Télécharger un exemple CSV
  downloadExample() {

    if (!this.selectedImport) return;

    const content = '\uFEFF' + this.selectedImport.example;

    const blob = new Blob(
      [content],
      { type: 'text/csv;charset=utf-8' }
    );

    const url = URL.createObjectURL(blob);

    const link = document.createElement('a');

    link.href = url;
    link.download = this.selectedImport.key + '_example.csv';

    link.click();

    URL.revokeObjectURL(url);
  }


  // 5. Fermer le popup
  closePopup() {
    this.showPopup = false;
  }
}
