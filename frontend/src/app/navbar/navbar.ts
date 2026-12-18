import { Component, OnInit, OnDestroy, ChangeDetectorRef, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { NotificationsClient } from '../notifications-client';

@Component({
  selector: 'app-navbar',
  standalone: true,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './navbar.html',
  styleUrl: './navbar.css'
})
export class Navbar implements OnInit, OnDestroy {

  private router = inject(Router);
  private cdr = inject(ChangeDetectorRef);

  notificationsClient = inject(NotificationsClient);

  username: string = '';
  role: string = '';

  constructor() {
    const token = sessionStorage.getItem('token');

    if (token) {
      try {
        const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
        const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
        const payload = JSON.parse(new TextDecoder().decode(bytes));

        this.username = payload['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'] ?? '';

        this.role = payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ?? '';

      } catch (error) {
        console.error('Token invalide', error);
      }
    }
  }

  ngOnInit() {
    window.addEventListener(
      'groupswitch-notifications-updated',
      this.updateNotifications
    );

    this.notificationsClient.start();
  }

  ngOnDestroy() {
    window.removeEventListener(
      'groupswitch-notifications-updated',
      this.updateNotifications
    );
  }

  private updateNotifications = () => {
    this.cdr.markForCheck();
  };

  get isCoordinator(): boolean {
    return this.role === 'Coordinator';
  }

  get isStudent(): boolean {
    return this.role === 'Student';
  }

  async logout() {
    try {
      await this.notificationsClient.stop();
    } finally {
      sessionStorage.removeItem('token');
      await this.router.navigate(['/login']);
    }
  }
}
