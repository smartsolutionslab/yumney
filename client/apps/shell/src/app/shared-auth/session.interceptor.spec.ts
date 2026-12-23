import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { AuthService, sessionInterceptor } from '@yumney/shared/auth';

describe('sessionInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let auth: { isAuthenticated: ReturnType<typeof vi.fn>; checkSession: ReturnType<typeof vi.fn> };
  let router: { navigateByUrl: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    auth = { isAuthenticated: vi.fn().mockReturnValue(true), checkSession: vi.fn().mockResolvedValue(undefined) };
    router = { navigateByUrl: vi.fn().mockResolvedValue(true) };

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: auth },
        { provide: Router, useValue: router },
      ],
    });

    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('should send the session with API requests and keep their own headers', () => {
    http.get('/api/v1/recipes', { headers: { 'X-Custom': 'value' } }).subscribe();

    const { request } = httpTesting.expectOne('/api/v1/recipes');
    expect(request.withCredentials).toBe(true);
    expect(request.headers.get('X-Yumney-Session')).toBe('1');
    expect(request.headers.get('X-Custom')).toBe('value');
    expect(request.headers.has('Authorization')).toBe(false);
  });

  it.each(['/assets/i18n/en.json', 'https://other.example.com/api/v1/recipes'])('should leave %s alone', (url) => {
    http.get(url).subscribe();

    const { request } = httpTesting.expectOne(url);
    expect(request.withCredentials).toBe(false);
    expect(request.headers.has('X-Yumney-Session')).toBe(false);
  });

  it('should open the login page when the session has ended', async () => {
    auth.checkSession.mockImplementation(async () => auth.isAuthenticated.mockReturnValue(false));

    answerWith(401);

    await vi.waitFor(() => expect(router.navigateByUrl).toHaveBeenCalledWith('/auth/login'));
  });

  it('should stay on the page when the session is still valid', async () => {
    answerWith(401);

    await vi.waitFor(() => expect(auth.checkSession).toHaveBeenCalled());
    await Promise.resolve();
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('should not check the session after other errors', () => {
    answerWith(500);

    expect(auth.checkSession).not.toHaveBeenCalled();
  });

  function answerWith(status: number): void {
    http.get('/api/v1/recipes').subscribe({ error: () => undefined });
    httpTesting.expectOne('/api/v1/recipes').flush(null, { status, statusText: 'Error' });
  }
});
