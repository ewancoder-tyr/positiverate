import { Routes } from '@angular/router';
import { ChecklistPage } from './pages/checklist.page';
import { HomePage } from './pages/home.page';

// A checklist's address, with or without one of its lists, is what other sites link to: keep it working.
export const routes: Routes = [
  { path: '', component: HomePage, title: 'Checklists' },
  { path: ':aircraft/:checklist', component: ChecklistPage },
  { path: ':aircraft/:checklist/:list', component: ChecklistPage },
  { path: '**', redirectTo: '' },
];
