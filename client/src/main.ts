import { authInterceptor } from './app/core/auth.service';
import { provideZonelessChangeDetection } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { AppComponent } from './app/layout/app/app.component';
import { routes } from './app/core/app.routes';

bootstrapApplication(AppComponent, {
  providers: [provideZonelessChangeDetection(), provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor]))]
}).catch(console.error);
