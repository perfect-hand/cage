import { HttpClient } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { GameModeDto } from './game-modes-model';

export const maximumGameModes = 100;
export const maximumGameModeNameLength = 50;

@Service()
export class GameModesService {
  private readonly http = inject(HttpClient);
  private readonly gameModesByVersion = signal<Record<string, GameModeDto[]>>({});
  private readonly pendingRequests = new Map<string, Promise<GameModeDto[]>>();

  getGameModes(titleId: string, versionId: string): GameModeDto[] {
    return this.gameModesByVersion()[`${titleId}:${versionId}`] ?? [];
  }

  loadGameModes(organizationId: string, titleId: string, versionId: string): Promise<GameModeDto[]> {
    const key = `${titleId}:${versionId}`;
    if (Object.prototype.hasOwnProperty.call(this.gameModesByVersion(), key)) {
      return Promise.resolve(this.getGameModes(titleId, versionId));
    }

    const pending = this.pendingRequests.get(key);
    if (pending) {
      return pending;
    }

    const request = firstValueFrom(
      this.http.get<GameModeDto[]>(
        `/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/game-modes`,
      ),
    )
      .then((gameModes) => {
        this.setGameModes(titleId, versionId, gameModes ?? []);
        return this.getGameModes(titleId, versionId);
      })
      .finally(() => this.pendingRequests.delete(key));
    this.pendingRequests.set(key, request);
    return request;
  }

  setGameModes(titleId: string, versionId: string, gameModes: GameModeDto[]): void {
    this.gameModesByVersion.update((byVersion) => ({
      ...byVersion,
      [`${titleId}:${versionId}`]: [...gameModes].sort((a, b) => a.name.localeCompare(b.name)),
    }));
  }
}
