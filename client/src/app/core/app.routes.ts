import { signedIn, editorOnly } from './auth.service';
import { LoginComponent } from '../features/login/login.component';
import { Routes } from '@angular/router';
import { LessonsPageComponent } from '../features/lessons/lessons-page/lessons-page.component';
import { LessonFormComponent } from '../features/lessons/lesson-form/lesson-form.component';
import { StatisticsPageComponent } from '../features/statistics/statistics-page/statistics-page.component';
import { ImportPageComponent } from '../features/import/import-page/import-page.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: '', redirectTo: 'lessons', pathMatch: 'full' },
  { path: 'lessons', component: LessonsPageComponent, canActivate: [signedIn] },
  { path: 'lessons/new', component: LessonFormComponent, canActivate: [editorOnly] },
  { path: 'lessons/:id/edit', component: LessonFormComponent, canActivate: [editorOnly] },
  { path: 'statistics', component: StatisticsPageComponent, canActivate: [signedIn] },
  { path: 'import', component: ImportPageComponent, canActivate: [editorOnly] },
  { path: '**', redirectTo: 'lessons' }
];
