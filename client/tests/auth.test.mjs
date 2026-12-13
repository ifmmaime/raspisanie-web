import '@angular/compiler';
import { createEnvironmentInjector, runInInjectionContext } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpRequest, HttpResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { firstValueFrom, of, Subject, throwError } from 'rxjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { AuthService, authInterceptor, editorOnly, signedIn } from '../dist/auth-tests/auth.service.js';

function setup(role = 'student') {
  const navigations = [];
  let loginCount = 0;
  const http = {
    post(url, body) {
      assert.equal(url, '/api/auth/login');
      assert.deepEqual(body, { login: role, password: 'test-password' });
      loginCount++;
      return of({ token: 'token-' + loginCount, login: role, role });
    }
  };
  const router = {
    navigate: (...args) => { navigations.push(args); return Promise.resolve(true); },
    createUrlTree: ([path]) => path
  };
  const injector = createEnvironmentInjector([
    { provide: HttpClient, useValue: http }, { provide: Router, useValue: router },
    { provide: AuthService, useFactory: () => new AuthService() }
  ]);
  const auth = injector.get(AuthService);
  const within = fn => runInInjectionContext(injector, fn);
  async function header(url) {
    let authorization;
    await firstValueFrom(within(() => authInterceptor(new HttpRequest('GET', url), request => {
      authorization = request.headers.get('Authorization');
      return of(new HttpResponse({ status: 200 }));
    })));
    return authorization;
  }
  return { auth, within, header, navigations, destroy: () => injector.destroy() };
}

test('Вход добавляет Bearer к своему API, выход очищает сессию', async t => {
  const app = setup();
  t.after(app.destroy);
  assert.equal(await app.header('/api/lessons'), null);
  await app.auth.login('student', 'test-password');
  assert.equal(await app.header('/api/lessons'), 'Bearer token-1');
  assert.equal(await app.header('https://example.org/api/lessons'), null);
  assert.equal(await app.header('/api/auth/login'), null);
  app.auth.logout();
  assert.equal(await app.header('/api/lessons'), null);
});

test('Маршруты различают гостя, студента и редактора', async t => {
  for (const role of ['student', 'editor']) {
    const app = setup(role);
    t.after(app.destroy);
    assert.equal(app.within(signedIn), '/login');
    await app.auth.login(role, 'test-password');
    assert.equal(app.within(signedIn), true);
    assert.equal(app.within(editorOnly), role === 'editor' ? true : '/lessons');
  }
});

test('403 сохраняет сеанс, 401 запрашивает повторный вход', async t => {
  const app = setup();
  t.after(app.destroy);
  await app.auth.login('student', 'test-password');
  for (const status of [403, 401]) {
    const error = new HttpErrorResponse({ status });
    const call = app.within(() => authInterceptor(new HttpRequest('GET', '/api/lessons'),
      () => throwError(() => error)));
    await assert.rejects(firstValueFrom(call), thrown => thrown === error);
    assert.equal(app.auth.session() === null, status === 401);
  }
  assert.deepEqual(app.navigations, [[['/login'], { queryParams: { expired: 1 } }]]);
});

test('Запоздалый 401 от предыдущего входа сохраняет новую сессию', async t => {
  const app = setup();
  t.after(app.destroy);
  await app.auth.login('student', 'test-password');
  const response = new Subject();
  const request = new HttpRequest('GET', '/api/lessons');
  const pending = firstValueFrom(app.within(() => authInterceptor(request, () => response)));

  app.auth.logout();
  await app.auth.login('student', 'test-password');
  response.error(new HttpErrorResponse({ status: 401 }));
  await assert.rejects(pending, error => error.status === 401);
  assert.equal(await app.header('/api/lessons'), 'Bearer token-2');
  assert.deepEqual(app.navigations, []);
});
