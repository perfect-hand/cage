import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TitleVersionsService } from '../titles/title-versions-service';
import { TriggerEditor } from '../triggers/trigger-editor';
import { TriggerDto } from '../triggers/trigger-model';
import { GameModeDto, GameModeRequestDto } from './game-modes-model';
import { GameModesService } from './game-modes-service';

@Component({
  selector: 'game-mode-triggers',
  imports: [MatButtonModule, MatProgressSpinnerModule, RouterLink, TriggerEditor],
  templateUrl: './game-mode-triggers.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class GameModeTriggers implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly versionsService = inject(TitleVersionsService);
  private readonly gameModesService = inject(GameModesService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameModeId = input.required<string>();
  readonly gameMode = signal<GameModeDto | undefined>(undefined);
  readonly triggers = signal<TriggerDto[]>([]);
  readonly isReadOnly = signal(false);
  readonly isLoading = signal(true);
  readonly isSaving = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly saveFailed = signal(false);
  readonly saved = signal(false);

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
      const gameMode = gameModes.find((item) => item.id === this.gameModeId());
      if (!gameMode) {
        this.notFound.set(true);
        return;
      }
      this.gameMode.set(gameMode);
      this.triggers.set(structuredClone(gameMode.triggers ?? []));
    } catch (error) {
      console.error('Failed to load game mode triggers.', error);
      this.loadFailed.set(true);
    } finally {
      this.isLoading.set(false);
    }
  }

  changeTriggers(triggers: TriggerDto[]): void {
    this.triggers.set(triggers);
    this.saved.set(false);
  }

  async save(): Promise<void> {
    const gameMode = this.gameMode();
    if (!gameMode || this.isReadOnly() || this.isSaving()) {
      return;
    }
    this.isSaving.set(true);
    this.saveFailed.set(false);
    try {
      const triggers = structuredClone(this.triggers());
      const request: GameModeRequestDto = { name: gameMode.name, triggers };
      const savedGameMode = await firstValueFrom(this.http.put<GameModeDto>(
        `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${this.versionId()}/game-modes/${this.gameModeId()}`,
        request,
      ));
      const savedTriggers = savedGameMode.triggers ?? triggers;
      const gameModes = this.gameModesService.getGameModes(this.titleId(), this.versionId())
        .map((item) => item.id === gameMode.id ? savedGameMode : item);
      this.gameModesService.setGameModes(this.titleId(), this.versionId(), gameModes);
      this.gameMode.set(savedGameMode);
      this.triggers.set(savedTriggers);
      this.saved.set(true);
    } catch (error) {
      console.error('Failed to save game mode triggers.', error);
      this.saveFailed.set(true);
    } finally {
      this.isSaving.set(false);
    }
  }
}
