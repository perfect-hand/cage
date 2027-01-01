import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { from, mergeMap } from 'rxjs';

import { AuthService } from './auth-service';
import { environment } from '../environments/environment';

/**
 * Resolves relative request URLs against `environment.editorBackendUrl` and
 * attaches the current access token as an Authorization header, so
 * components can call `HttpClient` with backend-relative paths (e.g.
 * `/organizations`) without repeating the base URL or querying the
 * AuthService for a token themselves.
 *
 * Game backend match-history GETs use a separate game-backend token.
 * Other absolute URLs are passed through without an Authorization header.
 */
export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const isAbsoluteUrl = /^[a-z][a-z\d+.-]*:\/\//i.test(req.url);

  const gameUrl = environment.gameBackendUrl.replace(/\/$/, '');
  const isGameHistory = req.method === 'GET' &&
    req.url.startsWith(`${gameUrl}/organizations/`) &&
    /\/matches(?:\/[^/?]+)?(?:\?.*)?$/.test(req.url);

  if (isAbsoluteUrl && !isGameHistory) {
    return next(req);
  }

  const authService = inject(AuthService);
  const url = isGameHistory ? req.url : environment.editorBackendUrl.replace(/\/$/, '') + '/' + req.url.replace(/^\//, '');

  return from(isGameHistory ? authService.getGameAccessToken() : authService.getEditorAccessToken()).pipe(
    mergeMap((token) => {
      const authorizedReq = req.clone({
        url,
        setHeaders: token
          ? {
            Authorization: 'Bearer' + ' ' + token,
          }
          : {},
      });

      return next(authorizedReq);
    }),
  );
};
