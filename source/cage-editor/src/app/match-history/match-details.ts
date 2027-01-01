import { DatePipe, KeyValuePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, OnChanges, signal } from '@angular/core';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { GameLevelsService } from '../game-levels/game-levels-service';
import { GameModesService } from '../game-modes/game-modes-service';
import { MatchAttributeValueDto, MatchDetailsDto, MatchEventDto } from './match-details-model';

@Component({
  selector: 'match-details',
  imports: [DatePipe, KeyValuePipe, MatProgressSpinnerModule, RouterLink],
  templateUrl: './match-details.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class MatchDetails implements OnChanges {
  private readonly http = inject(HttpClient);
  private readonly modesService = inject(GameModesService);
  private readonly levelsService = inject(GameLevelsService);
  private generation = 0;

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly matchId = input.required<string>();
  readonly details = signal<MatchDetailsDto | undefined>(undefined);
  readonly modeName = signal('');
  readonly levelName = signal('');
  readonly isLoading = signal(true);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);

  ngOnChanges(): void {
    void this.load(++this.generation);
  }

  formatValue(attribute: MatchAttributeValueDto): string {
    if (attribute.type === 'Entity') {
      return `Entity ${(attribute.value as { id: number }).id}`;
    }
    if (attribute.type === 'EntityList') {
      return (attribute.value as { id: number }[]).map((entity) => `Entity ${entity.id}`).join(', ');
    }
    return String(attribute.value);
  }

  formatEvent(event: MatchEventDto): string {
    const { $type, name, ...properties } = event;
    return Object.entries(properties).map(([key, value]) => `${key}: ${JSON.stringify(value)}`).join(', ');
  }

  private async load(generation: number): Promise<void> {
    this.isLoading.set(true);
    this.notFound.set(false);
    this.loadFailed.set(false);
    this.details.set(undefined);
    const organizationId = this.organizationId();
    const titleId = this.titleId();
    const versionId = this.versionId();
    try {
      const [details, modes, levels] = await Promise.all([
        firstValueFrom(this.http.get<MatchDetailsDto>(
          `${environment.gameBackendUrl.replace(/\/$/, '')}/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/matches/${this.matchId()}`,
        )),
        this.modesService.loadGameModes(organizationId, titleId, versionId),
        this.levelsService.loadGameLevels(organizationId, titleId, versionId),
      ]);
      if (generation !== this.generation) return;
      this.modeName.set(modes.find((mode) => mode.id === details.gameModeId)?.name ?? details.gameModeId);
      this.levelName.set(levels.find((level) => level.id === details.gameLevelId)?.name ?? details.gameLevelId);
      this.details.set(details);
    } catch (error) {
      if (generation !== this.generation) return;
      if ((error as { status?: number }).status === 404) {
        this.notFound.set(true);
      } else {
        console.error('Failed to load match details.', error);
        this.loadFailed.set(true);
      }
    } finally {
      if (generation === this.generation) this.isLoading.set(false);
    }
  }
}
