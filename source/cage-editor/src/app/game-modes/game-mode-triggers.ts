import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TitleVersionsService } from '../titles/title-versions-service';
import { TriggerEditor } from '../triggers/trigger-editor';
import { TriggerDto } from '../triggers/trigger-model';
import { GameModeDto } from './game-modes-model';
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
      const triggers = await firstValueFrom(this.http.get<TriggerDto[]>(this.triggersUrl()));
      this.triggers.set(triggers);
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

  async save(index: number): Promise<void> {
    const trigger = this.triggers()[index];
    if (!trigger || !this.gameMode() || this.isReadOnly() || this.isSaving()) {
      return;
    }
    this.isSaving.set(true);
    this.saveFailed.set(false);
    this.saved.set(false);
    try {
      const saved = await firstValueFrom(trigger.id
        ? this.http.put<TriggerDto>(`${this.triggersUrl()}/${trigger.id}`, trigger)
        : this.http.post<TriggerDto>(this.triggersUrl(), trigger));
      this.triggers.update((items) => items.map((item, i) => i === index ? saved : item));
      this.saved.set(true);
    } catch (error) {
      console.error('Failed to save game mode trigger.', error);
      this.saveFailed.set(true);
    } finally {
      this.isSaving.set(false);
    }
  }

  async delete(index: number): Promise<void> {
    const trigger = this.triggers()[index];
    if (!trigger || !this.gameMode() || this.isReadOnly() || this.isSaving()) {
      return;
    }
    this.isSaving.set(true);
    this.saveFailed.set(false);
    this.saved.set(false);
    try {
      if (trigger.id) {
        await firstValueFrom(this.http.delete(`${this.triggersUrl()}/${trigger.id}`));
      }
      this.triggers.update((items) => items.filter((_, i) => i !== index));
    } catch (error) {
      console.error('Failed to delete game mode trigger.', error);
      this.saveFailed.set(true);
    } finally {
      this.isSaving.set(false);
    }
  }

  private triggersUrl(): string {
    return `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${this.versionId()}/game-modes/${this.gameModeId()}/triggers`;
  }

}
