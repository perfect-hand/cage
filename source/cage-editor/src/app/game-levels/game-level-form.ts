import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, OnChanges, signal } from '@angular/core';
import { form, FormField, maxLength, pattern, required } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TitleVersionsService } from '../titles/title-versions-service';
import { GameLevelDto, GameLevelRequestDto } from './game-levels-model';
import { GameLevelsService, maximumGameLevelNameLength, maximumGameLevels } from './game-levels-service';

@Component({
  selector: 'game-level-form',
  imports: [FormField, MatButtonModule, MatProgressSpinnerModule, RouterLink],
  templateUrl: './game-level-form.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class GameLevelForm implements OnChanges {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly versionsService = inject(TitleVersionsService);
  private readonly gameLevelsService = inject(GameLevelsService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameLevelId = input<string>();
  readonly isEditing = computed(() => !!this.gameLevelId());
  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  readonly isReadOnly = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly atLimit = signal(false);
  readonly maximumGameLevels = maximumGameLevels;
  readonly maximumGameLevelNameLength = maximumGameLevelNameLength;
  readonly model = signal({ name: '', playerCount: '' });
  readonly playerCountOutOfRange = computed(() => Number(this.model().playerCount) > 2147483647);
  readonly gameLevelForm = form(this.model, (path) => {
    required(path.name, { message: 'Enter a game level name.' });
    pattern(path.name, /\S/, { message: 'Enter a game level name.' });
    maxLength(path.name, maximumGameLevelNameLength, {
      message: `Enter a game level name of at most ${maximumGameLevelNameLength} characters.`,
    });
    required(path.playerCount, { message: 'Enter a player count.' });
    pattern(path.playerCount, /^[1-9]\d*$/, { message: 'Enter a positive integer.' });
  });
  private loadGeneration = 0;

  ngOnChanges(): void {
    const generation = ++this.loadGeneration;
    this.isLoading.set(true);
    this.isReadOnly.set(false);
    this.notFound.set(false);
    this.loadFailed.set(false);
    this.atLimit.set(false);
    this.model.set({ name: '', playerCount: '' });
    void this.load(generation);
  }

  private async load(generation: number): Promise<void> {
    try {
      const versions = await this.versionsService.loadVersions(this.organizationId(), this.titleId());
      if (generation !== this.loadGeneration) return;
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.isReadOnly.set(version.isReadOnly);
      const gameLevels = await this.gameLevelsService.loadGameLevels(
        this.organizationId(), this.titleId(), this.versionId(),
      );
      if (generation !== this.loadGeneration) return;
      if (this.isEditing()) {
        const gameLevel = gameLevels.find((item) => item.id === this.gameLevelId());
        if (!gameLevel) {
          this.notFound.set(true);
          return;
        }
        this.model.set({ name: gameLevel.name, playerCount: String(gameLevel.playerCount) });
      } else {
        this.atLimit.set(gameLevels.length >= maximumGameLevels);
      }
    } catch (error) {
      if (generation !== this.loadGeneration) return;
      console.error('Failed to load game level form.', error);
      this.loadFailed.set(true);
    } finally {
      if (generation === this.loadGeneration) this.isLoading.set(false);
    }
  }

  async save(): Promise<void> {
    if (this.gameLevelForm().invalid() || this.playerCountOutOfRange() || this.isLoading() ||
        this.isSubmitting() || this.isReadOnly() || this.notFound() || this.loadFailed() || this.atLimit()) {
      return;
    }
    this.isSubmitting.set(true);
    const generation = this.loadGeneration;
    const organizationId = this.organizationId();
    const titleId = this.titleId();
    const versionId = this.versionId();
    const id = this.gameLevelId();
    const request: GameLevelRequestDto = {
      name: this.model().name.trim(),
      playerCount: Number(this.model().playerCount),
    };
    try {
      const gameLevels = await this.gameLevelsService.loadGameLevels(
        organizationId, titleId, versionId,
      );
      if (generation !== this.loadGeneration) return;
      if (!id && gameLevels.length >= maximumGameLevels) {
        this.atLimit.set(true);
        return;
      }
      const url = `/organizations/${organizationId}/titles/${titleId}/versions/${versionId}/game-levels`;
      if (id) {
        await firstValueFrom(this.http.put<void>(`${url}/${id}`, request));
        this.gameLevelsService.setGameLevels(titleId, versionId,
          gameLevels.map((item) => item.id === id ? { ...item, ...request } : item));
      } else {
        const created = await firstValueFrom(this.http.post<GameLevelDto>(url, request));
        this.gameLevelsService.setGameLevels(titleId, versionId, [...gameLevels, created]);
      }
      if (generation !== this.loadGeneration) return;
      await this.router.navigate([
        '/organizations', organizationId, 'titles', titleId,
        'versions', versionId, 'game-levels',
      ]);
    } catch (error) {
      console.error('Failed to save game level.', error);
    } finally {
      this.isSubmitting.set(false);
    }
  }
}
