import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { form, FormField, maxLength, pattern, required } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TitleVersionsService } from '../titles/title-versions-service';
import { GameModeDto, GameModeRequestDto } from './game-modes-model';
import { GameModesService, maximumGameModeNameLength, maximumGameModes } from './game-modes-service';

@Component({
  selector: 'game-mode-form',
  imports: [FormField, MatButtonModule, MatProgressSpinnerModule, RouterLink],
  templateUrl: './game-mode-form.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class GameModeForm implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly versionsService = inject(TitleVersionsService);
  private readonly gameModesService = inject(GameModesService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameModeId = input<string>();
  readonly isEditing = computed(() => !!this.gameModeId());
  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  readonly isReadOnly = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly atLimit = signal(false);
  readonly maximumGameModes = maximumGameModes;
  readonly maximumGameModeNameLength = maximumGameModeNameLength;
  readonly model = signal({ name: '' });
  readonly gameModeForm = form(this.model, (path) => {
    required(path.name, { message: 'Enter a game mode name.' });
    pattern(path.name, /\S/, { message: 'Enter a game mode name.' });
    maxLength(path.name, maximumGameModeNameLength, {
      message: `Enter a game mode name of at most ${maximumGameModeNameLength} characters.`,
    });
  });

  ngOnInit(): void {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      const versions = await this.versionsService.loadVersions(this.organizationId(), this.titleId());
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.isReadOnly.set(version.isReadOnly);
      const gameModes = await this.gameModesService.loadGameModes(
        this.organizationId(), this.titleId(), this.versionId(),
      );
      if (this.isEditing()) {
        const gameMode = gameModes.find((item) => item.id === this.gameModeId());
        if (!gameMode) {
          this.notFound.set(true);
          return;
        }
        this.model.set({ name: gameMode.name });
      } else {
        this.atLimit.set(gameModes.length >= maximumGameModes);
      }
    } catch (error) {
      console.error('Failed to load game mode form.', error);
      this.loadFailed.set(true);
    } finally {
      this.isLoading.set(false);
    }
  }

  async save(): Promise<void> {
    if (this.gameModeForm().invalid() || this.isLoading() || this.isSubmitting() ||
        this.isReadOnly() || this.notFound() || this.loadFailed() || this.atLimit()) {
      return;
    }
    this.isSubmitting.set(true);
    try {
      const versionId = this.versionId();
      const gameModes = await this.gameModesService.loadGameModes(
        this.organizationId(), this.titleId(), versionId,
      );
      const id = this.gameModeId();
      if (!id && gameModes.length >= maximumGameModes) {
        this.atLimit.set(true);
        return;
      }
      const request: GameModeRequestDto = { name: this.model().name.trim() };
      const url = `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${versionId}/game-modes`;
      if (id) {
        await firstValueFrom(this.http.put<void>(`${url}/${id}`, request));
        this.gameModesService.setGameModes(this.titleId(), versionId,
          gameModes.map((item) => item.id === id ? { ...item, name: request.name } : item));
      } else {
        const created = await firstValueFrom(this.http.post<GameModeDto>(url, request));
        this.gameModesService.setGameModes(this.titleId(), versionId, [...gameModes, created]);
      }
      await this.router.navigate([
        '/organizations', this.organizationId(), 'titles', this.titleId(),
        'versions', versionId, 'game-modes',
      ]);
    } catch (error) {
      console.error('Failed to save game mode.', error);
    } finally {
      this.isSubmitting.set(false);
    }
  }
}
