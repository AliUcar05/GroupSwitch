import { API_URL } from '../config/api';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

@Component({
  selector: 'app-change-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './change-password.html',
  styleUrl: './change-password.css'
})
export class ChangePassword {
  private cdr = inject(ChangeDetectorRef);
  private router = inject(Router);

  currentPassword = '';
  newPassword = '';
  confirmPassword = '';
  showPasswords = false;
  loading = false;
  success = false;
  message = '';

  async save() {
    this.message = '';
    this.success = false;
    const token = sessionStorage.getItem('token');
    if (!token) {
      await this.router.navigate(['/login']);
      return;
    }
    if (this.newPassword.length < 8 || this.newPassword.length > 128) {
      this.message = 'Your new password must contain between 8 and 128 characters.';
      return;
    }
    if (this.newPassword !== this.confirmPassword) {
      this.message = 'Passwords do not match.';
      return;
    }

    this.loading = true;
    try {
      const response = await fetch(`${API_URL}/Auth/change-password`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify({
          currentPassword: this.currentPassword,
          newPassword: this.newPassword
        })
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) {
        this.message = data.message ?? 'Unable to change password.';
        if (response.status === 401) {
          sessionStorage.removeItem('token');
          await this.router.navigate(['/login']);
        }
        return;
      }
      this.currentPassword = '';
      this.newPassword = '';
      this.confirmPassword = '';
      this.success = true;
      this.message = 'Password changed successfully.';
    } catch {
      this.message = 'Cannot reach the API.';
    } finally {
      this.loading = false;
      this.cdr.markForCheck();
    }
  }
}
