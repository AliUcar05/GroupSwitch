import { Routes } from '@angular/router';
import { Login } from './login/login';
import { Home } from './home/home';
import { ChangeRequests } from './change-requests/change-requests';
import { Groups } from './groups/groups';
import { Hyperplanning } from './hyperplanning/hyperplanning';
import { Students } from './students/students';
import { coordinatorGuard } from './guards/coordinator-guard';
import { MyCourses } from './my-courses/my-courses';
import { Notifications } from './notifications/notifications';
import { DataImport } from './data-import/data-import';
import { ChangePassword } from './change-password/change-password';

export const routes: Routes = [
  { path: '', redirectTo: 'login', pathMatch: 'full' },
  { path: 'login', component: Login },
  { path: 'home', component: Home },
  { path: 'change-requests', component: ChangeRequests },
  { path: 'groups', component: Groups },
  { path: 'hyperplanning', component: Hyperplanning },
  { path: 'students', component: Students, canActivate: [coordinatorGuard] },
  { path: 'my-courses', component: MyCourses },
  { path: 'notifications', component: Notifications },
  { path: 'data-import', component: DataImport, canActivate: [coordinatorGuard] },
  { path: 'change-password', component: ChangePassword }
];
