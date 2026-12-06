import { HttpClient } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { GameLevelDto } from './game-levels-model';

export const maximumGameLevels = 100;
export const maximumGameLevelNameLength = 50;

@Service()
export class GameLevelsService {
  private readonly http = inject(HttpClient);
  private readonly gameLevelsByVersion = signal<Record<string, GameLevelDto[]>>({});
  private readonly pendingRequests = new Map<string, Promise<GameLevelDto[]>>();

  getGameLevels(titleId: string, versionId: string): GameLevelDto[] {
    return this.gameLevelsByVersion()[`${titleId}:${versionId}`] ?? [];
  }

  loadGameLevels(organizationId: string, titleId: string, versionId: string): Promise<GameLevelDto[]> {
    const key = `${titleId}:${versionId}`;
    if (Object.prototype.hasOwnProperty.call(this.gameLevelsByVersion(), key)) {
      return Promise.resolve(this.getGameLevels(titleId, versionId));
    }

    const pending = this.pendingRequests.get(key);
    if (pending) {
      return pending;
    }

    const request = firstValueFrom(
      this.http.get<GameLevelDto[]>(
        `/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/game-levels`,
      ),
    )
      .then((gameLevels) => {
        this.setGameLevels(titleId, versionId, gameLevels ?? []);
        return this.getGameLevels(titleId, versionId);
      })
      .finally(() => this.pendingRequests.delete(key));
    this.pendingRequests.set(key, request);
    return request;
  }

  setGameLevels(titleId: string, versionId: string, gameLevels: GameLevelDto[]): void {
    this.gameLevelsByVersion.update((byVersion) => ({
      ...byVersion,
      [`${titleId}:${versionId}`]: [...gameLevels].sort((a, b) => a.name.localeCompare(b.name)),
    }));
  }
}
