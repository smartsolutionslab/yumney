import { TestBed } from '@angular/core/testing';
import { AuthService, BrowserLocation } from '@yumney/shared/auth';
import { ToastService } from '@yumney/shared/models';

const user = { sub: '123', email: 'john.doe@example.com', preferredUsername: 'testuser', roles: ['user'] };

describe('AuthService', () => {
  let service: AuthService;
  let fetchMock: ReturnType<typeof vi.fn>;
  let location: { open: ReturnType<typeof vi.fn> };
  let toasts: { error: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    location = { open: vi.fn() };
    toasts = { error: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        { provide: BrowserLocation, useValue: location },
        { provide: ToastService, useValue: toasts },
      ],
    });
    service = TestBed.inject(AuthService);
  });

  afterEach(() => vi.unstubAllGlobals());

  describe('initialize', () => {
    it('should know the user when the gateway has a session', async () => {
      await initializeWith(user);

      expect(service.isAuthenticated()).toBe(true);
      expect(service.currentUser()).toEqual(user);
      expect(service.isLoading()).toBe(false);
      expect(fetchMock).toHaveBeenCalledWith(
        '/session',
        expect.objectContaining({ credentials: 'include', headers: { 'X-Yumney-Session': '1' } }),
      );
    });

    it('should be signed out when the gateway has no session, even if a user was known', async () => {
      await initializeWith(user);
      await initializeWith(null);

      expect(service.isAuthenticated()).toBe(false);
      expect(localStorage.getItem('yn_last_user')).toBeNull();
    });

    it.each([
      ['the network is down', () => Promise.reject(new TypeError('offline'))],
      ['the gateway answers with an error', () => Promise.resolve(new Response('', { status: 504 }))],
    ])('should keep the last user when %s', async (_, answer) => {
      localStorage.setItem('yn_last_user', JSON.stringify(user));
      fetchMock.mockImplementation(answer);

      await service.initialize();

      expect(service.currentUser()).toEqual(user);
      expect(service.isLoading()).toBe(false);
    });

    it('should be signed out offline when nobody was signed in before', async () => {
      fetchMock.mockRejectedValue(new TypeError('offline'));

      await service.initialize();

      expect(service.isAuthenticated()).toBe(false);
    });

    it('should ignore an unreadable last user', async () => {
      localStorage.setItem('yn_last_user', '{broken');
      fetchMock.mockRejectedValue(new TypeError('offline'));

      await service.initialize();

      expect(service.isAuthenticated()).toBe(false);
    });

    it('should remove tokens that earlier versions stored', async () => {
      localStorage.setItem('refresh_token', 'secret');
      sessionStorage.setItem('access_token', 'secret');

      await initializeWith(null);

      expect(localStorage.getItem('refresh_token')).toBeNull();
      expect(sessionStorage.getItem('access_token')).toBeNull();
    });
  });

  it('should ask the gateway only once when several checks run at the same time', async () => {
    fetchMock.mockResolvedValue(Response.json({ user }));

    await Promise.all([service.checkSession(), service.checkSession()]);

    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  describe('login', () => {
    it.each([true, false])('should open the login of the gateway with remember=%s', (remember) => {
      service.login(remember);

      expect(location.open).toHaveBeenCalledWith(`/session/login?returnUrl=%2F&remember=${remember}`);
    });

    it('should ask for a new password when it was forgotten', () => {
      service.forgotPassword();

      expect(location.open).toHaveBeenCalledWith('/session/login?returnUrl=%2F&changePassword=true');
    });
  });

  describe('logout', () => {
    it('should end the session and continue at Keycloak', async () => {
      await initializeWith(user);
      fetchMock.mockResolvedValue(Response.json({ logoutUrl: 'https://keycloak.test/logout' }));

      await service.logout();

      expect(fetchMock).toHaveBeenLastCalledWith('/session/logout', expect.objectContaining({ method: 'POST', credentials: 'include' }));
      expect(service.isAuthenticated()).toBe(false);
      expect(localStorage.getItem('yn_last_user')).toBeNull();
      expect(location.open).toHaveBeenCalledWith('https://keycloak.test/logout');
    });

    it('should stay signed in and say so when the gateway cannot be reached', async () => {
      await initializeWith(user);
      fetchMock.mockRejectedValue(new TypeError('offline'));

      await service.logout();

      expect(service.isAuthenticated()).toBe(true);
      expect(toasts.error).toHaveBeenCalled();
      expect(location.open).not.toHaveBeenCalled();
    });
  });

  describe('names', () => {
    it.each([
      [{ ...user, preferredUsername: 'testuser' }, 'testuser', 'testuser', 'T'],
      [{ ...user, preferredUsername: null }, 'john.doe@example.com', 'john.doe', 'J'],
      [{ ...user, preferredUsername: 'John Doe' }, 'John Doe', 'John', 'J'],
    ])('should derive them from the user %#', async (known, displayName, shortName, initial) => {
      await initializeWith(known);

      expect(service.displayName()).toBe(displayName);
      expect(service.shortName()).toBe(shortName);
      expect(service.userInitial()).toBe(initial);
    });

    it('should be empty when nobody is signed in', () => {
      expect(service.displayName()).toBeNull();
      expect(service.shortName()).toBeNull();
      expect(service.userInitial()).toBeNull();
    });
  });

  async function initializeWith(known: unknown): Promise<void> {
    fetchMock.mockResolvedValue(Response.json({ user: known }));
    await service.initialize();
  }
});
