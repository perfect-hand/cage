import {
  computed,
  inject,
  Service,
  signal,
} from '@angular/core';
import {
  AccountInfo,
  AuthenticationResult,
  Configuration,
  InteractionRequiredAuthError,
  LogLevel,
  PublicClientApplication,
} from '@azure/msal-browser';
import { ToastService } from './toast-service';

const editorScope = 'api://a6791fa3-10da-4339-8097-ba31b7245e02/user_impersonation';
const gameScope = 'api://2ebc4419-dfb5-4db4-bf12-357ea2612167/user_impersonation';

@Service()
export class AuthService {
  private readonly toastService = inject(ToastService);
  private msalInstance!: PublicClientApplication;

  private readonly _accountId = signal('');
  private readonly _userName = signal('');
  private readonly _accessToken = signal('');

  readonly userName = this._userName.asReadonly();
  readonly isSignedIn = computed(() => this._accessToken() !== '');

  async initialize(): Promise<void> {
    /**
     * Configuration object to be passed to MSAL instance on creation.
     * For a full list of MSAL.js configuration parameters, visit:
     * https://github.com/AzureAD/microsoft-authentication-library-for-js/blob/dev/lib/msal-browser/docs/configuration.md
     */
    const msalConfig: Configuration = {
      auth: {
        clientId: '7b47f7a5-835d-4623-90b5-9d05ee36c6fe', // Frontend application client ID
        authority: 'https://perfecthandcage.ciamlogin.com/81875ece-550a-4647-8561-ef29633bfe62',
        redirectUri: '/', // You must register this URI on App Registration. Defaults to window.location.href e.g. http://localhost:3000/
      },
      cache: {
        cacheLocation: 'sessionStorage', // Configures cache location. "sessionStorage" is more secure, but "localStorage" gives you SSO.
      },
      system: {
        loggerOptions: {
          loggerCallback: (level, message, containsPii) => {
            if (containsPii) {
              return;
            }
            switch (level) {
              case LogLevel.Error:
                console.error(message);
                return;
              case LogLevel.Info:
                console.info(message);
                return;
              case LogLevel.Verbose:
                console.debug(message);
                return;
              case LogLevel.Warning:
                console.warn(message);
                return;
            }
          },
        },
      },
    };

    this.msalInstance = new PublicClientApplication(msalConfig);

    await this.msalInstance.initialize();

    try {
      const result = await this.msalInstance.handleRedirectPromise();
      this.handleAuthenticationResult(result);
    } catch (error) {
      console.error(error);
      this.toastService.showError('Sign-in failed. Please try again.');
    }
  }

  private async handleAuthenticationResult(result: AuthenticationResult | null): Promise<void> {
    if (result !== null) {
      await this.showWelcomeMessageAndAcquireToken(result.account);
    } else {
      await this.selectAccount();
    }
  }

  private async selectAccount(): Promise<void> {
    /**
     * See here for more info on account retrieval:
     * https://github.com/AzureAD/microsoft-authentication-library-for-js/blob/dev/lib/msal-common/docs/Accounts.md
     */
    const currentAccounts = this.msalInstance.getAllAccounts();

    if (!currentAccounts || currentAccounts.length < 1) {
      return;
    }

    await this.showWelcomeMessageAndAcquireToken(currentAccounts[0]);
  }

  private async showWelcomeMessageAndAcquireToken(account: AccountInfo): Promise<void> {
    this._accountId.set(account.homeAccountId);
    this.msalInstance.setActiveAccount(account);
    this._userName.set(account.username);

    try {
      const token = await this.getEditorAccessToken();

      if (token) {
        this._accessToken.set(token);
      } else {
        console.error('Failed to acquire access token.');
        this.toastService.showError('Authentication failed. Please sign in again.');
      }
    } catch (error) {
      if (error instanceof InteractionRequiredAuthError) {
        const request = {
          scopes: [editorScope],
          extraScopesToConsent: [gameScope],
        };

        await this.msalInstance.acquireTokenRedirect(request);
        return;
      }

      console.error('Failed to acquire access token.', error);
      this.toastService.showError('Authentication failed. Please sign in again.');
    }
  }

  async signIn(): Promise<void> {
    /**
     * Scopes you add here will be prompted for user consent during sign-in.
     * By default, MSAL.js will add OIDC scopes (openid, profile, email) to any login request.
     * For more information about OIDC scopes, visit:
     * https://learn.microsoft.com/entra/identity-platform/permissions-consent-overview#openid-connect-scopes
     */
    const loginRequest = {
      scopes: [editorScope],
      extraScopesToConsent: [gameScope],
    };

    await this.msalInstance.loginRedirect(loginRequest);
  }

  async signOut(): Promise<void> {
    const currentAccount = this.msalInstance.getAccount({
      homeAccountId: this._accountId(),
    });

    await this.msalInstance.logoutRedirect({
      account: currentAccount ?? undefined,
    });
  }

  private async getAccessToken(scope: string): Promise<string | null> {
    // Check if already available in service.
    const cachedAccessToken = scope === editorScope ? this._accessToken() : '';
    if (cachedAccessToken) {
      return cachedAccessToken
    }

    // Try to retrieve from MSAL token cache.
    if (!this.msalInstance) {
      return null;
    }

    const request = {
      scopes: [scope],
    };

    const tokenResponse = await this.msalInstance.acquireTokenSilent(request);
    return tokenResponse.accessToken;
  }

  async getEditorAccessToken(): Promise<string | null> {
    return this.getAccessToken(editorScope);
  }

  async getGameAccessToken(): Promise<string | null> {
    const request = { scopes: [gameScope] };
    try {
      return await this.getAccessToken(gameScope);
    } catch (error) {
      if (error instanceof InteractionRequiredAuthError) {
        await this.msalInstance.acquireTokenRedirect(request);
      }
      throw error;
    }
  }
}
