import { HttpClient, HttpHeaders } from '@angular/common/http';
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
  private readonly uncertainCreates = new Set<string>();
  private readonly uncertainUpdates = new Map<string, TriggerDto>();

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameModeId = input.required<string>();
  readonly gameMode = signal<GameModeDto | undefined>(undefined);
  readonly triggers = signal<TriggerDto[]>([]);
  private readonly persistedTriggers = signal<TriggerDto[]>([]);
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
      const saved = structuredClone(triggers ?? []);
      this.triggers.set(saved);
      this.persistedTriggers.set(structuredClone(saved));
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
      const desired = structuredClone(this.triggers());
      let persisted = structuredClone(this.persistedTriggers());
      for (const [index, trigger] of desired.entries()) {
        if (!trigger.id) {
          desired[index] = { ...trigger, id: crypto.randomUUID() };
        }
      }
      this.triggers.set(structuredClone(desired));

      const untrackedIds = new Set(
        desired.flatMap((trigger) => trigger.id && !persisted.some((item) => item.id === trigger.id) ? [trigger.id] : []),
      );
      const reconcileIds = new Set([...untrackedIds, ...this.uncertainCreates, ...this.uncertainUpdates.keys()]);
      if (reconcileIds.size > 0) {
        const canonical = await firstValueFrom(this.http.get<TriggerDto[]>(this.triggersUrl()));
        const byId = new Map(persisted.map((trigger) => [trigger.id, trigger]));
        for (const id of reconcileIds) {
          const current = canonical.find((trigger) => trigger.id === id);
          if (!current) {
            this.uncertainCreates.delete(id);
            continue;
          }
          const attempted = this.uncertainUpdates.get(id);
          if (!attempted || this.sameDefinition(current, attempted)) {
            byId.set(id, current);
            this.uncertainCreates.delete(id);
            this.uncertainUpdates.delete(id);
          }
        }
        persisted = [...byId.values()];
        this.persistedTriggers.set(structuredClone(persisted));
      }

      const desiredIds = new Set(desired.flatMap((trigger) => trigger.id ? [trigger.id] : []));

      for (const trigger of persisted) {
        if (trigger.id && !desiredIds.has(trigger.id)) {
          await firstValueFrom(this.http.delete(
            `${this.triggersUrl()}/${trigger.id}`,
            { headers: new HttpHeaders({ 'If-Match': trigger.revision ?? '' }) },
          ));
          persisted = persisted.filter((item) => item.id !== trigger.id);
          this.persistedTriggers.set(structuredClone(persisted));
        }
      }

      for (const [index, trigger] of desired.entries()) {
        if (!persisted.some((item) => item.id === trigger.id)) {
          this.uncertainCreates.add(trigger.id!);
          const saved = await firstValueFrom(this.http.post<TriggerDto>(this.triggersUrl(), trigger));
          this.uncertainCreates.delete(trigger.id!);
          desired[index] = { ...trigger, id: saved.id, revision: saved.revision };
          this.triggers.set(structuredClone(desired));
          persisted = [...persisted, saved];
          this.persistedTriggers.set(structuredClone(persisted));
        }
      }

      for (const [index, trigger] of desired.entries()) {
        const previous = trigger.id
          ? persisted.find((item) => item.id === trigger.id)
          : undefined;
        if (!previous?.id) {
          throw new Error('Saved trigger identity was not returned.');
        }
        const updated = { ...trigger, id: previous.id };
        if (!previous.revision || !this.sameDefinition(previous, updated)) {
          this.uncertainUpdates.set(previous.id, updated);
          const saved = await firstValueFrom(this.http.put<TriggerDto>(
            `${this.triggersUrl()}/${previous.id}`,
            updated,
            { headers: new HttpHeaders({ 'If-Match': previous.revision ?? '' }) },
          ));
          this.uncertainUpdates.delete(previous.id);
          desired[index] = saved;
          this.triggers.set(structuredClone(desired));
          persisted = persisted.map((item) => item.id === saved.id ? saved : item);
          this.persistedTriggers.set(structuredClone(persisted));
        }
      }

      const canonical = await firstValueFrom(this.http.get<TriggerDto[]>(this.triggersUrl()));
      this.triggers.set(canonical);
      this.persistedTriggers.set(structuredClone(canonical));
      this.saved.set(true);
    } catch (error) {
      console.error('Failed to save game mode triggers.', error);
      this.saveFailed.set(true);
    } finally {
      this.isSaving.set(false);
    }
  }

  private triggersUrl(): string {
    return `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${this.versionId()}/game-modes/${this.gameModeId()}/triggers`;
  }

  private sameDefinition(left: TriggerDto, right: TriggerDto): boolean {
    return left.eventName === right.eventName &&
      JSON.stringify(left.conditions) === JSON.stringify(right.conditions) &&
      JSON.stringify(left.actions) === JSON.stringify(right.actions);
  }
}
