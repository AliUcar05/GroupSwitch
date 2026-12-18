import {
  Component,
  OnInit,
  OnDestroy,
  ChangeDetectorRef,
  inject
} from '@angular/core';

import { DatePipe } from '@angular/common';
import { NotificationsClient } from '../notifications-client';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [DatePipe],
  templateUrl: './notifications.html',
  styleUrl: './notifications.css'
})
export class Notifications implements OnInit, OnDestroy {

  notificationsClient = inject(NotificationsClient);
  private cdr = inject(ChangeDetectorRef);

  private refresh = () => {
    this.cdr.markForCheck();
  };

  ngOnInit() {
    window.addEventListener(
      'groupswitch-notifications-updated',
      this.refresh
    );

    this.notificationsClient.start();
  }

  ngOnDestroy() {
    window.removeEventListener(
      'groupswitch-notifications-updated',
      this.refresh
    );
  }

  async markAsRead(id: number) {
    await this.notificationsClient.markAsRead(id);
  }

  async reconnect() {
    await this.notificationsClient.start();
  }
}
