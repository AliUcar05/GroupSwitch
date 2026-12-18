import { API_ORIGIN } from './config/api';
import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';

export interface AppNotification {
  id: number;
  title: string;
  message: string;
  changeRequestId: number;
  studyBlockId: number;
  createdAt: string;
  isRead: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class NotificationsClient {

  private apiUrl = API_ORIGIN;
  private connection: signalR.HubConnection | null = null;

  notifications: AppNotification[] = [];
  connected: boolean = false;

  get unreadCount(): number {
    return this.notifications.filter(n => !n.isRead).length;
  }

  private getHeaders() {
    return {
      'Authorization': `Bearer ${sessionStorage.getItem('token') ?? ''}`
    };
  }

  async start() {

    if (!sessionStorage.getItem('token')) return;

    if (!this.connection) {
      this.connection = new signalR.HubConnectionBuilder()
        .withUrl(`${this.apiUrl}/hubs/notifications`, {
          accessTokenFactory: () => sessionStorage.getItem('token') ?? ''
        })
        .withAutomaticReconnect()
        .build();

      this.connection.on('NotificationReceived', async () => {
        await this.loadNotifications();

        window.dispatchEvent(
          new Event('groupswitch-requests-updated')
        );
      });

      this.connection.onreconnecting(() => {
        this.connected = false;
        this.updateView();
      });

      this.connection.onreconnected(async () => {
        this.connected = true;
        await this.loadNotifications();

        window.dispatchEvent(
          new Event('groupswitch-requests-updated')
        );
      });

      this.connection.onclose(() => {
        this.connected = false;
        this.updateView();
      });
    }

    await this.loadNotifications();

    if (this.connection.state === signalR.HubConnectionState.Disconnected) {
      try {
        await this.connection.start();
        this.connected = true;
        this.updateView();
      } catch (error) {
        console.error('SignalR connection failed:', error);
        this.connected = false;
        this.updateView();
      }
    }
  }

  async loadNotifications() {
    try {
      const response = await fetch(`${this.apiUrl}/api/Notifications`, {
        headers: this.getHeaders()
      });

      if (response.ok) {
        this.notifications = await response.json();
        this.updateView();
      }

    } catch (error) {
      console.error('Unable to load notifications:', error);
    }
  }

  async markAsRead(id: number) {
    const response = await fetch(
      `${this.apiUrl}/api/Notifications/${id}/read`,
      {
        method: 'PUT',
        headers: this.getHeaders()
      }
    );

    if (response.ok) {
      await this.loadNotifications();
    }
  }

  async stop() {
    if (this.connection) {
      await this.connection.stop();
      this.connection = null;
    }

    this.notifications = [];
    this.connected = false;
    this.updateView();
  }

  private updateView() {
    window.dispatchEvent(
      new Event('groupswitch-notifications-updated')
    );
  }
}
