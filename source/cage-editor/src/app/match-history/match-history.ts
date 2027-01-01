import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, OnChanges, signal } from '@angular/core';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { GameLevelDto } from '../game-levels/game-levels-model';
import { GameLevelsService } from '../game-levels/game-levels-service';
import { GameModeDto } from '../game-modes/game-modes-model';
import { GameModesService } from '../game-modes/game-modes-service';
import { MatchHistoryDto } from './match-history-model';

@Component({
  selector: 'match-history',
  imports: [DatePipe, MatProgressSpinnerModule, RouterLink],
  templateUrl: './match-history.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class MatchHistory implements OnChanges {
  private readonly http = inject(HttpClient);
  private readonly modesService = inject(GameModesService);
  private readonly levelsService = inject(GameLevelsService);
  private generation = 0;

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly matches = signal<MatchHistoryDto[]>([]);
  readonly modes = signal<GameModeDto[]>([]);
  readonly levels = signal<GameLevelDto[]>([]);
  readonly isLoading = signal(true);
  readonly loadFailed = signal(false);

  ngOnChanges(): void {
    void this.load(++this.generation);
  }

  modeName(id: string): string {
    return this.modes().find((mode) => mode.id === id)?.name ?? id;
  }

  levelName(id: string): string {
    return this.levels().find((level) => level.id === id)?.name ?? id;
  }

  private async load(generation: number): Promise<void> {
    this.isLoading.set(true);
    this.loadFailed.set(false);
    const organizationId = this.organizationId();
    const titleId = this.titleId();
    const versionId = this.versionId();
    try {
      const [matches, modes, levels] = await Promise.all([
        firstValueFrom(this.http.get<MatchHistoryDto[]>(
          `${environment.gameBackendUrl.replace(/\/$/, '')}/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/matches`,
        )),
        this.modesService.loadGameModes(organizationId, titleId, versionId),
        this.levelsService.loadGameLevels(organizationId, titleId, versionId),
      ]);
      if (generation !== this.generation) return;
      this.matches.set(matches);
      this.modes.set(modes);
      this.levels.set(levels);
    } catch (error) {
      if (generation !== this.generation) return;
      console.error('Failed to load match history.', error);
      this.loadFailed.set(true);
    } finally {
      if (generation === this.generation) this.isLoading.set(false);
    }
  }
}
